#!/usr/bin/env python3
"""
Embedded-style security test harness — drives **SecureFirmwareCore** (C ABI / C++ impl) via **ctypes**.

This demonstrates how teams often **script black-box tests** against a stable native library: generate
signed JSON on the host (same canonical strings as **AeroTestBench.Core**), call `sfc_*` entry points,
and assert on **numeric result codes** + error buffers — similar to lab bring-up for a security MPU or
coprocessor stub.

**Prerequisite:** build the shared library (`make native` or CMake superbuild) so `SecureFirmwareCore`
appears under `build/cmake-unix/`.
"""
from __future__ import annotations

import base64
import ctypes
import hashlib
import hmac
import json
import sys
import uuid
from pathlib import Path


# Same demo material as `tools/test_secure_firmware_core.py` (aligned with Core).
DEMO_HMAC_KEY = b"AERO-DEMO-TELEMETRY-HMAC-KEY-32!"
UNIT_CMD_KEY = b"unit-test-tcp-cmd-hmac-key-32b!"

SFC_OK = 0
SFC_ERR_PARSE = 1
SFC_ERR_SCHEMA = 2
SFC_ERR_HMAC = 3
SFC_ERR_REPLAY = 4
SFC_ERR_TIMESTAMP = 5
SFC_ERR_SEQUENCE_MISMATCH = 6
SFC_ERR_COMMAND_ALLOWLIST = 7
SFC_ERR_BOOT_DIGEST = 11


def repo_root() -> Path:
    return Path(__file__).resolve().parents[1]


def find_secure_firmware_core() -> Path:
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
        "SecureFirmwareCore not found. Build native targets first (e.g. `make native` from repo root)."
    )


def load_sfc():
    return ctypes.CDLL(str(find_secure_firmware_core()))


def bind_common(lib: ctypes.CDLL, err_buf: ctypes.Array) -> None:
    lib.sfc_replay_create.restype = ctypes.c_void_p
    lib.sfc_replay_destroy.argtypes = [ctypes.c_void_p]
    lib.sfc_replay_reset.argtypes = [ctypes.c_void_p]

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

    lib.sfc_verify_secure_boot.argtypes = [
        ctypes.c_char_p,
        ctypes.c_char_p,
        ctypes.c_size_t,
        ctypes.c_char_p,
        ctypes.c_char_p,
        ctypes.c_size_t,
    ]
    lib.sfc_verify_secure_boot.restype = ctypes.c_int


def build_telemetry_datagram(
    *,
    seq: int,
    ts_iso: str,
    ts_ms: int,
    device_id: str,
    packet_id: uuid.UUID,
    battery: float = 90.0,
) -> str:
    inner = {
        "sequence": seq,
        "timestampUtc": ts_iso,
        "deviceId": device_id,
        "batteryPercent": battery,
        "temperatureCelsius": 25.0,
        "altitudeMeters": 10.0,
        "speedMetersPerSecond": 0.0,
        "latitudeDegrees": 0.0,
        "longitudeDegrees": 0.0,
        "motorRpm": 1000.0,
        "activeFault": "NONE",
    }
    payload_json = json.dumps(inner, separators=(",", ":"))
    guid_n = packet_id.hex
    prefix = f"AUTHv1|{guid_n}|{seq}|{ts_ms}|".encode("utf-8")
    canonical = prefix + payload_json.encode("utf-8")
    mac = hmac.new(DEMO_HMAC_KEY, canonical, hashlib.sha256).digest()
    mac_b64 = base64.b64encode(mac).decode("ascii")
    envelope = {
        "schema": "aerobench.auth.v1",
        "packetId": str(packet_id),
        "sequence": seq,
        "timestampUtc": ts_iso,
        "algorithm": "HMAC-SHA256",
        "payloadJson": payload_json,
        "mac": mac_b64,
    }
    return json.dumps(envelope, separators=(",", ":"))


