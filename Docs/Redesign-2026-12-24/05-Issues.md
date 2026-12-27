# Issues and resolution report

- **Status:** as of 2026-12-27 on branch `odyvia-redesign-20261224`, deployed to production (`odyvia.vercel.app`) at commit `2b986a2`.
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
| B9 | Answers must work for any visitor | **Done, at no cost.** Live AI is Gemma 4 (26B) through Google's free Gemini API, with quick retries while it is busy. Questions that still fail are answered from verified notes (Knowledge mode), with a notice. | Production: 10 of 10 questions answered by Gemma, first words in 1.1–4.4 s (`logs/prod-gemini-batch1.txt`); 5 of 5 worlds in a browser, 10 of 10 answers by Live AI (`logs/prod-live.txt`). Stub: e2e 22/22, including the fallback check. |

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
| F17 | On the live site every question went to the refusing hosted models first and then fell back, because the status check reported Live AI as available | The status check now makes a one-token request at most every 5 minutes per server instance, and a POST refused by every model returns 503. The world screen treats 503 as lasting for the visit. Production: `GET /api/chat` → `ok: false`, `reason: customer_verification_required`; worlds start in Knowledge mode with 0 Live AI requests (`logs/prod-knowledge.txt`). Local rehearsal against a refusing stub: `logs/refusal-flow-local3.txt`. |
| F18 | Knowledge mode gave its canned "I can't generate a new answer" reply to 8 of the 20 suggestion chips, and to follow-ups such as "How many people could it hold?" | Added: follow-ups use the previous question; café prices; Courtyard questions (where to start, who Kai is); a looser one-word match inside a world that also searches the world facts; definitions win ties; a random note for "something interesting". Audit of all 20 chips with the real function: 0 canned replies. Production: 10 of 10 chip and typed questions answered from notes (`logs/prod-knowledge.txt`). |
| F19 | Live AI needed a paid Vercel setup (O13) | Switched to Gemma 4 on Google's Gemini API, which has no paid tier for Gemma. The key is a Vercel Secret. Gemma's thinking is set to "minimal" and its thought parts are dropped. Busy (503) answers are retried every 0.6 s for up to 10 s. The slow 31B model is out of the default list. | Local route with the real key: 5 of 10 before the retry change, 8 of 10 after (`logs/route-gemini-batch1.txt`, `batch2.txt`). Production: 10 of 10, and 5 of 5 worlds in a browser. |
| F20 | Live AI answered "Who found it?" (after a Rosetta Stone question) with "I am not certain", although a note says French soldiers found it in 1799. The chip "Who paid for the Colosseum?" carried no verified notes at all. | The model's instructions now carry notes found with the previous question for follow-ups ("it", "they", "that" …). When nothing scores 2, the two best notes scoring 1 are used. Knowledge mode is unchanged. | Prompt check with the real function: the Rosetta, Colosseum and photosynthesis follow-ups each carry the right note. Production re-check: `logs/prod-live2.txt` |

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
| O10 | **Closed 2026-12-26.** The redesign is deployed to odyvia.vercel.app. | — | See [09-Deployment-Readiness](09-Deployment-Readiness.md) |
| O11 | The 55 C# compiler warnings in the Unity scripts were not reviewed one by one | Low | Review once Unity opens |
| O12 | kokoro-js depends on espeak-ng (GPLv3) through its phonemiser | Licence obligations if the bundle is redistributed | Check before any distribution outside the web app ([08](08-Assets-and-Licences.md)) |
| O13 | **Closed 2026-12-27.** Vercel AI Gateway refused every request (`403 customer_verification_required`) because the team has no payment method. Live AI now uses Google's free Gemini API instead (F19), and the Gateway is no longer called. | — | — |
| O16 | Google's free Gemma capacity is often busy. On 2026-12-27, single calls got through 6 of 18 times, and the local route answered 8 of 10 questions even with retries. The free quota is per Google project and its exact limits are shown only in AI Studio. | Some questions wait up to 10 s, then get verified notes instead of a live answer | Optional, and free: add a second free provider as `LLM_BASE_URL` / `LLM_API_KEY` (for example a Groq account, which needs only a sign-up), tried after Gemma |
| O17 | Free-tier data use: Google may use what visitors send to improve its products, and people may review it | Privacy | The privacy page says so and asks visitors not to type personal information. Only a paid Google tier avoids this, and that costs money. |
| O14 | Knowledge mode can only return a stored note. "Which object is the oldest?" gets the note on dating methods. A question no note covers, such as "Where is the Mona Lisa?", gets the canned reply with two suggestions. Follow-ups are understood only for a landmark the previous question named. | Some questions get a related note rather than an answer | Live AI (O13) answers these. More notes can be added in `embodied-ai-backend/data/knowledge/` and synced with `npm run sync-knowledge`. |
| O15 | The site sends no Content-Security-Policy header. It does send HSTS, `nosniff`, a referrer policy, `X-Frame-Options` and a permissions policy. CSP was never configured, so this is not a regression. | Hardening gap: less protection if a script injection were ever found | Add a CSP in `web/next.config.ts` that allows the Hugging Face voice CDN and WebAssembly, then re-run the e2e checks |

## Not tested

These are untested, not known to be broken.

| Area | Why not |
|---|---|
| Live AI under many visitors at once | Production was tested with one visitor at a time (20 questions). How the free quota behaves under load was not tested. |
| Microphone input and speech recognition | Headless browser; no microphone |
| Spoken output (Kokoro and the browser's speech) heard by a person | Headless; audio was not listened to |
| The system share sheet (`navigator.share`) on a phone | Headless Edge has no share target. The Download and Copy link fallbacks were tested. |
| Accounts in the browser (sign-up form, Settings) | The API passed a round trip on production: sign-up, session, saving a discovery, sign-out, a wrong password refused, sign-in, the discovery kept, deletion, and sign-in refused after deletion. 10/10 passed, with a throwaway `example.com` account that was then deleted (`logs/prod-accounts-roundtrip.txt`). The forms themselves were not driven in a browser. |
| Unity: the desktop client at runtime, a fresh Windows build, the acceptance suites, a WebGL build | No Unity licence on this machine (batch exit 198) |
| Real phones and tablets | Only a 390 × 844 viewport in desktop Edge |
| Safari and Firefox | Only Edge (Chromium) |
| Screen readers | Roles, labels and focus order were checked; no screen reader was run |
| The desktop runtime and WebLLM engines | Unchanged in this pass and not re-run |
| A long session (memory over 30+ minutes) | Not run |
| A truly low-powered device | Simulated with software WebGL on this laptop's CPU; no low-end hardware was available |
