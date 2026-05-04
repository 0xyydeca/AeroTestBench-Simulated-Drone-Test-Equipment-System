#!/usr/bin/env python3
"""
Regenerate firmware/manifest.json for the **educational** secure-boot simulator.

Steps (matches C++ / C# / SecureFirmwareCore verifiers):
  1. SHA-256 hash of firmware.bin (hex, lowercase).
  2. Build canonical UTF-8 string:
         {version}|{firmware_file}|{sha256_hash}|{build_timestamp}
  3. RSA PKCS#1 v1.5 signature over that string with SHA-256 (openssl dgst -sha256 -sign …).

Requires: openssl in PATH, firmware/demo_rsa_private.pem (demo only — never a production key).
"""

from __future__ import annotations

import argparse
import base64
import hashlib
import json
import subprocess
import sys
from datetime import datetime, timezone
from pathlib import Path


SCHEMA = "aerobench.secureboot.edu.v1"
SIG_ALG = "RSA-PKCS1-SHA256"


def repo_root() -> Path:
    return Path(__file__).resolve().parents[1]


def canonical_string(version: str, firmware_file: str, sha256_hex: str, build_timestamp: str) -> str:
    return f"{version}|{firmware_file}|{sha256_hex}|{build_timestamp}"


def sign_rsa_sha256_pkcs1(canonical: str, private_pem: Path) -> str:
    proc = subprocess.run(
        ["openssl", "dgst", "-sha256", "-sign", str(private_pem)],
        input=canonical.encode("utf-8"),
        capture_output=True,
        check=False,
    )
    if proc.returncode != 0:
        err = proc.stderr.decode("utf-8", errors="replace").strip()
        raise RuntimeError(f"openssl sign failed ({proc.returncode}): {err}")
    return base64.b64encode(proc.stdout).decode("ascii")


def main() -> int:
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument(
        "--firmware-dir",
        type=Path,
        default=repo_root() / "firmware",
        help="Directory containing firmware.bin, demo_rsa_private.pem, and output manifest.json",
    )
    p.add_argument("--version", default="1.0.0-demo")
    p.add_argument(
        "--firmware-file",
        default="firmware.bin",
        help="Filename relative to firmware-dir (stored in manifest and used for digest)",
    )
    p.add_argument(
        "--deterministic",
        action="store_true",
        help="Use fixed build_timestamp (for reproducible commits / CI)",
    )
    args = p.parse_args()

    fw_dir: Path = args.firmware_dir.resolve()
    bin_path = fw_dir / args.firmware_file
    priv = fw_dir / "demo_rsa_private.pem"
    out_manifest = fw_dir / "manifest.json"

    if not priv.is_file():
        print(f"Missing private key: {priv}", file=sys.stderr)
        return 2

    if not bin_path.is_file():
        print(f"Missing firmware image: {bin_path}", file=sys.stderr)
        return 2

    data = bin_path.read_bytes()
    sha_hex = hashlib.sha256(data).hexdigest()

    if args.deterministic:
        build_ts = "2026-04-30T12:00:00Z"
    else:
        build_ts = datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")

    canon = canonical_string(args.version, args.firmware_file, sha_hex, build_ts)
    try:
        sig_b64 = sign_rsa_sha256_pkcs1(canon, priv)
    except RuntimeError as e:
        print(str(e), file=sys.stderr)
        return 3

    manifest = {
        "schema": SCHEMA,
        "firmware_file": args.firmware_file,
        "sha256_hash": sha_hex,
        "version": args.version,
        "build_timestamp": build_ts,
        "signature_algorithm": SIG_ALG,
        "signature": sig_b64,
    }
    out_manifest.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote {out_manifest}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
