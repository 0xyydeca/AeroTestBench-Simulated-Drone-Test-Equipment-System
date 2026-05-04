#!/usr/bin/env python3
"""
Smoke tests for SecureFirmwareCore (C ABI) using ctypes.
Vectors follow the same canonical strings and JSON field names as AeroTestBench.Core.

For scripted PASS/FAIL scenarios (telemetry, commands, secure boot), see **`security_test_harness.py`**.
"""
from __future__ import annotations

import base64
import ctypes
import json
import hmac
import hashlib
import sys
import uuid
from pathlib import Path


DEMO_HMAC_KEY = b"AERO-DEMO-TELEMETRY-HMAC-KEY-32!"
UNIT_CMD_KEY = b"unit-test-tcp-cmd-hmac-key-32b!"


def repo_root() -> Path:
    return Path(__file__).resolve().parents[1]


def find_library() -> Path:
    ext = {"darwin": ".dylib", "linux": ".so", "win32": ".dll"}[sys.platform]
    root = repo_root()
    candidates = [
        root / "build" / "cmake-unix" / "SecureFirmwareCore" / f"SecureFirmwareCore{ext}",
        root / "build" / "cmake-unix" / f"SecureFirmwareCore{ext}",
        root / "src" / "SecureFirmwareCore" / "build" / f"SecureFirmwareCore{ext}",
    ]
    for p in candidates:
        if p.is_file():
            return p
    raise FileNotFoundError(
        "SecureFirmwareCore shared library not found. Build with: "
        "make native  OR  cmake -S . -B build/cmake-unix && cmake --build build/cmake-unix  "
        "OR  cd src/SecureFirmwareCore && cmake -S . -B build && cmake --build build"
    )


def load_sfc():
    lib_path = find_library()
    return ctypes.CDLL(str(lib_path))


def main() -> int:
    lib = load_sfc()

    lib.sfc_replay_create.restype = ctypes.c_void_p
    lib.sfc_replay_destroy.argtypes = [ctypes.c_void_p]

    err_sz = 512
    err = ctypes.create_string_buffer(err_sz)

    # --- Secure boot: committed firmware bundle ---
    fw_dir = repo_root() / "firmware"
    manifest = (fw_dir / "manifest.json").read_text(encoding="utf-8")
    image = (fw_dir / "firmware.bin").read_bytes()
    pubkey = (fw_dir / "trusted_pubkey.pem").read_text(encoding="utf-8")

    lib.sfc_verify_secure_boot.argtypes = [
        ctypes.c_char_p,
        ctypes.c_char_p,
        ctypes.c_size_t,
        ctypes.c_char_p,
        ctypes.c_char_p,
        ctypes.c_size_t,
    ]
    lib.sfc_verify_secure_boot.restype = ctypes.c_int

    r = lib.sfc_verify_secure_boot(
        manifest.encode("utf-8"),
        image,
        len(image),
        pubkey.encode("utf-8"),
        err,
        err_sz,
    )
    assert r == 0, (r, err.value.decode())

    # --- Telemetry: build envelope with Python HMAC (same canonical as C#) ---
    ts = "2026-05-10T10:00:00Z"
    ts_ms = 1_778_407_200_000  # 2026-05-10T10:00:00Z UTC
    seq = 1001
    device_id = "SFC-PY-1"
    packet_id = uuid.UUID("a1b2c3d4-e5f6-4789-a012-3456789abcde")

    inner = {
        "sequence": seq,
        "timestampUtc": ts,
        "deviceId": device_id,
        "batteryPercent": 90.0,
        "temperatureCelsius": 25.0,
        "altitudeMeters": 10.0,
        "speedMetersPerSecond": 0.0,
        "latitudeDegrees": 0.0,
        "longitudeDegrees": 0.0,
        "motorRpm": 1000.0,
        "activeFault": "NONE",
    }
    payload_json = json.dumps(inner, separators=(",", ":"))
    guid_n = packet_id.hex  # no hyphens
    prefix = f"AUTHv1|{guid_n}|{seq}|{ts_ms}|".encode("utf-8")
    canonical = prefix + payload_json.encode("utf-8")
    mac = hmac.new(DEMO_HMAC_KEY, canonical, hashlib.sha256).digest()
    mac_b64 = base64.b64encode(mac).decode("ascii")

    envelope = {
        "schema": "aerobench.auth.v1",
        "packetId": str(packet_id),
        "sequence": seq,
        "timestampUtc": ts,
        "algorithm": "HMAC-SHA256",
        "payloadJson": payload_json,
        "mac": mac_b64,
    }
    datagram = json.dumps(envelope, separators=(",", ":"))

    lib.sfc_verify_telemetry_datagram.argtypes = [
        ctypes.c_char_p,
        ctypes.c_char_p,
        ctypes.c_size_t,
        ctypes.c_int64,
        ctypes.c_int64,
        ctypes.c_void_p,
        ctypes.c_char_p,
        ctypes.c_size_t,
    ]
    lib.sfc_verify_telemetry_datagram.restype = ctypes.c_int

    rs = lib.sfc_replay_create()
    try:
        r = lib.sfc_verify_telemetry_datagram(
            datagram.encode("utf-8"),
            DEMO_HMAC_KEY,
            len(DEMO_HMAC_KEY),
            ctypes.c_int64(ts_ms),
            ctypes.c_int64(120_000),
            rs,
            err,
            err_sz,
        )
        assert r == 0, (r, err.value.decode())

        r2 = lib.sfc_verify_telemetry_datagram(
            datagram.encode("utf-8"),
            DEMO_HMAC_KEY,
            len(DEMO_HMAC_KEY),
            ctypes.c_int64(ts_ms),
            ctypes.c_int64(120_000),
            rs,
            err,
            err_sz,
        )
        assert r2 == 4, f"expected replay error SFC_ERR_REPLAY (4), got {r2}: {err.value.decode()}"
    finally:
        lib.sfc_replay_destroy(rs)

    # --- Command line ---
    cmd_ts_ms = ts_ms
    cmd_line = "STATUS"
    cmd_seq = 1
    cmd_canon = f"CMDv1|{cmd_seq}|{cmd_ts_ms}|{cmd_line}".encode("utf-8")
    cmd_mac = hmac.new(UNIT_CMD_KEY, cmd_canon, hashlib.sha256).digest()
    cmd_env = {
        "schema": "aerobench.cmd.v1",
        "sequence": cmd_seq,
        "timestampUtc": ts,
        "algorithm": "HMAC-SHA256",
        "commandLine": cmd_line,
        "mac": base64.b64encode(cmd_mac).decode("ascii"),
    }
    cmd_json = json.dumps(cmd_env, separators=(",", ":"))

    lib.sfc_verify_command_line.argtypes = [
        ctypes.c_char_p,
        ctypes.c_char_p,
        ctypes.c_size_t,
        ctypes.c_int64,
        ctypes.c_int64,
        ctypes.c_void_p,
        ctypes.c_char_p,
        ctypes.c_size_t,
    ]
    lib.sfc_verify_command_line.restype = ctypes.c_int

    rs2 = lib.sfc_replay_create()
    try:
        rc = lib.sfc_verify_command_line(
            cmd_json.encode("utf-8"),
            UNIT_CMD_KEY,
            len(UNIT_CMD_KEY),
            ctypes.c_int64(cmd_ts_ms),
            ctypes.c_int64(120_000),
            rs2,
            err,
            err_sz,
        )
        assert rc == 0, (rc, err.value.decode())
    finally:
        lib.sfc_replay_destroy(rs2)

    print("SecureFirmwareCore ctypes smoke: OK")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
