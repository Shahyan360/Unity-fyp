# Lumen local delivery review — 19 November 2026

## Outcome and start

The local Windows demonstration passes the delivery checks. The final player build is `c3031ee0815b40c2aeab913ea8cf3e72`. Website publication still requires a Web build and HTTPS browser acceptance; the installed Unity editor has Windows support only.

Double-click `D:/Lumen-Delivery-20261119/Start-Local-Demo.cmd`. The launcher starts the local backend if needed, waits for Piper, requires a genuine Ollama readiness answer, and opens the player. Presentation preferences use `Windows/DemoProfile`, preserving normal visitor preferences.

Choose Destinations or an opening card to enter an environment. Meet your guide enters the courtyard. Chat supports typing; enable the microphone when you want speech input. WASD moves, right-click controls looking, E interacts, and Worlds returns to the courtyard.

## Changes

- Added visible Explore, Destinations, Atlas, How to use and Settings navigation. Cards enter their destinations directly. The guide and courtyard remain part of the introduction.
- Grouped settings into Preferences, Display and Notebook. Shortened large-text labels, retained visible keyboard focus, and excluded hidden in-world controls from opening-page focus.
- Kept browser-oriented navigation without Exit Application or a visit countdown. Desktop resolution controls are excluded from the browser build.
- Restored guide following after leaving the menu, removed picture/microphone overlays there, and fixed closing opening preferences.
- Fixed practice startup with a previously selected person. Conversation, interview and presentation practice now advance through three backend turns and reset correctly.
- Stopped detailed topic questions from replacing the exhibit. Added grounded references and checks for science, Roman life and museum questions. Unsupported model requests explain the available collection.
- Improved social examples to avoid invented names or shared history. Practice requests now explain the actual controls.
- Fixed generation stalls associated with prematurely closed model streams. A bounded worker finishes inference after a client interruption and discards cancelled output. Startup checks actual generation; in-player answer checks fail above eight seconds.
- Restored the installed Piper configuration, allowed one replacement speech request to wait briefly, and warmed local recognition before the first utterance.

Navigation and settings apply [visible-navigation guidance](https://www.nngroup.com/articles/hamburger-menus/) and [progressive disclosure](https://www.nngroup.com/articles/progressive-disclosure/). Readability and keyboard focus draw on [WCAG focus guidance](https://www.w3.org/WAI/WCAG22/Understanding/focus-visible.html) and [target-size guidance](https://www.w3.org/WAI/WCAG22/Understanding/target-size-minimum.html).

## Verified coverage

| Check | Result |
| --- | --- |
| Backend regression suite | 141 passed |
| Final player journey | 340 checks, zero errors, 73 rendered views |
| Functional and layout run | 370 checks, zero errors, zero text overflows, 128 captures |
| Local conversation bank | 48/48 requests and expected routing checks passed |
| Interrupted local replies | 12 cancellations followed by successful genuine Ollama turns |
| Named character speech | Six configured Piper voices, actual playback, jaw motion and cancellation |
| Science exhibits | 28 displays, inspection/rotation/zoom/reset, context and discovery records |
| Environments | Courtyard, Ancient Rome, classroom, museum and café |
| Layout sizes | 1024×768, 1280×720, 1920×1080, 1720×720; standard and largest text |

The broad functional/layout run used build `fb31bdbac7ba48c5938f6329e195137b`. The final build subsequently received a shorter help sentence, removal of invisible controls from focus, and stricter latency checks; the final player journey verifies those changes.

Existing fitted headwear, seated spectators and arena performance, and the clean Earth model were inspected in the rendered review. Actual walking reaches the market and arena terrace. Café preparation, cancellation, restart and collection pass. Gaze-based Earth identification and the clickable overhead Talk control pass through the live local backend.

## Model, response timing and provenance

All conversational testing used `local`, `qwen3.5:2b-q4_K_M`, with cloud answers disabled. Local faster-whisper handles recorded input; Piper handles character output. The final bank recorded **1.66 seconds median** and **2.78 seconds at the 95th percentile** for generated answers. During the final rendered player journey, the Roman, museum and classroom answers took **1.69, 1.87 and 2.21 seconds** respectively. App instructions and navigation were faster authored local responses.

The bank contains 30 Ollama answers, four validated local-reference substitutions and 14 authored local actions/instructions. A `local-reference` result means an unsupported generated claim was replaced before captions or speech; it is not labelled as a generated answer. The 12 real HTTP interruption/recovery cycles also require an Ollama result within eight seconds.

The two recorded microphone fixtures transcribe through the local recognizer. Saved JSON and WAV files retain the exact timings and six voice samples. Increasing recognition CPU threads was less consistent on this machine, so the two-thread setting was retained.

Educational corrections were checked against [NASA's Moon explanation](https://science.nasa.gov/moon/top-moon-questions/), [NIST SI units](https://nvlpubs.nist.gov/nistpubs/SpecialPublications/NIST.SP.330-2019.pdf), [Colosseum source material](https://colosseo.it/sito/wp-content/uploads/2020/07/Carta-della-qualita-dei-servizi-Colosseo.pdf), and [UCL's Antikythera research account](https://www.ucl.ac.uk/news/2021/mar/experts-recreate-mechanical-cosmos-worlds-first-computer).

These are finite delivery checks. Open-ended generated answers can still oversimplify unfamiliar questions. The evidence contains the exact reviewed sample; it does not claim every possible question will receive a perfect answer.

## Reproduce and evidence

Use the configured voice Python environment from the project root:

```powershell
$lumenPython = [Environment]::GetEnvironmentVariable('LUMEN_PYTHON','User')
& $lumenPython -m pytest embodied-ai-backend/tests -q
& $lumenPython Tools/verify_local_delivery.py --output D:/New-Lumen-Evidence
```

The second command checks the local provider, saves all 48 answers, performs 12 interruption/recovery cycles, synthesizes the six catalog voices and transcribes both recorded fixtures. It refuses to overwrite an existing evidence folder.

`D:/Lumen-Delivery-20261119/Evidence` contains Player, Layout, LocalModel, Logs and History. History preserves the earlier layout failures and model-stall investigation; final results are in the first three folders.

Temporary test builds are retained in `Evidence/History/Builds`: automatic approval review rejected their deletion with “blocked by policy,” without a more specific reason. Reversible archiving succeeded. They are outside the source project and final runtime folder.

The Windows build succeeded with zero errors. Three existing Unity warnings concern future mesh-collision baking, a missing RuntimePipelineConfig and a deprecated TMP shader pragma. Details remain with the build.

## Website publication gate

Actual browser playback has not been claimed. Install Unity 6000.6.2f1 Web Build Support, build the Web target, and test the deployed HTTPS origin with the private backend behind `/api/`. Verify microphone permission and denial, browser speech, pointer lock, proxy streaming, loading size and the complete scene journey. See [WebRelease.md](WebRelease.md) and the [MDN secure-context requirement for microphone access](https://developer.mozilla.org/en-US/docs/Web/API/MediaDevices/getUserMedia).
