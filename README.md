# Lumen

Lumen is an embodied AI learning experience: a walkable hub and four guided destinations (Ancient Rome, the Museum, the Classroom and the Café) where AI guides talk, listen and explore beside you. It has three parts:

- The desktop app and its local runtime generate every answer on your own computer, with no cloud AI calls.
- The website answers through a hosted open model by default (Gemma 4 on Google's free Gemini API), so visitors can start without downloading anything. When it is busy, the website answers from verified notes and says so. It can also switch to the desktop runtime or to on-device browser AI.

| Part | Folder | What it is |
| --- | --- | --- |
| Desktop 3D app | `Assets/` | Unity 6000.6.2f1 project with walkable worlds, embodied guides, voice in and out, and optional local accounts |
| Local runtime | `embodied-ai-backend/` | Flask service: Qwen 3.5 2B through Ollama, Kokoro neural voices (Piper fallback), Whisper speech recognition, accounts and progress |
| Website | `web/` | Next.js site at odyvia.vercel.app. A portal leads into five explorable three.js worlds with live 3D guides, plus a journal, postcards, quizzes and reading and motion settings. Live AI is the default: Gemma 4 through Google's free Gemini API, with verified notes when it is busy. Deploys to Vercel; see [web/README.md](web/README.md). |

## Run locally

1. Open this folder in Unity 6000.6.2f1. The startup scene is `Assets/Scenes/HomeScene.unity`.
2. Start `Start-Lumen-Backend.cmd` for local conversation and speech, or `Start-Lumen-Hybrid.cmd` for local conversation with Gemini speech. See the [backend setup guide](embodied-ai-backend/README.md) for Python, Ollama, and voice configuration.
3. Optional: open **Account** on the front page to create a local account. Guides greet you by name, and visits, conversations and discoveries are saved (SQLite under `%LOCALAPPDATA%\Lumen`).
4. Press Play in Unity and choose a destination. Use WASD to move, right-click to look around, Esc to release the cursor, and E to interact. Use **Worlds** to return to the hub.

## Project layout

| Folder | What belongs there |
| --- | --- |
| `Assets/Scenes` | The hub, science classroom, café, and Ancient Rome. The museum uses the classroom scene with its own runtime setup. |
| `Assets/Scripts/Worlds` | Hub, café, classroom, museum, and Rome behavior. `Shared` contains setup, scene transitions, and navigation used across worlds. |
| `Assets/Scripts/Agent` | Guide appearance, conversation, voice, and navigation. |
| `Assets/Scripts/Home`, `UI`, `Player`, `Interaction` | Home chat, menus and in-world UI, player controls, and object interactions. |
| `Assets/Scripts/Backend`, `Settings`, `Audio` | Unity API client and message models, preferences, and audio mixing. |
| `Assets/Scripts/Validation` | Opt-in player verification routines. Recorded test inputs are in `Assets/StreamingAssets/Verification`. |
| `Assets/Editor` | Editor-only art, build, world setup, and validation tools. |
| `Assets/Art`, `Materials`, `Navigation`, `Prefabs` | Character and prop source art, scene materials, baked navigation, and authoring prefabs. |
| `Assets/Resources` | Named assets loaded at runtime, including characters, destination previews, exhibits, and audio. |
| `Assets/ThirdParty`, `Assets/TextMesh Pro` | Imported models, textures, animations, licenses, and text rendering assets. |
| `Assets/Settings`, `Packages`, `ProjectSettings` | Input and rendering assets, Unity package versions, and project configuration. |
| `embodied-ai-backend` | Flask service, Ollama and speech integrations, accounts, knowledge data, and backend tests. |
| `web` | Next.js website and browser edition (accounts, dashboard, world chat, WebLLM worker). |
| `Tools`, `Docs` | Launch, release, test and asset tooling, plus project documentation. |

Unity regenerates `Library`, `Logs`, and IDE files as needed. The backend's `.venv` is local to this checkout. Keep an asset and its `.meta` together when moving either from the filesystem.

## Build and test

Use `LumenReleaseBuild.Build` for a Windows x64 player. See the [release runbook](Docs/AI/ReleaseRunbook.md) for build and packaging commands.

Run the backend suite from this folder after installing the voice requirements.

```powershell
.\embodied-ai-backend\.venv\Scripts\python.exe -m pytest -q -p no:cacheprovider
```

Website checks, run from `web/`: `npm run lint` and `npm run build`.

See [Unity project context](Docs/AI/UnityProjectContext.md) for the scene routes and runtime entry points. [Project progress](PROJECT_PROGRESS.md) and the [completion guide](PROJECT_COMPLETION.md) record earlier milestones.

For the browser target, see the [web release handoff](Docs/AI/WebRelease.md).

For the latest local presentation build, fixes, test results and design references, see the [19 November delivery review](Docs/AI/DeliveryReview-2026-11-19.md). `Tools/Start-LumenDemo.ps1 -Player <path-to-Lumen.exe>` checks actual local generation and Piper before opening a player with separate presentation preferences.

The [23 December upgrade notes](Docs/AI/Upgrade-2026-12-23.md) describe the website, accounts, the Kokoro voices, response-time work and the Unity interface and Rome changes, including what was and wasn't verified.

The [24 December redesign](Docs/Redesign-2026-12-24/README.md) is the latest pass, and its folder holds the current product state. It covers:

- The website's world screen, the guides, the Rome set pieces, the journal, postcards, the quiz and accessibility settings.
- Performance work and the Unity Earth and board fixes.
- Research, design direction, test results, measured performance, asset licences and deployment readiness.
- An honest list of what is still open or untested.
