# Implementation log

- **Branch:** `odyvia-redesign-20261224`, created from `5554b2a` on 2026-12-24.
- **State:** nothing is committed or pushed; every change is in the working tree.
- **Size:** `git diff --stat` reports 25 tracked files changed (+1,789 / −662 lines), including both READMEs and the backend origin change. On top of that come three staged portrait renames and the new files listed below.
- **Evidence:** paths are relative to `D:\Lumen-Redesign-20261224\`.

## 1. Baseline audit

- Recorded the starting state in `baseline/STATE.txt`:
  - Branch and commit.
  - Unity batch licence probe: exit 198.
  - Backend pytest: 179 passed.
  - The deployed site serves an old build: `/world/*` and `/api/chat` return 404.
  - Machine details.
- Took screenshots of the deployed site (`baseline/deployed/`) and of the Unity issues the brief names:
  - The Earth preview (`baseline/earth-*.png`).
  - The chroma-green classroom board (`baseline/green-board-crop.png`).
- Exported the baseline web app (`git archive 5554b2a web`) to `baseline-src/web` for like-for-like measurements.

## 2. Interface and journey

| Change | Files |
|---|---|
| World screen rebuilt around two surfaces (HUD and panel): a Talk/Walk switch, a conversation panel that collapses while walking, and camera insets so the guide is framed beside the panel | `components/world/WorldExperience.tsx`, `LiveWorld.tsx`, `world-scene.ts` |
| Accessible sheet component: dialog role, focus trap, Esc, focus return, spring motion, opaque surface | `components/world/Sheet.tsx` (new), `app/globals.css` |
| Settings (text size, motion, contrast, voice, studio voices) and Help (controls) | `components/world/ExperienceSheets.tsx` (new), `lib/prefs.ts` (new) |
| Journal with discoveries and the guide's takeaways, a postcard maker, and a quiz | `components/world/JournalSheet.tsx`, `lib/journal.ts`, `lib/postcard.ts`, `lib/quiz.ts` (all new) |
| Travel by request ("take me to the museum"); questions *about* a place still go to the guide | `lib/intent.ts` (new) |
| Keyboard shortcuts: T, /, M, J, ?, Esc, E | `WorldExperience.tsx`, `world-scene.ts` |
| Portal: "Continue in …" resumes the last world | `components/portal/Portal.tsx`, `lib/journal.ts` |
| Tokens, surfaces, high-contrast and reduced-motion modes | `app/globals.css` |
| Site metadata points at odyvia.vercel.app; the description no longer promises on-device AI | `app/layout.tsx` |

## 3. Worlds

| Change | Files |
|---|---|
| Procedural Rome set pieces: a 40-bay three-storey amphitheatre, inner cavea, a seated crowd with a cheer, an interpretive gladiator bout, a 21-arch aqueduct. Instanced and merged geometry; no external meshes. | `components/world/set-pieces.ts` (new) |
| Per-world camera shots, spawn points, guide positions, elliptical walls (`rings`), raised floors, fixed exhibit views with an optional `walk` landing spot | `lib/worlds3d.ts` |
| Adaptive quality: software-renderer detection, four quality steps, a frame-time governor, and `?quality=` pinning | `world-scene.ts` |
| Walking in 50 ms sub-steps with a 0.25 s frame cap; ring collision that pushes one way until clear; exhibit destinations pushed out of walls | `world-scene.ts` |
| Real world stills for the portal and loading screens, captured from the renderer | `web/public/media/still-*.webp` (new) |
| Landmark labels never overlap each other or the header | `world-scene.ts` (`updateMarkers`) |

## 4. Guides

| Change | Files |
|---|---|
| Blender build script for guides: Rocketbox FBX to web GLB with a period outfit and studio portraits | `characters/build_guide2.py` (evidence folder; not in the repo) |
| Aurelius rebuilt in a linen tunic, skirt, belt and sash. Lucius rebuilt in a red tunic, baldric, leg wraps and boots. | `web/public/guides/aurelius.glb`, `lucius.glb` |
| Maya rebuilt from a new Rocketbox source (`Female_Adult_03`) in casual clothes | `web/public/guides/maya.glb` |
| Portraits re-rendered under new names, because `/media/*` is cached as immutable | `web/public/media/portrait-*-roman.webp`, `portrait-maya-casual.webp` |
| Hair-card material fix (cut-out instead of sorted transparency; matte) | `components/guide/avatar-scene.ts` |
| Versioned guide URLs (`?v=20261224`), because `/guides/*` is cached for 7 days | `lib/guide-assets.ts` (new), `lib/content.ts` |

## 5. AI and audio

| Change | Files |
|---|---|
| Default hosted model list is now `google/gemma-4-31b-it`, then `openai/gpt-oss-120b`. `meta/llama-3.3-70b` was removed from the default list. | `app/api/chat/route.ts` |
| Studio voices (88 MB) load only when the visitor opts in, or 1.5 s after the world is live on a fast desktop connection. They are skipped on phones, on data saver, on non-4G or slow links, and below 4 GB of device memory. | `lib/engine/kokoro.ts`, `WorldExperience.tsx`, `Portal.tsx` |
| The text sentence splitter moved to `voice.ts`, so the portal no longer loads the whole world bundle | `lib/engine/voice.ts`, `Portal.tsx`, `WorldExperience.tsx` |
| The desktop runtime now also accepts the site's new domain, `https://odyvia.vercel.app`, by default. Before, only the old `lumen-embodied-ai.vercel.app` was allowed, so "Desktop runtime" would have been refused from the live site. | `embodied-ai-backend/app.py`, test in `embodied-ai-backend/tests/test_accounts.py` |
| **After release (2026-12-26):** Vercel AI Gateway refused every request (`customer_verification_required`). The status check now detects refusals, so worlds start in Knowledge mode. Knowledge mode now answers all 20 suggestion chips and simple follow-ups. | `app/api/chat/route.ts`, `lib/engine/engine.ts`, `lib/engine/knowledge.ts`, `WorldExperience.tsx` |
| **2026-12-27, free Live AI:** `/api/chat` streams Gemma 4 (`gemma-4-26b-a4b-it`) from Google's Gemini API using the `GEMINI_API_KEY` secret. Gemma has no paid tier there. Thinking is "minimal" and thought parts are dropped. Busy (503) answers are retried every 0.6 s for up to 10 s, with a 5 s wait per try. The status check reads the model's description, which uses no quota. OpenAI-compatible hosts are tried after Gemma only if configured. | `app/api/chat/route.ts` |
| Follow-up questions ("Who found it?") now carry the notes found with the previous question, and single-subject questions get the best notes scoring 1 when none scores 2. This applies to Live AI and on-device AI; Knowledge mode is unchanged. | `lib/engine/knowledge.ts`, `app/api/chat/route.ts`, `lib/engine/engine.ts` |
| The privacy page says questions go to Google's Gemini API on its free tier, where Google may use them; the engine panel names Gemma 4 · 26B. Copy promising answers "in about a second" now says "within a few seconds". | `app/privacy/page.tsx`, `components/world/EnginePanel.tsx`, `components/landing/Sections.tsx` |

The local-first behaviour is unchanged:

- The desktop runtime and in-browser WebLLM remain opt-in.
- Offline knowledge is still the last fallback.

## 6. Unity

| Change | File | Verified how |
|---|---|---|
| The Earth preview's floating green "Continent" sphere is replaced by three flattened land patches on the globe (`MakeLand`) | `Assets/Scripts/Agent/Conversation/GuideExhibitCatalog.cs` | Compiled with Roslyn against Unity's reference assemblies (0 errors). Not run: no Unity licence. |
| The classroom board `Board_2c` gets its own slate-tinted copy of the shared CuteMagic material | `Assets/Scripts/Worlds/Classroom/LumenClassroomFinishing.cs` | Same as above |

## 7. Bugs found by testing and fixed

| Symptom | Cause | Fix | Evidence |
|---|---|---|---|
| T right after closing a sheet did nothing | The shortcut handler looked for a dialog in the DOM, and the dialog was still there during its exit animation | Shortcuts check a `sheetOpen` state instead | e2e "walk: T (right after closing a sheet)" |
| Movement keys moved the visitor while focus was in a sheet | `typing()` ignored dialogs | Keys are ignored inside `[role=dialog]` | e2e focus-trap and walk checks |
| The mobile "Controls" link was a 15 px target | Inline text link | 24 px minimum target | e2e "mobile: tap targets at least 24 px" |
| At low frame rates, walking crawled (0.76 m in 5 s) | Frames clamped at 0.06 s | Sub-stepped walking, frame cap of 0.25 s, adaptive quality | `logs/fps-probe-before.txt` and `fps-probe-after.txt` |
| Walking to "Arena performance" landed inside the seating; touching rings could trap the visitor | The destination was not collision-checked; the push alternated between rings | One push direction per resolve; a `walk` landing spot; destinations collided | e2e gaze check: "landed at (0.0, 1.6, 3.4), inside a wall: False" |
| The portal's resume button took 31–40 s to appear in dev | The portal imported a helper from the world screen, pulling in the whole world bundle | Helper moved to `voice.ts`; now 1.2–2.2 s | `logs/e2e-dev.txt`, `scratchpad portal_probe` |
| The wall test passed when it should not have (stopped at e = 1.247) | The test stopped too early | The test now walks until still and needs e ≤ 1.12. It passes at e = 1.094. | `logs/e2e-prod-final*.txt` |
| Aurelius's belt had a ragged lower edge | Open gap under the belt band | The belt is closed to the body at its top and bottom | `characters/out2/romans-full-v2.jpg` |
| Lucius wore modern trousers and trainers | Base avatar's clothes below the tunic | Recoloured as wool leg wraps and leather boots | `romans-front-back-v7.jpg`, `stills-final/still-ancient-rome.png` |
| Strap and sash: a wavy strap, and a sash folding over itself at the hip with a slit and a loose flap | Nearest-point projection on a coarse mesh; a turn of the band above the belt; the tunic shell ends at the belt | Ray-cast projection; the turn carried below the belt along the same diagonal; strands cut where they enter the belt; the body treated as extruded below the shell | `characters/out2/romans-full-v3.jpg` … `romans-front-back-v7.jpg` |
| A sash corner showed in front of the belt; a strap end poked through the belt | A flat band on a curved side stands off the body; a long end slide | Points at belt height kept inside the belt ring; the slide capped at 4 cm | `aurelius-belt-zoom-v7.jpg`, `lucius-belt-zoom-v7.jpg` |
| Bone textures re-uploaded about 15 times a frame in Rome | GLTFLoader gives every skinned primitive its own skeleton (6 for Aurelius, 9 for Lucius) | `shareSkeletons` binds a guide's parts to one skeleton | Texture uploads in 4 s: 3,756 before the fix, 512 after; baseline 480 |
| Rome's first frame blocked the main thread for about 2.2 s | 31–35 shader programs compiled one at a time on first use (D3D11) | `renderer.compileAsync` before the first frame; later guides compiled before they are added | Rome live in 2.9–5.1 s before, 1.9–2.7 s after (Iris Xe) |
| Sheets let large chat text read through | The dim layer's `backdrop-filter` is a backdrop root, so the sheet's own blur never reached the page | Sheets are opaque | `screenshots/e2e-prod-final2/06-settings.png` (before) and `screenshots/sheets-legibility/*.png` (after) |
| The Rome still and portal arch showed Lucius in his old trousers | The still was captured before the rebuild | Recaptured | `screenshots/stills-final/still-ancient-rome.png` |
| Landmark labels could overlap | No layout pass for labels | Declutter in `updateMarkers` | `screenshots/labels/label-overlap.json`: 0 overlapping pairs in 10 views |
| Without graphics acceleration, the portal froze for 13–26 s after a world (e2e "portal: offers to continue" timed out in `logs/e2e-prod-final4.txt`) | Creating the decorative live Kai's WebGL context took 5.7–26 s on software rendering. World loads also created a throwaway context just to detect the renderer. | `lib/gpu.ts` remembers whether this browser renders in software. The portal and world stand-in keep the studio portrait there, faded at the chest. Worlds reuse the remembered answer and check their own context. | Back-to-portal click on software: 18.8 s in the baseline, 3.1 s after (GPU: 3.4 s, 2.8 s), `logs/portal-click-ab.txt`. Portrait on software, live Kai on GPU: `screenshots/software-portrait/portal-sw.png`, `portal-gpu.png` |

## 8. Files added

- `web/src/components/world/ExperienceSheets.tsx`, `JournalSheet.tsx`, `Sheet.tsx`, `set-pieces.ts`.
- `web/src/lib/gpu.ts`, `guide-assets.ts`, `intent.ts`, `journal.ts`, `postcard.ts`, `prefs.ts`, `quiz.ts`.
- `web/public/media/still-ancient-rome.webp`, `still-cafe.webp`, `still-classroom.webp`, `still-hub.webp`, `still-museum.webp`.
- Renamed (staged): `portrait-aurelius.webp` → `portrait-aurelius-roman.webp`; `portrait-lucius.webp` → `portrait-lucius-roman.webp`; `portrait-maya.webp` → `portrait-maya-casual.webp`.
- `Docs/Redesign-2026-12-24/` (this folder).
