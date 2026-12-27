# Architecture and feature map

This describes the branch `odyvia-redesign-20261224` as of 2026-12-26. It was branched from `5554b2a`.

Lumen has two clients that share the same worlds and guides:

1. **Website (`web/`).** Next.js 16.5 (App Router, Turbopack), React 19 with the React Compiler, Tailwind 4 and three.js 0.188. It is deployed to Vercel as project `embodied-ai` (root directory `web`) at odyvia.vercel.app.
2. **Unity desktop client (`Assets/`).** Unity 6000.6.2f1, URP. It has its own local-first AI runtime and voices. It is described in `Docs/AI/` and in the handoff folder.

## Web request flow

```
/                      Portal (Kai, four world portals, "Continue in …")
/world/[slug]          WorldExperience  ── LiveWorld ── world-scene (three.js)
                         │                     └─ set-pieces (Rome), guide rigs (avatar-scene)
                         ├─ engine.chat()  ── cloud  → /api/chat → Google Gemini API (Gemma 4, free)
                         │                 ── desktop → local runtime on 127.0.0.1 (opt-in)
                         │                 ── browser → WebLLM in a worker (opt-in, WebGPU)
                         │                 └─ offline → knowledge.json notes (always available)
                         ├─ Speaker → Kokoro voices in a worker (88 MB, auto-load only on fast desktop links)
                         └─ sheets: Journal / Postcard / Quiz / Settings / Help / Answers
/api/chat              streams from gemma-4-26b-a4b-it (GEMINI_API_KEY), retrying while busy; optional
                       OpenAI-compatible hosts after it (LLM_BASE_URL, AI_GATEWAY_API_KEY)
/api/auth/*, /app      optional accounts (Postgres when DATABASE_URL is set)
```

## Modules

The lines column is the approximate size today.

| File | Lines | Role |
|---|---|---|
| `components/world/WorldExperience.tsx` | 893 | World screen: talk/walk modes, conversation panel, keyboard shortcuts, sheets, travel intent, journal capture, insets for the camera. |
| `components/world/world-scene.ts` | 1134 | three.js world. See the next table. |
| `components/world/set-pieces.ts` | 390 | **New.** Procedural Rome: the amphitheatre (40-bay three-storey arcade, corridor wall, inner cavea), a seated crowd with a GPU cheer, an interpretive gladiator bout, and a 21-arch aqueduct. All instanced or merged. |
| `components/world/LiveWorld.tsx` | 113 | React wrapper. Mounts and disposes the scene and passes requests. Under `?qa=1` it exposes `window.__lumenWorld` with `peek`, `release` and `where` for reproducible screenshots and tests. |
| `components/world/Sheet.tsx` | 118 | **New.** Accessible drawer (dialog, focus trap, Esc, focus return), plus the Segmented and Toggle controls. |
| `components/world/ExperienceSheets.tsx` | 116 | **New.** Settings sheet (text size, motion, contrast, voice, studio voices) and the Help sheet (controls). |
| `components/world/JournalSheet.tsx` | 312 | **New.** Journal (discoveries and takeaways), postcard maker with share, download and copy fallbacks, quiz, and hub destination cards. |
| `components/guide/avatar-scene.ts` | 429 | Rigged guide avatars: idle, gaze, blink, lip-sync from the voice level. Includes the hair-card material fix, `shareSkeletons` (one skeleton per guide instead of one per garment primitive) and a non-blocking shader compile before the portal's first frame. On software WebGL the close-up draws nothing and the portrait stays. |
| `components/guide/GuideAvatar.tsx` | 87 | Studio portrait first, then the live close-up. When this browser is known to render in software, no WebGL context is created. In half-body stages the portrait fades out at the chest. |
| `lib/gpu.ts` | 34 | **New.** Detects software WebGL from a context's renderer string and remembers the answer per browser (`lumen.softwareGL`). |
| `lib/worlds3d.ts` | 159 | Per-world 3D config: sky, sun, camera shots, spawn, guide positions, hotspots, walls (`rings`), raised floors, fixed `views` (with an optional `walk` position), parts to hide, set pieces. |
| `lib/prefs.ts` | 73 | **New.** Visitor preferences in localStorage, mirrored onto `<html data-text, data-motion, data-contrast>`. |
| `lib/journal.ts` | 58 | **New.** Discoveries, takeaways and last visit, kept per browser. |
| `lib/quiz.ts` | 130 | **New.** Three questions per world, with best score. |
| `lib/postcard.ts` | 162 | **New.** Draws the 1080 × 1350 PNG postcard on a canvas, on the device. |
| `lib/intent.ts` | 22 | **New.** Recognises "take me to the museum"-style travel requests, so questions *about* a place still go to the guide. |
| `lib/guide-assets.ts` | 3 | **New.** Versioned guide model URLs (`?v=20261224`), because `/guides/*` is cached for 7 days. |
| `lib/engine/*` | — | Engines (cloud, desktop, browser, offline), voice (Kokoro, desktop voice, browser speech) and the knowledge notes. `sentences()` now lives in `voice.ts`. |
| `app/api/chat/route.ts` | 300 | Hosted model proxy. Gemma 4 through the Gemini API's native streaming, with "minimal" thinking and thought parts dropped. Busy (503) answers are retried every 0.6 s for up to 10 s. Optional OpenAI-compatible hosts follow. Also: refusals remembered per provider for 5 minutes, a status check that uses no generation quota, a best-effort burst limit, and a 30 s maximum duration. |

## What `world-scene.ts` does

