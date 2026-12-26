# Performance

- **Dates:** measured 2026-12-24 to 2026-12-26 on one laptop.
- **Paths:** evidence paths are relative to `D:\Lumen-Redesign-20261224\`.
- **Comparisons:** every "before" number comes from the baseline commit `5554b2a`, built for production with the same Next.js and Turbopack (`baseline-src/web`, `logs/baseline-build-turbo.txt`). The two builds were served side by side on ports 3400 and 3300.

## Hardware and software

| Item | Value (read from Windows CIM, not typed from memory) |
|---|---|
| Machine | HP ZBook Firefly 15 G8 |
| CPU | Intel Core i7-1185G7, 4 cores / 8 threads |
| Memory | 15.7 GB. Only 0.9–2.7 GB was free during the runs; commit charge was 32–33 of 36.5 GB. |
| GPUs | Intel Iris Xe (driver 32.0.101.7088), NVIDIA T500 4 GB (driver 32.0.15.9671) |
| OS | Windows 11 Pro 10.0.26300 |
| Browser | Microsoft Edge 159.0.4402.78, headless, driven by Playwright 1.66.1 |
| Server | `next start` (Node v24.18.0) on the same machine |

### Load on the machine

The laptop was never idle.

- Background CPU was 9–27 % early on and reached 100 % on 2026-12-25 and 2026-12-26. Other applications (Chrome, Teams, an Edge WebView) were running throughout.
- A Python process from another session used about one core from 2026-12-24 14:10 onwards. It was not stopped, because it is not part of this work.
- The laptop also suspended twice during runs, and two measurement runs were cut short by this (`logs/perf-sw-before-final3.txt`: `ERR_NETWORK_IO_SUSPENDED`).

**Only back-to-back pairs are compared below.** Absolute times from different hours are not comparable.

## Two renderers

| Name | What it is | How it was selected |
|---|---|---|
| GPU | ANGLE on Direct3D 11, Intel Iris Xe | Headless Edge's default. Scripts set `LUMEN_GPU=1`. |
| Software | SwiftShader: WebGL drawn on the CPU, standing in for a machine without usable graphics acceleration | `--use-angle=swiftshader --enable-unsafe-swiftshader --ignore-gpu-blocklist` |

No low-end hardware was available. The software renderer is the stand-in for a weak device, and it is harsher than most real integrated GPUs.

## 1. First download per world page

Bytes seen by the browser in one world visit, from `perf/gpu-before/gpu-before-perf.json` and `perf/gpu-after-final/gpu-after-final-perf.json`.

| World | Before | After |
|---|---|---|
| Hub | 93.6 MB | 1.25 MB |
| Ancient Rome | 94.6 MB | 2.35 MB |
| Museum | 93.8 MB | 1.49 MB |
| Classroom | 94.1 MB | 1.77 MB |
| Café | 93.2 MB | 1.34 MB |

The baseline started the 88 MB studio-voice download on every page load. Now it loads only on request, or 1.5 s after the world is live on a fast desktop connection.

JavaScript for the first view, from `perf/js-weight-before-turbo.json` and `perf/js-weight-final.json`:

| Page | Before (encoded / decoded) | After |
|---|---|---|
| Portal `/` | 414.2 KB / 1,404.8 KB | 409.1 KB / 1,391.7 KB |
| `/world/ancient-rome` | 396.7 KB / 1,352.8 KB | 427.1 KB / 1,444.8 KB |

Rome's two rebuilt guide models are 1.48 MB and 1.63 MB, which compress to about 1.24 MB and 1.32 MB over gzip.

## 2. GPU (Iris Xe): time to a live world and frame pacing

Back-to-back runs, 1440 × 900. "Live" means navigation until the 3D world is interactive.

| World | Before: live | After, first build | After, final | Frame time (all runs) |
|---|---|---|---|---|
| Hub | 3.3 s | 4.5 s | 3.5 s | median 16.7 ms, p95 16.8 ms (60 fps) |
| Ancient Rome | 1.5 s | 4.3 s | 2.0 s | same |
| Museum | 1.3 s | 3.1 s | 1.9 s | same |
| Classroom | 1.7 s | 3.7 s | 2.1 s | same |
| Café | 1.7 s | 3.3 s | 2.3 s | same |

Sources: `perf/gpu-before`, `perf/gpu-after`, `perf/gpu-after-final`.

What changed between the first and final builds:

- **One skeleton per guide.** Bone-texture uploads in the 4 s after load fell from 3,756 to 512 (baseline 480).
- **Shaders compiled before the first frame** (`compileAsync`), instead of blocking about 2.2 s on first use.

The worlds are still 0.2–0.6 s slower to go live than the baseline. They hold more geometry (Rome's amphitheatre, crowd and aqueduct) and more shader programs (31 against 17).

Walking speed (`logs/fps-probe-gpu-final.txt`, `-b.txt`):

| Viewport | Frame rate | Distance walked in 5 s | Expected at full speed |
|---|---|---|---|
| 1440 × 900 | 60.02 fps; repeat run 60.08 fps | 20.26 m | 21.0 m |
| 390 × 844 | 60.12 fps | 20.26 m | 21.0 m |

## 3. Software rendering (SwiftShader)

### Back-to-back pair (`perf/sw-before-final`, `perf/sw-after-final`)

| World | Before: live | After: live | Before: frame median | After: frame median |
|---|---|---|---|---|
| Hub | 12.8 s | 13.6 s | 1,167 ms | 333 ms |
| Ancient Rome | 10.6 s | 14.7 s | 833 ms | 300 ms |
| Museum | 10.4 s | 13.8 s | 1,967 ms | 333 ms |
| Classroom | 12.5 s | 13.9 s | 850 ms | 217 ms |
| Café | 16.3 s | 14.2 s | 1,600 ms | 450 ms |

- **Frames:** once live, they are 2.8–5.9× faster. Adaptive quality starts at half resolution with no shadows.
- **Start-up:** four of five worlds take longer to go live, because the scenes are larger. This is open issue O4.
- **Not measured on this pair:** this run predates the remembered software detection (`lib/gpu.ts`), which removes one or two WebGL contexts from every world load after the first.

### Under heavy load (100 % CPU, 2026-12-25 and 2026-12-26)

These runs were not strictly back to back, and the laptop suspended in between. They show direction only.

| World | Before (`perf/sw-before-final2`) | After, with remembered detection (`perf/sw-after-final3`) |
|---|---|---|
| Hub | 46.9 s | 18.4 s |
| Ancient Rome | 32.8 s | 15.7 s |
| Museum | 52.2 s | 21.7 s |
| Classroom | 34.0 s | 24.8 s |
| Café | 58.1 s | 22.2 s |

### Walking on software rendering

| Run | Viewport | Frame rate | Distance in 5 s |
|---|---|---|---|
| Before the walking fix (`logs/fps-probe-before.txt`) | 1440 × 900 | 1.12 fps | 0.76 m |
| After (`logs/fps-probe-after.txt`, dev server) | 1440 × 900 | 6.6 fps | 19.0 m |
| After (`logs/fps-probe-after.txt`) | 390 × 844 | 10.0 fps | 20.3 m |
| After, production, busier machine (`logs/fps-probe-prod-final.txt`) | 1440 × 900 / 390 × 844 | 4.0 / 11.4 fps | 12.0 / 20.0 m |
| After, final, heavy load (`logs/fps-probe-sw-final.txt`, `-b.txt`) | 1440 × 900 / 390 × 844 | 1.2–2.1 / 6.3–6.5 fps | 6.3 / 13.4–13.8 m |

Walking advances in fixed 50 ms steps, so the distance covered depends on how much time passes, not on how many frames are drawn. It stays near full speed until a single frame takes longer than 0.25 s; below about 4 fps, the visitor walks more slowly.

## 4. Portal after a world (back-to-back, `logs/portal-click-ab.txt`)

Time from clicking "Worlds" in a world to the portal being usable:

| Renderer | Before | After |
|---|---|---|
| Software | 18.8 s, including one 10.8 s freeze while the live Kai's WebGL context was created | 3.1 s; the portal keeps Kai's portrait and creates no context |
| GPU | 3.4 s | 2.8 s; live Kai, unchanged |

Instrumented WebGL timings on software rendering (`logs/portal-webgl-probes.txt`, scripts in `web-e2e/portal_*.py`):

- Creating the live Kai's context took 5.7–26 s.
- Creating a plain context took 0.16–6.7 s.

Both varied with machine load.

## 5. What is not measured

- Real phones, tablets and low-end PCs.
- Safari and Firefox.
- Network throttling, such as 4G or slow 3G. All runs used a local server.
- Memory over a long session.
- Kokoro voice synthesis speed, because voices were off in tests.
- The hosted model's answer latency. Tests used a local stub with a 400 ms artificial delay.
