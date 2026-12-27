# Unity finalization — 27 December 2026

Branch `unity-finalization-20261227`, started from `16eaae1` on `main`. Nothing was pushed or deployed, and no live service was changed.

The project is still the FYP Phase 1 design: a Unity 6 (6000.6.2f1, URP) Windows client and a local Python Flask backend. Answers come from a local model through Ollama (`lumen-qwen3.5-2b-text`, a Qwen 3.5 2B build). Voices are local: Kokoro-82M first, then Piper, then the Windows voice. Cloud answers stay switched off. The Gemini Live socket is never opened in local mode, and Gemini TTS remains an option only.

Final build: `D:\Lumen-Unity-Final-20261227\Builds\Round10\Lumen.exe` (build GUID `55b28c73406346189aaea5f80b0fe590`). Test evidence (screenshots, journey and functional JSON, logs) is in `D:\Lumen-Unity-Final-20261227\runs\`.

Test machine: Intel Core i7-1185G7, 15.7 GB RAM, NVIDIA T500 (4 GB) plus Intel Iris Xe. Memory and CPU were often near their limits during testing, so timings vary from run to run.

## What changed

### Characters, names and movement
- The detailed costumes are back on all guides (`CharacterWardrobe`, `TailoredCharacterWardrobe`).
- Roman guards (Lucius, Cassius) have a bronze helmet with a front-to-back red crest and a scabbarded sword at the right hip (`RomanGuardDetails`, new).
- Crowds have natural period names. Rome has six extra visitors, and its merchants are named (`WorldCharacterCrowds`, `RomanCityVisualUpgrade`). The café barista is Sofia.
- Walking speeds up and slows down smoothly, with a light head bob (`CafeWalkController`). Guides jog to keep up, their animation speed matches their walking speed, and their gaze is smoothed (`AgentAnimator`). Background characters follow routines (`AmbientNpcRoutine`).
- Rome has more street life: amphorae, crates and banners (`RomanAtmosphere`).

### Interface
- One shared style (`LumenUiStyle`, new): glass panels, rounded sprites, accent colours for each world, and the Inter typeface (SIL OFL 1.1, from https://github.com/rsms/inter/releases/download/v4.1/Inter-4.1.zip, licence in `Assets/Resources/Fonts/Inter/OFL-LICENSE.txt`).
- The front page, hub world picker, visit header, guide chooser, activity panel, microphone pill, image panel and café order screen were restyled. Labels now use sentence case ("Back", "Choose a world", "Pick up", "Table service").
- The hub HUD no longer overlaps. "Choose a world" sits in the top-left group, the world cards are laid out below it, and the guide panel fades out while the cards are open.
- Keyboard focus shows a hollow gold ring (`LumenKeyboardFocus`). The old outline tinted see-through buttons olive.
- **New: in-world map** (`WorldMapOverlay`, the **Map** button at top right). It draws the walkable floor plan from the navigation mesh, framed around the places it lists. It shows you, your guide and up to 12 places, with one marker per exhibit and every stall of a destination. Choosing a place, in the list or on the plan, starts a guided walk there.

### Answers (local model)
- While the local model is writing an answer, or Kokoro is synthesising speech, the player limits itself to 30 frames per second (`LumenInferenceFrameBudget`, new). The 3D view, the model and the voice share the same small GPU. Over one run each (Round 5 without the limit, Round 6 with it), answer times fell: Rome 5.10 s → 2.16 s, classroom 3.18 s → 2.43 s, museum 11.27 s → 3.00 s.
- The offline replies are friendlier and keep proper nouns intact (`LumenOfflineGuide`, `AgentResponseHandler`).
- Corrected note: the Antikythera mechanism answer had said the device "reconstructs missing parts". The note now says only fragments survive. Re-asked three times, the answer was correct each time.

### Voices
- Kokoro now loads when the backend starts. Previously it loaded only when the player first asked for the speech settings, so a question in the first seconds of a session was read in the Windows voice.
- The backend now reports that the voice is `loading`. While it is, the player waits up to 12 s for the natural voice instead of using the Windows voice. The reply text appears in the transcript straight away either way.
- Speech synthesis also gets the 30 fps limit. Without it, the first sentence in Rome took about 17 s to synthesise while the world rendered at 60 fps (Round 9); with it, about 6 s (Round 10). With the player closed, the same sentence takes 2.1 s, and repeats take 1.6 s.
- The speed check that decides between Kokoro and the faster Piper voice now keeps the better of two runs, with a limit of 1.2× real time. A machine measured as too slow is no longer reloaded every 10 s.
- Measured Kokoro synthesis time per second of audio on this PC: 0.17–0.24 s on the NVIDIA GPU, 0.35–0.39 s on the CPU alone.

### Tools
- `package_release.py` now copies `accounts.py`. Without it, a packaged backend failed to start (`ModuleNotFoundError: accounts`).
- `verify_local_delivery.py` accepts Kokoro or Piper and records which one was used.
- `run_acceptance.py` has `--live` (real local model and voice) and `--model`.

## Test results

Every build compiled with 0 errors and the same 3 existing warnings.

| Check | Build | Result |
|---|---|---|
| Backend unit tests | — | 182 passed |
| Kokoro voice tests | — | 9 passed |
| Tools tests (packaging, launcher) | — | 3 passed |
| Functional suite (all worlds, UI, overflow, map, walks) | Round 6 | 382 checks, 0 errors, 0 text overflows |
| Functional suite | Rounds 7, 8, 9 (map fixes) | 382 checks, 0 errors, 0 overflows each |
| Functional suite | **Round 10 (final)** | **382 checks, 0 errors, 0 text overflows** |
| Characters suite, live local model + Kokoro | Round 5 | 340 checks, 2 errors (museum answer 11.27 s; museum speech did not start within 15 s) |
| Characters suite, live local model + Kokoro | Round 6 | 340 checks, 0 errors (first reply used the Windows voice) |
| Characters suite, live local model + Kokoro | Round 9 | 340 checks, 1 error (Rome speech did not start within 15 s); first reply used the Windows voice |
| Characters suite, live local model + Kokoro | **Round 10 (final)** | **340 checks, 0 errors; all five replies spoken by Kokoro** |
| Local delivery protocol (48 prompts, backend only) | — | 48/48. Ollama median 1253 ms, p95 2358 ms. 6 voices. 6/6 interrupted turns recovered in 1.0–1.7 s |
| Wikipedia/Commons images (7 topics) | — | 7/7 CC or public-domain images. About 8–9 s for a new topic, 0.02 s cached |

Live answer times, measured in the player from question to full answer, one run per build:

| World | Round 5 | Round 6 | Round 10 (final) |
|---|---|---|---|
| General (built-in guidance) | 0.09 s | 0.10 s | 0.54 s |
| Café (built-in phrase) | 0.05 s | 0.06 s | 0.06 s |
| Rome (local model) | 5.10 s | 2.16 s | 3.41 s |
| Classroom (local model) | 3.18 s | 2.43 s | 2.12 s |
| Museum (local model) | 11.27 s | 3.00 s | 2.48 s |

The live runs used the Ollama server already running on `127.0.0.1:11435` (started 23 December, not by this session), with `lumen-qwen3.5-2b-text` fully on the NVIDIA GPU (1.37 GB). A server I tried to start on the same port could not bind, so every live result above came from that existing server. It was used read-only and left running.

### Visually checked (screenshots reviewed)
- Hub at 1600×900, and at 1024×768 with the largest text size: no overlaps.
- The front page's Destinations and Explore pages, and the Back button with its focus ring.
- The café menu, and the museum "Look around" prompt.
- Lucius's helmet, crest and sword (no clipping), Cassius's crest, and the Rome props.
- The map in all four places, at 1920×1080 and at 1024×768 with the largest text, over Rounds 6–9:
  - Round 6: Rome showed twelve copies of one marker, and HUD edges showed around the card.
  - Round 7 fixed both. The café and museum plans were still small (the frame included far-off walkable scraps), and museum names were in capitals.
  - Round 8 widened the card and stopped distances breaking.
  - Round 9 framed the plan around the listed places, and the café, museum, Rome and classroom plans all read clearly.
  - Round 10 has the same map code as Round 9.
- Round 10: hub world picker at 1024×768 with the largest text, Rome and the classroom at 1720×720 with the largest text, the café menu, the Rome chat panel and the guide chooser.

## Known issues and limits

Tested, still open:
- **Cloud-only suites do not apply.** The `conversation`, `live-walk` and `images` acceptance suites wait for the Gemini Live socket, which local-only mode never opens. On Round 5, all 23 checks not tied to the cloud passed, and the 31 failures were all waits for that socket.
- **New image topics take about 9 s.** The image arrives after the answer. Topics already looked up return at once for 7 days.
- **The local model is slower while the 3D view is busy.** Answers were 0.7–1.3 s with the player closed and 2–3 s with it open. One earlier run reached 11 s in the museum.
- **Some answers are awkward.** Asked for coffee, the café guide said "I don't drink coffee", suggested pastries, and mentioned Karak chai only in passing. The "quiet friend" practice reply says "nice to meet you" to a friend. Both are logged and not changed.
- **First-reply voice.** On this PC, Kokoro took 4–25 s to load, depending on what else was using the GPU. A question asked in the first seconds can wait up to 12 s for its audio. If Kokoro is still not ready by then, it uses the Windows voice (Round 6 and Round 9; Round 10 got Kokoro).
- **Timing varies.** Each build had one live run. The PC's memory and CPU were often near their limits, so answer and speech times moved by several seconds between runs.

Not tested:
- Opened panels (map, chat, guide chooser) at 1720×720. The suite captures only the plain world view at that size.
- Other GPUs, CPU-only machines, and machines without Kokoro installed (only the code path is unit-tested).
- A packaged release built from this branch on a clean PC.
- Long sessions with the live model beyond the existing soak suite.
- Speech recognition with a real microphone in a noisy room.

No result here proves that every bug is gone. A unit test passing is not counted as a visual check.

## Files not included in the commits
`ProjectSettings/ProjectSettings.asset` (line endings only) and `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset` (Unity's dynamic glyph cache) changed when the editor ran. Neither is a real change. Both are left out of the commits.
