# AeroTestBench — Debugging guide (beginner-friendly)

This project uses **Microsoft.Extensions.Logging** with **Serilog** under the hood: messages appear in the **console** and are also written to **rolling files** under the **`logs/`** folder (next to where you started the process, usually the project directory when you use `dotnet run`).

Each program writes its own daily file, for example:

- `logs/AeroTestBench.DeviceSimulator-20260430.log`
- `logs/AeroTestBench.TestStation-20260430.log`
- `logs/AeroTestBench.Api-20260430.log`

Search these files when something “worked yesterday” but not today: timestamps and exception stacks are your best evidence.

---

## 1. How to tell if UDP telemetry is working

**UDP** carries one JSON object per datagram from the **device simulator** to the **test station**.

### What “working” looks like

1. **Start order:** run **DeviceSimulator** first, then **TestStation** (so something is listening on the UDP port before packets arrive).
2. In the **test station** log (console and `logs/AeroTestBench.TestStation-*.log`), you should see lines like:
   - **“UDP telemetry received”** with `Seq`, `DeviceId`, and sensor fields.
3. In the **device simulator** log, you should see:
   - **“UDP telemetry sent”** with host, port, and byte count.

### If you see nothing on the bench

| Check | What to do |
|--------|------------|
| Wrong UDP port | Simulator defaults to **127.0.0.1:5005**. Test station listens on **5005** unless you passed `--udp`. Both sides must match. |
| Simulator stopped | Run `START` at the device TCP prompt if telemetry was stopped. |
| Firewall / VPN | Rare on localhost; try disabling VPN or allowlisting `dotnet` for UDP. |

### If you see “Invalid telemetry received”

The UDP payload was **not** valid JSON for a `TelemetryFrame` (wrong shape, typo, or fault injection **INVALID_TELEMETRY**). Compare the **preview** in the log with a known-good sample from `TelemetryJsonSerializerTests` or the simulator’s console **Debug** output.

---

## 2. How to tell if TCP commands are working

**TCP** is used for **reliable commands** (device simulator port **6000** by default; test station **OperatorConsole** connects there; the **API** also opens a short-lived TCP client when you `POST /commands`).

### Device simulator (server)

Look for:

- **“TCP command server listening”** — server is up.
- **“TCP command received”** — a line arrived from a client.
- **“TCP command response sent”** — a reply was written.

### Test station (client)

Look for:

- **“TCP connected to device”** — connection succeeded.
- **“TCP command sent”** / **“TCP command response”** — round-trip worked.

### If connection fails

| Symptom | Likely cause | Fix |
|---------|----------------|-----|
| Connect error in logs | Simulator not running | Start **DeviceSimulator** first. |
| Wrong host/port | Defaults `127.0.0.1:6000` | Use `--device-host` / `--device-tcp` on the test station, or fix **API** `appsettings.json` `DeviceSimulator:Host` / `TcpPort`. |
| Hangs, then timeout | **INJECT_FAULT TCP_TIMEOUT** on device | Send **`CLEAR_FAULTS`** on the device TCP port (or restart simulator). |

---

## 3. How to debug failed tests

“Tests” here means **automated limit checks** on each telemetry frame (`TELEM-LIMITS` PASS/FAIL) and optional **diagnostics**.

### In the test station logs

- **“Test result PASS”** — frame passed thresholds and had no blocking fault flag.
- **“Test result FAIL”** — read the **Detail** field: it often names **ActiveFault** or an out-of-range field (battery, temperature, RPM, etc.).
- **“Troubleshooting”** — extra context for a failed limits check (sequence, fault summary).

### Typical workflow

1. Reproduce with **DeviceSimulator** + **TestStation** running.
2. Note the **sequence number** and time in the FAIL line.
3. Open **`logs/AeroTestBench.TestStation-*.log`** and search for that **Seq** or **TestId**.
4. If the failure mentions **ActiveFault**, clear or fix fault injection: **`CLEAR_FAULTS`** on the device TCP console.

### For unit tests (`dotnet test`)

Run with normal verbosity first. If a test fails, run:

```bash
dotnet test AeroTestBench.sln --logger "console;verbosity=detailed"
```

The failure message points to the validator, parser, or store under test—no UDP/TCP required for most tests.

---

## 4. How to debug API issues

### Quick checks

