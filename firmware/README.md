# Demo firmware bundle (secure boot simulator)

This folder is a **portfolio artifact** for a **fake secure boot** flow. It is **not** production firmware.

## What is secure boot? (simple)

**Secure boot** is the idea that the machine **checks firmware before it runs it**. We compute a
**fingerprint** (SHA-256) of the firmware file, and a **publisher signature** (RSA) over a short
**canonical text** built from the manifest. If someone changes **`firmware.bin`** or any **signed**
manifest field without re-signing with the **private** key, the **public** key check fails and boot is
**denied**. This repo simulates that decision in software; a real SoC does similar steps in **boot ROM**
with keys in **fuses**.

## Files

| File | Role |
|------|------|
| `firmware.bin` | Simulated flash image (opaque bytes). |
| `manifest.json` | Schema **`aerobench.secureboot.edu.v1`**: `firmware_file`, `sha256_hash`, `version`, `build_timestamp`, `signature` (RSA PKCS#1 + SHA-256 over `version\|firmware_file\|sha256_hash\|build_timestamp`). |
| `trusted_pubkey.pem` | **Public** trust anchor used by verifiers (`SecureBootVerifier`, `sfc_verify_secure_boot`, .NET Core). |
| `demo_rsa_private.pem` | **Demo-only** signing key — **rotate or delete** if you fork for anything serious. |

## Regenerate `manifest.json`

From the repository root (requires **openssl** on `PATH`):

```bash
python3 tools/generate_firmware_manifest.py --deterministic
```

`--deterministic` pins `build_timestamp` so CI and committed artifacts stay stable; omit it to stamp
the current UTC time.

More detail: [docs/SECURE_BOOT_SIMPLE.md](../docs/SECURE_BOOT_SIMPLE.md).