def build_command_json(*, seq: int, ts_iso: str, ts_ms: int, command_line: str, key: bytes) -> str:
    cmd_canon = f"CMDv1|{seq}|{ts_ms}|{command_line}".encode("utf-8")
    cmd_mac = hmac.new(key, cmd_canon, hashlib.sha256).digest()
    return json.dumps(
        {
            "schema": "aerobench.cmd.v1",
            "sequence": seq,
            "timestampUtc": ts_iso,
            "algorithm": "HMAC-SHA256",
            "commandLine": command_line,
            "mac": base64.b64encode(cmd_mac).decode("ascii"),
        },
        separators=(",", ":"),
    )


def report(idx: int, title: str, ok: bool, detail: str = "") -> None:
    status = "PASS" if ok else "FAIL"
    extra = f" — {detail}" if detail else ""
    print(f"{idx:02d}. {title}: {status}{extra}")


def main() -> int:
    err_sz = 512
    err = ctypes.create_string_buffer(err_sz)

    try:
        lib = load_sfc()
    except FileNotFoundError as e:
        for i, title in enumerate(
            [
                "Valid telemetry packet",
                "Tampered telemetry packet",
                "Replayed telemetry packet",
                "Expired telemetry packet",
                "Valid command packet",
                "Unknown command packet",
                "Tampered command packet",
                "Replayed command packet",
                "Modified firmware image",
                "Valid firmware image",
            ],
            start=1,
        ):
            report(i, title, False, str(e))
        return 2

    bind_common(lib, err)

    ts_iso = "2026-05-10T10:00:00Z"
    ts_ms = 1_778_407_200_000
    max_skew = 120_000
    clock = ts_ms
    pid = uuid.UUID("a1b2c3d4-e5f6-4789-a012-3456789abcde")
    device = "HARNESS-UUT-1"

    passed = 0
    n = 0

    # --- 1. Valid telemetry ---
    n += 1
    dg = build_telemetry_datagram(seq=2000, ts_iso=ts_iso, ts_ms=ts_ms, device_id=device, packet_id=pid)
    rs = lib.sfc_replay_create()
    try:
        r = lib.sfc_verify_telemetry_datagram(
            dg.encode("utf-8"),
            DEMO_HMAC_KEY,
            len(DEMO_HMAC_KEY),
            ctypes.c_int64(clock),
            ctypes.c_int64(max_skew),
            rs,
            err,
            err_sz,
        )
        ok = r == SFC_OK
        if ok:
            passed += 1
        report(n, "Valid telemetry packet", ok, f"sfc={r} {err.value.decode()!r}" if not ok else "")
    finally:
        lib.sfc_replay_destroy(rs)

    # --- 2. Tampered telemetry (re-embed inner JSON with changed field; MAC unchanged → HMAC mismatch) ---
    n += 1
    dg2 = build_telemetry_datagram(seq=2001, ts_iso=ts_iso, ts_ms=ts_ms, device_id=device, packet_id=pid)
    env2 = json.loads(dg2)
    inner2 = json.loads(env2["payloadJson"])
    inner2["batteryPercent"] = 91.0
    env2["payloadJson"] = json.dumps(inner2, separators=(",", ":"))
    tampered_str = json.dumps(env2, separators=(",", ":"))
    rs = lib.sfc_replay_create()
    try:
        r = lib.sfc_verify_telemetry_datagram(
            tampered_str.encode("utf-8"),
            DEMO_HMAC_KEY,
            len(DEMO_HMAC_KEY),
            ctypes.c_int64(clock),
            ctypes.c_int64(max_skew),
            rs,
            err,
            err_sz,
        )
        ok = r == SFC_ERR_HMAC
        if ok:
            passed += 1
        report(n, "Tampered telemetry packet", ok, f"expected HMAC({SFC_ERR_HMAC}) got {r}")
    finally:
        lib.sfc_replay_destroy(rs)

    # --- 3. Replayed telemetry ---
    n += 1
    dg3 = build_telemetry_datagram(seq=2002, ts_iso=ts_iso, ts_ms=ts_ms, device_id=device, packet_id=pid)
    rs = lib.sfc_replay_create()
    try:
        r1 = lib.sfc_verify_telemetry_datagram(
            dg3.encode("utf-8"),
            DEMO_HMAC_KEY,
            len(DEMO_HMAC_KEY),
            ctypes.c_int64(clock),
            ctypes.c_int64(max_skew),
            rs,
            err,
            err_sz,
        )
        r2 = lib.sfc_verify_telemetry_datagram(
            dg3.encode("utf-8"),
            DEMO_HMAC_KEY,
            len(DEMO_HMAC_KEY),
            ctypes.c_int64(clock),
            ctypes.c_int64(max_skew),
            rs,
            err,
            err_sz,
        )
        ok = r1 == SFC_OK and r2 == SFC_ERR_REPLAY
        if ok:
            passed += 1
        report(n, "Replayed telemetry packet", ok, f"first={r1} second={r2}")
    finally:
        lib.sfc_replay_destroy(rs)

    # --- 4. Expired telemetry (verifier clock far ahead of packet timestamp) ---
    n += 1
    dg4 = build_telemetry_datagram(seq=2003, ts_iso=ts_iso, ts_ms=ts_ms, device_id=device, packet_id=pid)
    rs = lib.sfc_replay_create()
    try:
        stale_clock = ts_ms + 200_000
        r = lib.sfc_verify_telemetry_datagram(
            dg4.encode("utf-8"),
            DEMO_HMAC_KEY,
            len(DEMO_HMAC_KEY),
            ctypes.c_int64(stale_clock),
            ctypes.c_int64(max_skew),
            rs,
            err,
            err_sz,
        )
        ok = r == SFC_ERR_TIMESTAMP
        if ok:
            passed += 1
        report(n, "Expired telemetry packet", ok, f"expected TIMESTAMP({SFC_ERR_TIMESTAMP}) got {r}")
    finally:
        lib.sfc_replay_destroy(rs)

    # --- 5. Valid command ---
    n += 1
    cmd = build_command_json(seq=50, ts_iso=ts_iso, ts_ms=ts_ms, command_line="STATUS", key=UNIT_CMD_KEY)
    rs = lib.sfc_replay_create()
    try:
        r = lib.sfc_verify_command_line(
            cmd.encode("utf-8"),
            UNIT_CMD_KEY,
            len(UNIT_CMD_KEY),
            ctypes.c_int64(clock),
            ctypes.c_int64(max_skew),
            rs,
            err,
            err_sz,
        )
        ok = r == SFC_OK
        if ok:
            passed += 1
        report(n, "Valid command packet", ok, f"sfc={r}")
    finally:
        lib.sfc_replay_destroy(rs)

    # --- 6. Unknown command (allowlist) ---
    n += 1
    bad_cmd = build_command_json(
        seq=51, ts_iso=ts_iso, ts_ms=ts_ms, command_line="EVIL_UNKNOWN_VERB", key=UNIT_CMD_KEY
    )
    rs = lib.sfc_replay_create()
    try:
        r = lib.sfc_verify_command_line(
            bad_cmd.encode("utf-8"),
            UNIT_CMD_KEY,
            len(UNIT_CMD_KEY),
            ctypes.c_int64(clock),
            ctypes.c_int64(max_skew),
            rs,
            err,
            err_sz,
        )
        ok = r == SFC_ERR_COMMAND_ALLOWLIST
        if ok:
            passed += 1
        report(n, "Unknown command packet", ok, f"expected ALLOWLIST({SFC_ERR_COMMAND_ALLOWLIST}) got {r}")
    finally:
        lib.sfc_replay_destroy(rs)

    # --- 7. Tampered command (bump sequence in JSON; MAC still for seq 52 → HMAC mismatch) ---
    n += 1
    good_cmd = build_command_json(seq=52, ts_iso=ts_iso, ts_ms=ts_ms, command_line="STATUS", key=UNIT_CMD_KEY)
    cmd_obj = json.loads(good_cmd)
    cmd_obj["sequence"] = 53
    tcmd_str = json.dumps(cmd_obj, separators=(",", ":"))
    rs = lib.sfc_replay_create()
    try:
        r = lib.sfc_verify_command_line(
            tcmd_str.encode("utf-8"),
            UNIT_CMD_KEY,
            len(UNIT_CMD_KEY),
            ctypes.c_int64(clock),
            ctypes.c_int64(max_skew),
            rs,
            err,
            err_sz,
        )
        ok = r == SFC_ERR_HMAC
        if ok:
            passed += 1
        report(n, "Tampered command packet", ok, f"expected HMAC({SFC_ERR_HMAC}) got {r}")
    finally:
        lib.sfc_replay_destroy(rs)

    # --- 8. Replayed command ---
    n += 1
    cmd8 = build_command_json(seq=60, ts_iso=ts_iso, ts_ms=ts_ms, command_line="STATUS", key=UNIT_CMD_KEY)
    rs = lib.sfc_replay_create()
    try:
        a = lib.sfc_verify_command_line(
            cmd8.encode("utf-8"),
            UNIT_CMD_KEY,
            len(UNIT_CMD_KEY),
            ctypes.c_int64(clock),
            ctypes.c_int64(max_skew),
            rs,
            err,
            err_sz,
        )
        b = lib.sfc_verify_command_line(
            cmd8.encode("utf-8"),
            UNIT_CMD_KEY,
            len(UNIT_CMD_KEY),
            ctypes.c_int64(clock),
            ctypes.c_int64(max_skew),
            rs,
            err,
            err_sz,
        )
        ok = a == SFC_OK and b == SFC_ERR_REPLAY
        if ok:
            passed += 1
        report(n, "Replayed command packet", ok, f"first={a} second={b}")
    finally:
        lib.sfc_replay_destroy(rs)

    # --- 9. Modified firmware image ---
    n += 1
    fw_dir = repo_root() / "firmware"
    try:
        manifest = (fw_dir / "manifest.json").read_text(encoding="utf-8")
        image = bytearray((fw_dir / "firmware.bin").read_bytes())
        pubkey = (fw_dir / "trusted_pubkey.pem").read_text(encoding="utf-8")
        if len(image) > 0:
            image[0] ^= 0xFF
        r = lib.sfc_verify_secure_boot(
            manifest.encode("utf-8"),
            bytes(image),
            len(image),
            pubkey.encode("utf-8"),
            err,
            err_sz,
        )
        ok = r == SFC_ERR_BOOT_DIGEST
        if ok:
            passed += 1
        report(n, "Modified firmware image", ok, f"expected BOOT_DIGEST({SFC_ERR_BOOT_DIGEST}) got {r}")
    except OSError as e:
        report(n, "Modified firmware image", False, str(e))

    # --- 10. Valid firmware image ---
    n += 1
    try:
        manifest = (fw_dir / "manifest.json").read_text(encoding="utf-8")
        image = (fw_dir / "firmware.bin").read_bytes()
        pubkey = (fw_dir / "trusted_pubkey.pem").read_text(encoding="utf-8")
        r = lib.sfc_verify_secure_boot(
            manifest.encode("utf-8"),
            image,
            len(image),
            pubkey.encode("utf-8"),
            err,
            err_sz,
        )
        ok = r == SFC_OK
        if ok:
            passed += 1
        report(n, "Valid firmware image", ok, f"sfc={r} {err.value.decode()!r}" if not ok else "")
    except OSError as e:
        report(n, "Valid firmware image", False, str(e))

    print()
    print(f"Summary: {passed}/{n} checks passed")
    return 0 if passed == n else 1


if __name__ == "__main__":
    raise SystemExit(main())