1. **`GET /health`** — if this fails, the API process is not running or the URL/port is wrong.
2. **`logs/AeroTestBench.Api-*.log`**
   - **“REST API command received”** — the HTTP layer accepted your `POST /commands` body.
   - **“REST API command failed to reach device”** — TCP to the simulator failed (see section 2).
3. **`appsettings.json`** — **`DeviceSimulator:Host`** and **`TcpPort`** must match the running simulator.

### Common API mistakes

| Problem | Fix |
|---------|-----|
| 502 from `/commands` | Start the **device simulator**; confirm host/port in config. |
| 400 “Unsupported command” | Verb must be in the allowed list; for `INJECT_FAULT`, include the fault name in `command` or `argument` per API shape. |
| Empty telemetry in API | The API does not listen for UDP by default. Use the test station, **`POST /ingest/telemetry`**, or seed data (`Bench:SeedDemoDataOnStartup`). |

---

## 5. Secure boot simulator

| Problem | Fix |
|---------|-----|
| `Missing trusted_pubkey.pem` | Run the tool from the **repository root**, or pass the full path to the **`firmware/`** directory as the first argument. |
| Boot always **DENIED** after editing `firmware.bin` | Run **`python3 tools/generate_firmware_manifest.py`** (or recompute **SHA-256**, update **`sha256_hash`**, rebuild **`version\|firmware_file\|sha256_hash\|build_timestamp`**, and **re-sign** — see `firmware/README.md`). |

---

## 6. Common problems and fixes

| Problem | What the logs may show | Fix |
|---------|-------------------------|-----|
| No UDP on bench | No “UDP telemetry received” | Start simulator → test station; matching ports; `START` on device. |
| “Telemetry authentication failed” / no telemetry with auth on | HMAC mismatch or unsigned sender | Use the **same** `--hmac-key` / **`AEROTESTBENCH_TELEMETRY_HMAC_KEY`** on device and bench, or run both with **`--telemetry-plain`**. |
| “Telemetry replay rejected” after restarting only the simulator | Sequences reset to low values while bench remembers old high water mark | **Restart the test station** (or change **`deviceId`**) after a simulator restart so per-device sequence state clears. |
| `ERROR SECURE_COMMAND_REQUIRED` on TCP | Bench/API still signing but device started with **`--tcp-plain-commands`** | Match modes: either remove **`--tcp-plain-commands`** from the device or add **`--tcp-plain-commands`** to the bench and set **`DeviceSimulator:UseSecureTcpCommands`: false** in the API. |
| `ERROR REPLAY_COMMAND` / `ERROR STALE_TIMESTAMP` / `ERROR BAD_MAC` | Reused signed line, clock skew, or PSK mismatch | Send a **new** command from the client (sequence advances); sync clocks (NTP); align **`--hmac-key`** / **`AEROTESTBENCH_*_HMAC_KEY`** / **`appsettings.json`** PSKs. |
| Sequence jumps / “Possible lost UDP” | Warnings about gaps | Normal under **UDP_LOSS** injection; otherwise check network or rate. |
| Malformed UDP storms | “Invalid telemetry received” | Fix JSON source or **`CLEAR_FAULTS`** after **INVALID_TELEMETRY** test. |
| Fault stuck on | “ActiveFault” in FAIL detail | **`CLEAR_FAULTS`** or **`RESET_FAULTS`** on device TCP. |
| Log directory missing | (first run) | Created automatically on startup; ensure the process **current directory** is writable (run from repo or project folder). |
| Too much log noise | Many “UDP telemetry sent” lines | Lower **Serilog** minimum level in `BenchLogging.cs` (advanced), or reduce telemetry rate with **`SET_RATE`**. |

---

## 7. Log levels (cheat sheet)

| Level | When it is used (in this repo) |
|-------|--------------------------------|
| **Information** | Startup, UDP sent/received summaries, TCP command/response, REST command received, PASS results |
| **Warning** | FAIL limits, fault injection, malformed telemetry, TCP retry, API command could not reach device |
| **Error** | TCP connect failure, UDP send/receive failures |
| **Debug / Trace** | Driver snapshots, verbose frame JSON (mostly simulator) |

When in doubt, **attach the relevant section of the log file** (with secrets redacted) when asking for help—that is what engineers use to “replay” what happened.
