# Lumen redesign, 24–26 December 2026

This folder records the redesign and completion pass on Lumen (FYP-F25-35):

- what changed;
- how it was tested and measured;
- what is still open.

It is written for the project owner and for anyone reviewing the work.

## Where everything is

| What | Location |
|---|---|
| Source changes | Repository `D:\Lumen-Unity-Project`, branch **`odyvia-redesign-20261224`** (from `5554b2a`). **Uncommitted**: 25 tracked files changed, 3 portraits renamed, and 16 new source and media files, plus this folder. |
| These documents | `D:\Lumen-Unity-Project\Docs\Redesign-2026-12-24\` |
| Evidence: logs, screenshots, renders, measurements, test scripts | `D:\Lumen-Redesign-20261224\` (outside the repository) |
| Guide build script (Blender) | `D:\Lumen-Redesign-20261224\characters\build_guide2.py` |
| Test scripts | `D:\Lumen-Redesign-20261224\web-e2e\`: `e2e_flow.py`, `label_overlap.py`, `perf_worlds.py`, `fps_probe.py`, `portal_*.py`, and the stub `llm-stub.mjs` |
| Baseline copy used for before/after | `D:\Lumen-Redesign-20261224\baseline-src\web` (commit `5554b2a`, built for production) |

## Documents

| # | Document | Contents |
|---|---|---|
| 01 | [Research](01-Research.md) | WCAG 2.2 and motion, XR accessibility, system status, Web Share, browser speech recognition, Core Web Vitals, three.js instancing, model and voice licences, AI Gateway cost, character assets. Sources have links and the date checked. |
| 02 | [Art and interface direction](02-Art-and-Interface-Direction.md) | Principles, colour tokens with measured contrast, type, surfaces, motion, screens, guides, before and after |
| 03 | [Architecture and features](03-Architecture-and-Features.md) | How the web app is built; the feature map with test status |
| 04 | [Implementation log](04-Implementation-Log.md) | Every change by area, and the bugs testing found |
| 05 | [Issues](05-Issues.md) | The brief's issues; fixed, open and **untested** lists |
| 06 | [Test plan and results](06-Test-Plan-and-Results.md) | End-to-end checks (22/22 on the final build), labels, unit tests, Unity, visual checks |
| 07 | [Performance](07-Performance.md) | Hardware, method and back-to-back measurements on GPU and software rendering |
| 08 | [Assets and licences](08-Assets-and-Licences.md) | Provenance, hashes and licences of every changed asset and dependency |
| 09 | [Deployment readiness](09-Deployment-Readiness.md) | State of the live site, environment, release steps, rollback, risks |

## Summary

### Done and verified

- **No long download before use.** World pages now fetch 1.25–2.35 MB instead of 93–95 MB, because the 88 MB studio voices load only on request or on fast desktop links. Live AI answers immediately, with offline notes as the tested fallback.
- **World screen redesigned:**
  - Talk and Walk modes, with the guide framed beside a solid conversation panel.
  - Accessible sheets: focus trap, Esc, focus return.
  - Settings for text size, reduced motion, high contrast and voice, remembered per browser.
  - Keyboard shortcuts.
  - Travel by request.
  - All covered by 22 automated checks on a production server, which **all pass** (`logs/e2e-prod-final5.txt`).
- **New learning features:**
  - Guided discovery: the exhibit chips and the gaze chip with E to ask.
  - A journal with the guide's takeaways.
  - A postcard made on the device, with Share, Download and Copy-link fallbacks.
  - A three-question quiz.
  - Resume from the portal.
- **Rome rebuilt:**
  - A 40-bay amphitheatre with a seated, cheering crowd.
  - An interpretive gladiator bout.
  - An aqueduct.
  - Two Roman guides rebuilt in period dress: no modern trousers, and no ill-fitting hats.
  - Maya re-dressed as a café companion.
  - All checked in renders and live screenshots.
- **Walking.** Holds full speed at low frame rates, and walls hold. Landmark labels never overlap: 0 overlapping pairs in 10 views.
- **Performance fixes found by testing:**
  - One skeleton per guide: 7× fewer texture uploads.
  - Shaders compiled before the first frame: Rome is live in 1.9–2.7 s on the Iris Xe, against 2.9–5.1 s before the fix.
  - Opaque sheets.
  - On machines without graphics acceleration, the portal keeps Kai's portrait: back to the portal in 3.1 s instead of 18.8 s.
- **The desktop runtime accepts the new domain** `odyvia.vercel.app`. All 179 backend tests pass.

### Done but not verified on screen

- **Unity code changes:**
  - The Earth preview's green geometry is replaced by land patches.
  - The chroma-green classroom board becomes slate.
  - Both compile with 0 errors. They could not be run: the Unity editor's licence is unavailable on this machine (exit 198).
- **Unity glyphs:** all four non-atlas characters exist in the fallback font. This was a static check only.

### Not done, and why

- **No fresh Windows build, no Unity acceptance suites, no WebGL build.** All three need the Unity licence: sign in to Unity Hub on this machine to unblock them.
- **Not deployed.** odyvia.vercel.app still serves the old build. Pushing and deploying need your approval ([09](09-Deployment-Readiness.md)).
- **Not tested:**
  - Hosted models on the real Gateway.
  - Microphone and spoken output.
  - Phone share sheets.
  - Accounts.
  - Real phones, Safari and Firefox.
  - Screen readers.

  The full list is in [05](05-Issues.md#not-tested).

### Known open issues

Twelve are listed in [05](05-Issues.md#open). The most visible:

- Labels show through walls.
- A small collar notch on Aurelius.
- Slower world start-up than the baseline on software rendering.
- No voice speed control.
- Crude café figures.

This pass does not claim the product is free of bugs.
