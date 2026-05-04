# Secure boot (simple explanation)

This project **simulates** a tiny slice of what **secure boot** does on real hardware.

## The problem

When a device powers on, it must decide **which software to execute**. If it runs **tampered** or
**unexpected** code, that code can steal secrets, damage hardware, or lie about what it is doing. Once
bad code is running, it is often **too late** to recover.

## The idea (chain of trust)

1. **Trust anchor** — You decide who is allowed to ship firmware (here: an **RSA public key** in
   `firmware/trusted_pubkey.pem`). Only someone with the matching **private** key can produce a valid
   signature.

2. **Measure firmware** — Compute **SHA-256** over the exact bytes of `firmware.bin`. If even one byte
   changes, the hash changes.

3. **Signed manifest** — `manifest.json` lists the expected hash, file name, version, and build
   timestamp. A **signature** covers a **canonical string** built from those fields. If an attacker
   edits the manifest or the binary without re-signing, verification **fails**.

4. **Verify before “execute”** — Our simulators (`SecureBootVerifier` in C++ / C#, `AeroTestBench.SecureBootSimulator`,
   `sfc_verify_secure_boot`) only report **ALLOWED** when both the **hash** and the **RSA signature** check
   out.

## What this is *not*

This is **not** a ROM bootloader, **not** eFuse programming, and **not** anti-rollback counters. It is a
**teaching** layout you can read and regenerate with `tools/generate_firmware_manifest.py`.
