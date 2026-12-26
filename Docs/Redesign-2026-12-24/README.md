# Lumen redesign, 24–26 December 2026

This folder records the redesign and completion pass on Lumen (FYP-F25-35):

- what changed;
- how it was tested and measured;
- what is still open.

It is written for the project owner and for anyone reviewing the work.

## Where everything is

| What | Location |
|---|---|
| Source changes | Repository `D:\Lumen-Unity-Project`, branch **`odyvia-redesign-20261224`** (from `5554b2a`), committed in six groups and pushed. `main` points to the same commit, `1902fdf`, which is live on odyvia.vercel.app ([09](09-Deployment-Readiness.md)). |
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
| 09 | [Deployment](09-Deployment-Readiness.md) | What was released, the live site's state, how to turn Live AI on, environment, rollback, risks |

## Summary

### Done and verified

- **Live on odyvia.vercel.app** (commit `1902fdf`, 2026-12-26). On the live site, the pages, the five worlds in a browser and the accounts API were checked ([06](06-Test-Plan-and-Results.md#live-site-after-deployment-odyviavercelapp-2026-12-26)).
- **No long download before use.** World pages now fetch 1.25–2.35 MB instead of 93–95 MB, because the 88 MB studio voices load only on request or on fast desktop links.
- **Answers for every visitor.** Live AI is the first choice. When it is unavailable, the guides answer from verified notes (Knowledge mode) and say so. On the live site Live AI is currently refused (see below), so every world starts in Knowledge mode. All 20 suggestion chips get a note in Knowledge mode.
- **World screen redesigned:**
  - Talk and Walk modes, with the guide framed beside a solid conversation panel.
  - Accessible sheets: focus trap, Esc, focus return.
  - Settings for text size, reduced motion, high contrast and voice, remembered per browser.
  - Keyboard shortcuts.
  - Travel by request.
  - All covered by 22 automated checks on a production server, which **all pass** on the deployed build (`logs/e2e-local-final6.txt`).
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
- **Live AI is refused on the live site.** Vercel AI Gateway answers `customer_verification_required`: the Vercel team needs a payment method, and these models may need purchased credits. That is your decision; the steps are in [09](09-Deployment-Readiness.md#to-turn-live-ai-on). Until then visitors get Knowledge mode.
- **Not tested:**
  - An answer from the hosted models, because they refuse.
  - Microphone and spoken output.
  - Phone share sheets.
  - The account forms in a browser. The accounts API passed on the live site.
  - Real phones, Safari and Firefox.
  - Screen readers.

  The full list is in [05](05-Issues.md#not-tested).

### Known open issues

Fourteen are listed in [05](05-Issues.md#open); one more (O10, deployment) is closed. The most visible:

- Live AI refused on the live site (O13); Knowledge mode can only return stored notes (O14).
- Labels show through walls.
- A small collar notch on Aurelius.
- Slower world start-up than the baseline on software rendering.
- No voice speed control.
- Crude café figures.

This pass does not claim the product is free of bugs.
