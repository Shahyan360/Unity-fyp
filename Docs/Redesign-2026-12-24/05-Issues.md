# Issues and resolution report

- **Status:** as of 2026-12-24 on branch `odyvia-redesign-20261224`.
- **Paths:** evidence paths are relative to `D:\Lumen-Redesign-20261224\`.

This list makes no claim that the build is free of bugs. It records:

- what was found;
- what was fixed, and how the fix was checked;
- what is still open;
- what was never tested.

## Issues the brief named

| # | Issue | Status | How it was checked |
|---|---|---|---|
| B1 | Guides were not distinct, and some outfits did not suit their world | **Fixed (web).** Aurelius was rebuilt in a linen tunic, skirt, belt and sash, and Lucius in a red tunic, baldric, leg wraps and boots. Maya was replaced by a new base avatar in casual clothes. | Blender front and back renders `characters/out2/romans-front-back-v7.jpg`; live renderer `screenshots/skeleton-share/rome-talk-ui.png`, `rome-lucius-talk.png` |
| B2 | Hats and accessories that do not fit | **Fixed by removal.** No guide wears a hat; Maya's chef toque is gone. The remaining accessories are the belts, sash and baldric, which follow the body. | Belt close-ups `characters/out2/aurelius-belt-zoom-v7.jpg`, `lucius-belt-zoom-v7.jpg` |
| B3 | People should be seated where it makes sense; the Colosseum needs a crowd | **Done (web).** A seated, cheering crowd fills the cavea in `set-pieces.ts`. | `screenshots/stills-final/still-ancient-rome.png`, `reports/before-after-worlds.jpg` (Rome row). Unity scenes were not changed for this. |
| B4 | Exhibit labels overlap | **Fixed (web).** Walk-mode labels are decluttered. | `web-e2e/label_overlap.py` → `screenshots/labels/label-overlap.json`: 0 overlapping pairs and 0 under the header, in 10 viewpoints across 4 worlds. Unity labels: **not checked on screen.** |
| B5 | Missing glyphs (boxes in place of characters) | **Checked statically (Unity).** The 4 characters in script strings that are outside the TextMeshPro static atlas (→ −, │ ●) all exist in the fallback font's source file (LiberationSans.ttf, 2,294 mapped code points). The web uses Inter and Fraunces, which cover these characters. | A cmap parse of the font files. **Not seen on screen in Unity.** |
| B6 | Earth preview: distracting green geometry | **Changed, not seen.** The floating green sphere is replaced by three flattened land patches on the globe (`GuideExhibitCatalog.cs`, `MakeLand`). | Compiles (Roslyn: 0 errors). The Unity editor would not start in batch mode (exit 198), so it was not rendered. Before: `baseline/earth-0.png` … `earth-3.png` |
| B7 | Classroom board in chroma-key green | **Changed, not seen.** `Board_2c` gets its own slate-tinted material copy (`LumenClassroomFinishing.cs`). | Same as B6. Before: `baseline/green-board-crop.png` |
| B8 | Visitors download for minutes before using the site | **Fixed.** The 88 MB studio voices no longer start at page load. They load on request, or 1.5 s after the world is live on a fast desktop link. | Bytes per world page: 93.2–94.6 MB in the baseline, 1.25–2.35 MB after (`perf/gpu-before`, `perf/gpu-after-final`) |
| B9 | Answers must work for any visitor | **Done in code, tested against a stub.** Hosted Gemma 4 31B, falling back to gpt-oss-120b, then to verified notes offline. | e2e "typed question streams an answer" and "fallback: with Live AI down …". **The hosted models were not called in this pass:** no deploy and no OIDC token locally. |

## Found during the work and fixed

Each fix is described in [04-Implementation-Log §7](04-Implementation-Log.md#7-bugs-found-by-testing-and-fixed).

| # | Issue | Evidence of fix |
|---|---|---|
| F1 | Bone textures re-uploaded about 15 times a frame in Rome | Texture uploads in 4 s: 3,756 → 512 (baseline 480) |
| F2 | Rome's first frame blocked the main thread for about 2.2 s while shaders compiled | Rome live time on Iris Xe: 2.9–5.1 s → 1.9–2.7 s (baseline 1.5–2.6 s) |
| F3 | Sheets let large chat text show through | `screenshots/sheets-legibility/*.png` on GPU and SwiftShader |
| F4 | Walking crawled at low frame rates (0.76 m in 5 s) | `logs/fps-probe-after.txt`: 19.0 m in 5 s at 6.6 fps |
| F5 | Destinations inside amphitheatre walls; visitor trapped between rings | e2e: "inside a wall: False" |
| F6 | T right after closing a sheet did nothing | e2e "walk: T (right after closing a sheet)" |
| F7 | Movement keys acted while focus was in a sheet | e2e focus-trap check, 30/30 tab stops inside |
| F8 | 15 px "Controls" link on phones | e2e: no target under 24 px |
| F9 | Portal resume button took 31–40 s in dev | 1.2–2.2 s after moving the helper |
| F10 | Wall test passed too early | The test now requires e ≤ 1.12; it passes at 1.094 |
| F11 | Sash fold, slit and flap at the hip; a wavy strap; a corner in front of the belt; a strap end through the belt | `characters/out2/romans-front-back-v7.jpg`, `*-belt-zoom-v7.jpg` |
| F12 | Lucius in modern trousers and trainers | `romans-front-back-v7.jpg` |
| F13 | Rome still and portal arch showed the old Lucius | `screenshots/stills-final/still-ancient-rome.png` |
| F14 | A stale optimised still was served locally | Cleared `web/.next/cache/images`. This only affects local runs; a new deploy builds a fresh cache. |
| F15 | Without graphics acceleration, the portal froze for 13–26 s after a world, while the live Kai's WebGL context was created | Back-to-portal click on software rendering: 18.8 s in the baseline, 3.1 s after (`logs/portal-click-ab.txt`). The portrait is shown instead (`screenshots/software-portrait/portal-sw.png`). |
| F16 | The desktop runtime refused requests from the site's new domain: CORS allowed only `lumen-embodied-ai.vercel.app` | `odyvia.vercel.app` was added to the defaults. The extended test covers the new origin (allowed) and a look-alike (blocked); 179 passed (`logs/backend-pytest-final2.txt`). Not tried from the live site. |

## Open

| # | Issue | Impact | Suggested next step |
|---|---|---|---|
| O1 | Landmark labels show through walls (seen at the museum entrance, `screenshots/labels/museum-entrance.png`) | Cosmetic; a label can point at something out of sight | Raycast from the camera to each landmark every few frames, and fade labels that are blocked |
| O2 | A small notch where Aurelius's sash meets his collar | Visible in the bust portrait | Bring the strap's top end under the collar ring in `build_guide2.py` |
| O3 | Outfit sides were seen only at three-quarter angles | A side fault could exist unseen | Render at ±90° yaw |
| O4 | Software rendering: 4 of 5 worlds go live later than in the baseline (for example Rome 10.6 → 14.7 s; the café is the exception at 16.3 → 14.2 s). The scenes have more geometry and more shader programs. | Slower first view on machines without a GPU. Once live, frames are 2.8–5.9× faster than the baseline. | Defer the crowd and aqueduct until after the first frame on step 3 |
| O5 | Software rendering runs at half resolution (quality step 3), so the scene looks soft and postcards are low resolution | Cosmetic on GPU-less machines | Render the postcard at full resolution off screen |
| O6 | One end-to-end frame (`screenshots/e2e-prod-final3/06-settings.png`) showed a translucent sheet under heavy machine load. It could not be reproduced: steady state was opaque in 0–6 s probes. | Possible brief flash | Recheck on a quiet machine |
| O7 | No voice speed control | Accessibility gap for some listeners | Add a rate setting for Kokoro and the browser's speech |
| O8 | Café figures are crude primitives | Visual quality | Replace with Rocketbox avatars, seated |
| O9 | Renderer detection on Firefox is best effort (`WEBGL_debug_renderer_info` may be hidden) | Software rendering may not be detected on Firefox; the frame-time governor still steps quality down | Test on Firefox |
| O10 | Nothing is deployed. odyvia.vercel.app still serves the old build. | Visitors see the old site | See [09-Deployment-Readiness](09-Deployment-Readiness.md); needs your approval |
| O11 | The 55 C# compiler warnings in the Unity scripts were not reviewed one by one | Low | Review once Unity opens |
| O12 | kokoro-js depends on espeak-ng (GPLv3) through its phonemiser | Licence obligations if the bundle is redistributed | Check before any distribution outside the web app ([08](08-Assets-and-Licences.md)) |

## Not tested

These are untested, not known to be broken.

| Area | Why not |
|---|---|
| Hosted AI answers on Vercel (Gemma 4, gpt-oss) | No deploy in this pass and no OIDC token locally. All tests used a local OpenAI-compatible stub. |
| Microphone input and speech recognition | Headless browser; no microphone |
| Spoken output (Kokoro and the browser's speech) heard by a person | Headless; audio was not listened to |
| The system share sheet (`navigator.share`) on a phone | Headless Edge has no share target. The Download and Copy link fallbacks were tested. |
| Accounts: sign-up, log-in, progress sync | Not changed in this pass and not re-tested |
| Unity: the desktop client at runtime, a fresh Windows build, the acceptance suites, a WebGL build | No Unity licence on this machine (batch exit 198) |
| Real phones and tablets | Only a 390 × 844 viewport in desktop Edge |
| Safari and Firefox | Only Edge (Chromium) |
| Screen readers | Roles, labels and focus order were checked; no screen reader was run |
| The desktop runtime and WebLLM engines | Unchanged in this pass and not re-run |
| A long session (memory over 30+ minutes) | Not run |
| A truly low-powered device | Simulated with software WebGL on this laptop's CPU; no low-end hardware was available |