- **Loading.** Converted Unity primitive scenes (`public/worlds/*.json`), drawn as one InstancedMesh per primitive and material. Optional GLB props. Guide rigs. Set pieces. Once lights and set pieces are in place, `renderer.compileAsync` builds every shader before the first frame, so the page is not blocked while about 30 programs compile; guides that arrive later are compiled the same way before they are added. On the Iris Xe laptop this took Rome from 2.9–5.1 s to 1.9–2.7 s to become live (07-Performance).
- **Quality (new this pass).** Software WebGL is detected through `WEBGL_debug_renderer_info` (SwiftShader, llvmpipe, Basic Render). The answer is remembered per browser (`lib/gpu.ts`), so only the first visit creates a throwaway context; every world also checks its own renderer and corrects the memory. Phones, CPUs with four or fewer threads, and software renderers start lighter. A governor drops one step whenever frames stay under about 18 fps for 2.5 s. The steps are:
  1. Full quality.
  2. No shadows, at most 1×.
  3. 0.75× resolution.
  4. 0.5× resolution.

  The governor never steps back up. `?quality=0..3` pins a step for reproducible stills.
- **Cameras.**
  - The talk mode "guide shot" is a medium shot fitted to the screen area the panels leave free, using top, right and bottom insets.
  - The exhibit shots fly to an exhibit or use its fixed view.
  - Explore mode handles drag-to-look, W/A/S/D and arrows, tap-to-walk, gaze detection and E to ask.
  - The pinned QA camera is only used under `?qa=1`.
- **Movement (changed this pass).** Walking runs in 50 ms sub-steps with a 0.25 s frame cap, so speed and walls hold at any frame rate. It collides with the elliptical `rings`, choosing one push direction until the visitor is clear, and with round blockers and guides. The eye height follows `floors`. Exhibit destinations are pushed out of walls before the flight starts.
- **Keyboard.** Movement keys are ignored while a text field or an open sheet has focus.

## Feature map

| Feature | Where | Status |
|---|---|---|
| Portal with resume | `Portal.tsx`, `journal.ts` | E2E-tested (dev and production) |
| Talk with guide (typed) | `WorldExperience.ask`, `engine.chat` | E2E-tested with a stub model. Real models not scored. |
| Two guides in Rome (Aurelius, Lucius) | `content.ts`, `worlds3d.guides` | Screenshot-verified |
| Knowledge mode fallback | `engine.offlineChat` | E2E-tested (Live AI forced down) |
| Guided discovery (exhibit chips, journal list, gaze + E) | `JournalSheet`, `world-scene.updateMarkers` | E2E-tested |
| Landmark labels never overlap each other or the header | `world-scene.updateMarkers` | Measured: 0 overlapping pairs in 10 viewpoints across 4 worlds (`web-e2e/label_overlap.py`). Labels are not hidden by walls (open issue O1). |
| Journal with takeaways | `journal.ts`, `JournalSheet` | E2E-tested |
| Postcard (on device) with share, download and copy fallbacks | `postcard.ts`, `JournalSheet.PostcardView` | Image generation E2E-tested. OS share sheets not tested. |
| Quiz with feedback and best score | `quiz.ts`, `JournalSheet.QuizView` | E2E-tested |
| Travel by request ("take me to …") | `intent.ts` | E2E-tested |
| Accessibility settings (text size, motion, contrast, voice, studio voices) | `prefs.ts`, `ExperienceSheets` | E2E-tested (attributes and persistence) |
| Keyboard shortcuts (T, /, M, J, ?, Esc, E) | `WorldExperience`, `world-scene` | T, J, ?, Esc and E tested. M (microphone) not tested: no microphone in headless. |
| Walking, walls, raised floor | `world-scene` | Tested: positions measured, and the wall holds at e = 1.094 |
| Adaptive quality on slow and software rendering | `world-scene` | Measured (see 07-Performance) |
| Portrait instead of live guide on software rendering | `gpu.ts`, `GuideAvatar`, `avatar-scene.mountAvatar` | Measured: back-to-portal click 18.8 s → 3.1 s on software, 3.4 s → 2.8 s on GPU. Screenshot-verified on both renderers (`screenshots/software-portrait`). |
| One skeleton per guide; shaders compiled before the first frame | `avatar-scene.shareSkeletons`, `world-scene`, `avatar-scene.mountAvatar` | Measured: texture uploads after load back to the baseline rate (480 → 512 in 4 s, against 3,756 before the fix). Skinning checked in screenshots (`screenshots/skeleton-share`). |
| Voice output (Kokoro) | `kokoro.ts`, `voice.ts` | Not re-tested this pass. Voices are off in tests to avoid the 88 MB download. |
| Voice input | `voice.ts` | Not tested (no microphone) |
| Accounts and progress | `/api/auth`, `/app` | Not re-tested this pass (no database configured locally) |

## Unity client (changed files only)

- `Assets/Scripts/Agent/Conversation/GuideExhibitCatalog.cs`. The "Nature" preview Earth no longer has a floating green "Continent" sphere. Three flattened land patches now sit on the globe's surface, through the new `MakeLand` helper.
- `Assets/Scripts/Worlds/Classroom/LumenClassroomFinishing.cs`. The CuteMagic board (`Board_2c`) gets its own tinted copy of the shared palette material, so its chroma-key green face becomes a grey-green slate (0.42, 0.46, 0.43) and other props keep their colours.

Both files compile against Unity's reference assemblies (0 errors; `unity/roslyn-compile-final.txt` in the evidence folder). They were **not** run in Unity, because the editor's licence is unavailable (exit 198).
