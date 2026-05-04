# KY UFO / F2000-style drone — beginner setup for AeroTestBench

This guide walks you through capturing **observation-only** video from a consumer **WiFi streaming** quad (KY UFO–class, often sold as F2000-style hardware) and analyzing it with **AeroTestBench**. It does **not** teach flight tricks or bypassing the vendor app. AeroTestBench stays on the **bench side**: files, metrics, and optional **read-only** stream checks.

Deeper architecture and ethics live in [REAL_DRONE_MODULE.md](REAL_DRONE_MODULE.md) and [REAL_DRONE_INTEGRATION_REQUIREMENTS.md](REAL_DRONE_INTEGRATION_REQUIREMENTS.md). CLI details also appear in [src/AeroTestBench.RealDrone/Docs/overview.txt](../src/AeroTestBench.RealDrone/Docs/overview.txt).

---

## What you need

- The drone, battery, and propellers (see **Safety** below).
- A phone with the **KY UFO** (or equivalent vendor) app installed.
- A USB cable or cloud transfer path to copy video to your computer.
- This repository cloned on your PC, with **.NET 8** and (recommended) **FFmpeg/ffprobe** on `PATH` for best metadata.
- **OpenCvSharp** native runtimes for your OS (Windows/Linux are referenced in the project; macOS may need an extra step — see the overview linked above).

---

## Step-by-step: record first, analyze on the bench

### 1. Charge the drone battery

Use the charger that came with the kit. A full charge reduces mid-test brownouts that look like “bad video” in analysis.

### 2. Turn on the drone

Follow the manufacturer’s power sequence (often a short press, then long press on the battery button). Wait until the aircraft indicates it is ready (lights / beeps per manual).

### 3. Connect the phone to the drone WiFi hotspot

On the phone, open **Wi‑Fi settings** and join the drone’s network. Names vary; many look like **`FLOW-xxxxx`** or similar (letters/numbers differ by unit).

### 4. Open the KY UFO app

Launch the app **after** you are connected to the drone WiFi. The app uses that link for live control and video.

### 5. Confirm live video in the app

You should see a live preview. If the preview is black or frozen, skip ahead to **Troubleshooting** before you waste time recording.

### 6. Record a short test clip

Use either:

- **In-app recording** (if your app version supports it), or  
- **Screen recording** on the phone while the live preview is visible.

Keep the first test **short** (e.g. 10–30 seconds): easier to copy, decode, and debug.

### 7. Copy the file to your AeroTestBench machine

Create the folder if needed, then place the file here (example name):

`data/real_drone/session1.mp4`

You can use `.mp4` or `.mov` depending on what the phone exported. The path is relative to the **repository root** when you run the CLI from that folder.

### 8. Analyze the recording (observation only)

From the **repository root** (recommended):

```bash
dotnet run --project src/AeroTestBench.RealDrone.Cli -- analyze-video ./data/real_drone/session1.mp4
```

Optional CSV next to the clip:

```bash
dotnet run --project src/AeroTestBench.RealDrone.Cli -- analyze-video ./data/real_drone/session1.mp4 --csv ./data/real_drone/session1_analysis.csv
```

The tool prints timing, dropout heuristics, and a **stream quality score**. It does **not** fly the drone and does **not** send stick commands.

---

## Optional advanced mode: laptop on drone WiFi (live probe / live analyze)

Use this only on **your own** drone network, with URLs you **configured** — see [config/real_drone_stream_candidates.json](../config/real_drone_stream_candidates.json).

1. **Connect your laptop** to the same drone WiFi (or a lab setup you own and understand).
2. **Probe** candidate stream URLs (short sample per URL):

   ```bash
   dotnet run --project src/AeroTestBench.RealDrone.Cli -- probe-live-stream
   ```

   Add `--try-all` if you want every candidate tried after the first success.

3. If a URL works, you can run a **longer read** and full metrics:

   ```bash
   dotnet run --project src/AeroTestBench.RealDrone.Cli -- analyze-live-stream --duration 30
   ```

   Or pass an explicit URL:

   ```bash
   dotnet run --project src/AeroTestBench.RealDrone.Cli -- analyze-live-stream --endpoint "rtsp://192.168.x.x/live" --duration 30
   ```

These commands are **read-only** (OpenCV/FFmpeg open the stream). They do not bypass passwords or scan the public internet; see the code comments and [REAL_DRONE_MODULE.md](REAL_DRONE_MODULE.md).

---

## Troubleshooting

| Symptom | What to try |
|--------|--------------|
| **Phone says “Connected” but no internet** | **Expected.** The drone WiFi is a private link for the app, not home internet. |
| **App does not show video** | Toggle Wi‑Fi off/on, rejoin the drone network, **force-close** the app and reopen it. Stand closer to the drone and away from heavy interference. |
| **Laptop cannot find a stream URL** | Use **recorded video mode** (steps 6–8). Vendor streams differ; edit `config/real_drone_stream_candidates.json` only for **your** unit and network. |
| **Stream keeps dropping** | Reduce distance and obstacles; avoid crowded 2.4 GHz environments; lower resolution in the app if available. |
| **OpenCV / decode errors on PC** | Install FFmpeg, try re-encoding in HandBrake, or read [overview.txt](../src/AeroTestBench.RealDrone/Docs/overview.txt) for OS-specific OpenCV runtime notes. |

---

## Safety and practical habits

- **Do not fly indoors** near people, pets, glass, or fragile objects. Even small props can cut or shatter things.  
- For **bench testing** (no flight, props spinning only if needed): prefer **propellers removed** or a proper prop cage per your risk assessment.  
- Treat the drone as **not** “on the internet” when you are on its WiFi — still assume the link is **not** secret from nearby radios; do not type passwords you care about on untrusted networks.  
- This repo’s tools are for **measurement and learning**, not for defeating geo-fencing, no-fly logic, or vendor safety features.

When in doubt, **record on the phone** and analyze the file on the bench. That path is the most repeatable for beginners.

---

## Where to go next

- Compare runs or integrate with the REST API: [REAL_DRONE_MODULE.md](REAL_DRONE_MODULE.md).  
- CSV layout and comparison CLI: see repo `data/` examples and `compare-real-sim` in the RealDrone CLI help (`dotnet run --project src/AeroTestBench.RealDrone.Cli -- --help`).
