# Test plan and results

- **Dates:** 2026-12-24 to 2026-12-27.
- **Paths:** evidence paths are relative to `D:\Lumen-Redesign-20261224\`.
- **Machine:** see [07-Performance](07-Performance.md#hardware-and-software).

A passing automated check is not a visual verification. Section 6 lists what was looked at by eye, and [05-Issues](05-Issues.md#not-tested) lists what was not tested at all.

## 1. Plan

| Layer | Method | Tool |
|---|---|---|
| Static | Type check, lint, production build | `tsc --noEmit`, ESLint, `next build` (Turbopack) |
| Backend (desktop runtime) | Existing unit suite | pytest |
| Web flow | 22 scripted checks against a **production** server (`next start`). `/api/chat` points at a local OpenAI-compatible stub (`web-e2e/llm-stub.mjs`): the first model in the list fails on purpose, so the fallback is exercised. The second answers after a 400 ms artificial delay. | Playwright 1.66.1 driving headless Edge 159 on SwiftShader. The slowest renderer was chosen deliberately. |
| Layout | Landmark-label overlap in 10 fixed viewpoints | `web-e2e/label_overlap.py` |
| Performance | See [07](07-Performance.md) | `perf_worlds.py`, `fps_probe.py`, `js_weight.py`, `portal_*.py` |
| Unity | Compile check, licence probe, static glyph check | Roslyn (MSBuild) against Unity 6000.6.2f1 reference assemblies; Unity batch mode; Python cmap parser |
| Visual | Screenshots of every changed screen and guide, looked at one by one | Playwright, Blender renders |
| Security | Pattern scan for secrets in changed files and evidence | PowerShell `Select-String` |

## 2. End-to-end flow (production server)

**Final run:** `logs/e2e-local-final8.txt` on the deployed build (`2b986a2`), served locally with `next start` against the stub and without the Gemini key. **22 of 22 passed.**

The measured details below are from the run on `1902fdf` (`logs/e2e-local-final6.txt`, screenshots in `screenshots/e2e-final6/`). Later builds changed only the Live AI route, the notes given to models, and some text. The earlier final run (`logs/e2e-prod-final5.txt`, 22/22 in 390 s, CPU at 94 % from other applications) is in the run history.

| # | Check | Result and measured detail |
|---|---|---|
| 1 | Rome: world becomes live | PASS. 29.1 s from navigation on SwiftShader under load. GPU timings are in 07. |
| 2 | Rome: greeting visible | PASS |
| 3 | Rome: typed question streams an answer | PASS. First words after 0.9 s, full reply after 1.75 s, including the stub's 400 ms delay. |
| 4 | Asking about an exhibit records a discovery and frames it | PASS. "Journal: 1 of 5 landmarks discovered"; back-to-guide chip shown. |
| 5 | Journal: J opens it and shows the takeaway | PASS |
| 6 | Postcard made on the device, with share fallbacks | PASS. 1080 × 1350 image; buttons Share, Download, Copy link. |
| 7 | Quiz: three questions with feedback and a score | PASS. Feedback on 3 of 3; score screen. |
| 8 | Sheet: Esc closes it | PASS. Gone after 1.46 s, including the exit animation. |
| 9 | Settings: keyboard focus is trapped in the open sheet | PASS. 30 of 30 tab stops stayed inside. |
| 10 | Settings: text size, reduced motion and contrast apply | PASS. `xl`, `reduce`, `high`; chat text 19 px. |
| 11 | Settings are saved in this browser | PASS |
| 12 | Help: ? opens the controls sheet | PASS |
| 13 | Walk: T right after closing a sheet switches to walking, and W moves | PASS. 5.4 m in 2 s of W. |
| 14 | Walk: the amphitheatre's outer wall stops the visitor | PASS. Stopped at ellipse e = 1.094; the wall face is at 1.09. |
| 15 | Walk: the gaze chip appears, and E asks about it | PASS. "Looking at Arena performance"; new reply. Landed at (0.0, 1.6, 3.4), not inside a wall. |
| 16 | Travel: "take me to the museum" goes there | PASS |
| 17 | Portal offers to continue the last world | PASS. "Continue in the Museum". |
| 18 | Desktop: no uncaught page errors | PASS |
| 19 | Fallback: with Live AI down, answers come from verified notes | PASS. Notice shown; reply "The real Colosseum opened in AD 80 under Titus, seated roughly 50,000, and according to its reconstructed dedication …" |
| 20 | Mobile (390 × 844): greeting visible, one scrolling chip row, no sideways scroll | PASS. Page overflow 0 px. |
| 21 | Mobile: tap targets at least 24 px (WCAG 2.2 SC 2.5.8) | PASS. None under 24 px. |
| 22 | Mobile: a reply is readable on screen | PASS |

### Run history

Failures are kept here, not hidden.

| Run | Server | Result | What failed, and what happened |
|---|---|---|---|
| `logs/e2e-dev.txt` | dev | 21/22 | Portal resume button took 31–40 s. A real bug: the portal imported the world bundle. Fixed (F9). |
| `logs/e2e-prod.txt` | production | 21/22 | Exhibit discovery. **Test timing:** the discovery is recorded when the reply finishes, and the check waited only 1.5 s. The check was changed to wait for the reply. |
| `logs/e2e-prod-final.txt` | production | 22/22 | — |
| `logs/e2e-prod-final2.txt` | production, after the skeleton and shader fixes | 22/22 | — |
| `logs/e2e-prod-final3.txt` | production, opaque sheets | 22/22 | One screenshot (`06-settings.png`) caught a translucent sheet frame under load. It could not be reproduced (O6). |
| `logs/e2e-prod-final4.txt` | production, label declutter | 21/22 | Portal "Continue in" timed out. A real problem on software rendering: the live Kai's WebGL context took 13–26 s to create after a world. Fixed (F15). |
| `logs/e2e-prod-final5.txt` | production, build released first (`c4d990b`) | 22/22 | — |
| `logs/e2e-local-final6.txt` | production, build `1902fdf` (Live AI refusal handling, Knowledge mode answers) | 22/22 | — |
| `logs/e2e-local-final7.txt` | production, build `c1a7b34` (Gemma 4 on the Gemini API; the stub stands in for it) | 22/22 | — |
| `logs/e2e-local-final8.txt` | production, **deployed build** `2b986a2` (follow-up notes) | **22/22** | — |

The tests themselves were also tightened along the way. The wall test now requires e ≤ 1.12 after walking until still, and the walk, wall and gaze checks read the camera position from the `?qa=1` test hook.

### Live site after deployment (odyvia.vercel.app, 2026-12-26)

The live site's hosted models refuse every request (05, O13), so the scripted run above, which expects the stub's answers, cannot run there. These checks ran against the live site instead.

| Check | Result | Evidence |
|---|---|---|
| Pages | 200 for `/`, `/about`, `/privacy`, `/download`, `/login`, `/signup` and the five worlds (`/world/hub`, `ancient-rome`, `museum`, `classroom`, `cafe`); 404 for an unknown world | Command output in this session |
| Health | `/api/health` → `{"status":"ok","service":"lumen-web","accounts":"postgres"}` | Same |
| Live AI status | `GET /api/chat` → `ok: false`, `reason: customer_verification_required` | Same |
| Live AI question | `POST /api/chat` → 503 "Live AI isn't available on this site right now", with both models listed as 403 `customer_verification_required` | Same |
| Five worlds in a browser (headless Edge, SwiftShader) | **5/5.** Each started in Knowledge mode, made 0 requests to Live AI, raised no page errors, and answered a suggestion chip and a typed question from verified notes (10 of 10 answers, no canned reply). Live in 5.8–9.6 s. | `logs/prod-knowledge.txt`, `screenshots/prod-knowledge/` |
| Accounts API | **10/10.** Sign-up, session, a discovery saved, sign-out, a wrong password refused, sign-in, the discovery kept, deletion, and sign-in refused after deletion. A throwaway `example.com` account was used and deleted. | `logs/prod-accounts-roundtrip.txt` |

**After Live AI moved to Google's free Gemini API (2026-12-27):**

| Check | Result | Evidence |
|---|---|---|
| Live AI status | `GET /api/chat` → `{"ok":true,"model":"gemma-4-26b-a4b-it"}` | Command output in this session |
| 10 questions across the five worlds, one every few seconds (`c1a7b34`) | **10/10 answered by Gemma 4.** First words after 1.1–4.4 s, full replies after 1.4–4.9 s. | `logs/prod-gemini-batch1.txt` |
| Five worlds in a browser with Live AI (`c1a7b34`) | **5/5.** Every world showed "Live AI" and had no page errors. Both questions (a chip and a typed follow-up) were answered by `gemma-4-26b-a4b-it`, and each reply was complete 3.9–5.6 s after asking. One weak answer: "Who found it?" got "I am not certain" (fixed as F20). | `logs/prod-live.txt`, `screenshots/prod-live/` |
| The same, after the follow-up fix (`2b986a2`) | **5/5.** "Who found it?" → "French soldiers found the stone in 1799 near the town of Rashid …"; "How many people could it hold?" → "roughly 50,000 spectators". Replies complete in 3.6–10.7 s; the slowest waited through busy retries. | `logs/prod-live2.txt`, `screenshots/prod-live2/` |

Before deploying, the route was measured locally with the real key. Ten questions got 5 Gemma answers before the retry change and 8 after (`logs/route-gemini-batch1.txt`, `route-gemini-batch2.txt`). The browser e2e against the stub passed 22/22 on both builds (`logs/e2e-local-final7.txt`, `e2e-local-final8.txt`).

The refusal handling was also rehearsed locally against a stub that refuses like the Gateway. With the status known, worlds start in Knowledge mode and make 0 requests. If the status is stale, the first question makes 1 request, shows "isn't available" and switches to Knowledge mode; the next question makes none (`logs/refusal-flow-local3.txt`, `screenshots/live-ai-refused-2/`).

## 3. Landmark labels

`web-e2e/label_overlap.py` stands at fixed viewpoints in walk mode and measures every visible label's box:

- Rome: 6 viewpoints.
- Museum: 2.
- Classroom: 1.
- Café: 1.

| Build | Overlapping pairs | Under the header | Evidence |
|---|---|---|---|
| Label declutter | 0 | 0 | `screenshots/labels/label-overlap.json` and 10 screenshots |
| Final build | 0 (44 labels visible across the 10 views) | 0 | `logs/label-overlap-final.txt`, `screenshots/labels-final/` |

## 4. Static checks and unit tests

| Check | Result | Evidence |
|---|---|---|
| `tsc --noEmit` | 0 errors | Run after every change, the last on 2026-12-27 |
| ESLint | 0 problems | Same |
| `next build` (production, Turbopack) | Exit 0, 19 routes | `logs/web-build-gemini4.txt` (deployed build); earlier `web-build-final10.txt` |
| Knowledge mode answers | All 20 suggestion chips answered by a note (8 got the canned reply before); the follow-up "How many people could it hold?" after a Colosseum question returns the Colosseum note; 16 other questions spot-checked, including off-topic ones, which get the canned reply instead of a wrong note | `suggestion_audit.cjs` and `offline_extra.cjs`, run on the real `offlineAnswer` with jiti |
| Backend pytest | 179 passed in 30.67 s, after the CORS origin change (one existing test extended). Earlier final: 179 in 22.94 s; baseline 179 in 18.11 s. | `logs/backend-pytest-final2.txt`, `logs/backend-pytest-final.txt`, `baseline/backend-pytest.txt` |
| Secret scan | 0 matches in 32 changed or new repo text files and 105 evidence text files | Patterns: Google, OpenAI and Vercel key formats, private-key headers, JWTs, database URLs with passwords, `*_API_KEY=` assignments |

## 5. Unity

| Check | Result | Evidence |
|---|---|---|
| Compile all project scripts (Roslyn, Unity 6000.6.2f1 reference assemblies) | **0 errors**, 55 warnings | `unity/roslyn-compile-final.txt` |
| Editor batch mode (needed for a fresh Windows build, the acceptance suites and a WebGL build) | **Blocked.** Exit 198, "No valid Unity Editor license found" (0 entitlements). | `logs/unity-license-probe-final.log` |
| Glyphs | 4 characters in script strings are outside the TextMesh Pro static atlas: → ×5, − ×2, │ ×1, ● ×2. All 4 are in `LiberationSans.ttf` (2,294 mapped code points), which the dynamic fallback draws from. **Static check only.** | `unity/glyph-check.txt` |
| Earth preview, classroom board | Changed in code; **not rendered** | — |

Unity's acceptance suites, a fresh Windows build and a WebGL build were **not run**, because of the licence block above. Signing in to Unity Hub on this machine would unblock them.

## 6. Visual verification (looked at by eye)

| What | Where |
|---|---|
| All five worlds, baseline against final, same GPU and viewport | `reports/before-after-worlds.jpg` |
| Rome talk view with both rebuilt guides; skinning intact after the skeleton fix | `screenshots/skeleton-share/rome-talk-ui.png`, `rome-lucius-talk.png`, `rome-romans-close.png` |
| Roman outfits from the front and back; belt close-ups | `characters/out2/romans-front-back-v7.jpg`, `aurelius-belt-zoom-v7.jpg`, `lucius-belt-zoom-v7.jpg` |
| Portraits, old against new | `characters/out2/portraits-old-new.jpg` |
| Sheets over large chat text, on GPU and software, with and without high contrast | `screenshots/sheets-legibility/` |
| Landmark labels in 10 viewpoints | `screenshots/labels/` |
| Portal: live Kai on GPU; portrait faded at the chest on software | `screenshots/software-portrait/portal-gpu.png`, `portal-sw.png` |
| Kai live, baseline against final (unchanged) | `screenshots/kai-hair/kai-hair-baseline-vs-new.png` |
| Every step of the final e2e run | `screenshots/e2e-prod-final5/` (18 images) |
| Live site in Knowledge mode: the Courtyard and the café | `screenshots/prod-knowledge/hub.png`, `cafe.png` |
| Live site with Live AI: the museum follow-up answered from the notes | `screenshots/prod-live2/museum.png` |
| Refusal notice and Knowledge mode after a stale status (local) | `screenshots/live-ai-refused-2/b_cold_instance.png` |
| World stills used by the portal and loading screens | `screenshots/stills-final/` |

## 7. Not tested

See [05-Issues → Not tested](05-Issues.md#not-tested). In short:

- Live AI under many visitors at once.
- Microphone and spoken output.
- OS share sheets.
- The account forms in a browser (the API was tested on the live site).
- Unity at runtime, and its builds.
- Real phones, Safari and Firefox.
- Screen readers.
- Long sessions.
