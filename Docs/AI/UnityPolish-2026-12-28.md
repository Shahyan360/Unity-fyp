# Unity polish — 28 December 2026

Branch `unity-finalization-20261227`, on top of `4609235`. Nothing was pushed or deployed, and no live service was changed. This round answers the feedback list from 27 December: guide movement, getting stuck in Rome, the first screen, character heads, practice, voice delay, labels and menus, names, the word "Lumen", colour, jumping, pictures, and the empty café, classroom and museum.

Final build: `D:\Lumen-Unity-Final-20261227\Builds\Round30\EmbodiedAI.exe` (build GUID `00b36389fd0743b0bce35157633c9c25`, 640 MB). Evidence (screenshots, journey JSON, logs) is in `runs\r12-…` to `runs\r30-…` in the repository folder; `runs\` is not committed.

## What changed

### Names and wording
- Guides now have plain names: Adam (was Kai), Omar (was Orion) and Professor Hassan (was Theo). Maya, Aurelius and Lucius stay. Internal ids (`kai`, `orion`, `theo`) are unchanged, so saved settings still work.
- "Lumen" no longer appears in anything a visitor sees. The product is "Embodied AI" and the player is `EmbodiedAI.exe`. Code names (`Lumen*` classes, preference keys) are unchanged.
- The museum banners that read LUMEN now read ART and HISTORY. The engraved "LUMEN" on the café espresso machine is removed (`ModelBranding`).

### Guides: following, walking and getting stuck
- Guides choose a place beside you only when you have moved more than 0.6 m, face where they walk, and turn to you when you stop. They speed up to keep pace and slow down near you (`AgentCompanionController`).
- If a guide makes no progress for 1.5 s it tries the other side of you. After 3 s, or when it is more than 22 m away, it reappears beside you. A guide sent somewhere that cannot get there reappears at the destination after 3 s.
- Walk and jog animations switch with a dead band, so they no longer flicker between the two, and blend over 0.18 s (`AgentAnimator`).

### You: jumping and getting stuck
- Space jumps (`CafeWalkController`).
- New `VisitorSafetyNet`: it remembers the last place that has a walking route back to where you arrived. If you hold a direction for 4 s and move less than 0.4 m from a spot with no such route, it returns you there and the guide says so. The railing at the Rome arena viewing area also blocks the gap you could fall into.

### Characters
- Omar and the Roman guards had a dark, ragged shape on their heads, like a brimmed hat. The cause is the body's afro: part of it is alpha "shells", and part is modelled into the head itself. For the bare-headed costumes (museum guide, Roman guard), the shells are hidden and the head surface above the brow is pulled in to a skull-sized ellipsoid. The painted curls then read as short curly hair (`TailoredCharacterWardrobe`).
- Arena spectators are varied: two body types, six tunic dyes, and no swords in the stands (`RomanArenaPerformance`, `WorldCharacterCrowds`).

### First screen and lobby
- New front page: animated colour field, "Step inside. Ask anything." heading, typed greeting from the guide, four destination cards with live previews, hover lift, and a staggered entrance (`LumenFrontPage`, new `FrontPageEffects`). Motion respects the reduced-motion setting.
- The destination chooser ("Where shall we begin?") has photo cards and high-contrast "Explore →" buttons.
- Lobby (`HubColourUpgrade`, new): sunset sky dome and sun, warm light, each portal shows a photo of its world in an arch with a glowing rim in the world's colour, a coloured floor rosette, light strips toward the portals, and floating lanterns.
- The four destination preview images were retaken from this build.

### Menus, labels, chat and map
- One colour system: indigo glass panels and a brighter accent for each world. Status pills are compact (a layout bug had made each one about 84 px tall).
- Settings show each option as a tile: a small grey name over the current value, with an accent edge. With the largest text on a small screen a tile falls back to one line. Opening Settings in a world closes the chat panel.
- The Settings drawer and the Practice panel now have their own canvas above every HUD, so the status pill, the objective card and the chat transcript no longer draw over them. Solid panels are close to opaque: the UI blends in linear colour, and the old alpha of 0.94–0.975 let a bright scene show through at roughly a fifth of its brightness.
- Chat transcript: names in bold and colour, your lines and the guide's lines told apart, other people's lines in italics.
- Map: tinted floor plan with a bright edge, a soft glow and a light grid, and a pulsing ring around "you are here". Pins that would overlap are pushed apart.
- The home hint ("Walk to a portal or pick a destination") is white with a dark edge, readable on the sunset sky.
- No visible label overflows at 1024×768 with the largest text (the functional suite found 46 before this round).
- Microphone pill: "Press M to talk · hold V".

### Practice
- The Practice panel offers three scenarios as cards: Meet someone new, Job interview, Give a short talk. Each has a "Start →" label. The guide plays the other person, and the next prompt waits until the guide has stopped speaking (`LumenActivityPanel`, `SocialCoachingController`).
- On narrow screens or with large text the panel widens and shows shorter card text (`PracticeLayout`).

### Replies, voices and pictures
- Replies are shorter and friendlier. "Who are you?" gets the guide's introduction. "How can you help me?" now gets its own practical answer for each world instead of the same introduction word for word. Greetings, small talk and feelings ("I'm tired", "I feel down", "I'm so happy") are answered directly, like a friend, without sending the visitor somewhere. The model is told not to suggest a place or activity unless asked (`personas.py`, `app.py`).
- The model's reference notes no longer say "Lumen" or the old guide names. A live answer had said "Lumen's museum".
- The backend loads the language model when it starts, with the same settings as real answers, so the first question does not pay for loading it.
- The first clause of a reply is synthesised on its own, so speech can start sooner, and audio is cached. A long opening without an early comma is split before a joining word ("by", "because", "with"…), so the first chunk is about 5 to 9 words. The transcript holds the reply for up to 2.2 s so text and voice appear together.
- Until a reply's first sound the world renders at 15 fps (30 fps for the rest of synthesis and while an answer is written), because Kokoro shares the laptop GPU with the 3D world.
- The first reply after start-up waits for the natural voice instead of using the Windows voice when the player's first voice check times out.
- People you meet use a different pool of voices from the guides, chosen by gender (`neural_voice.py`).
- Pictures (Wikipedia/Commons) setting: Off, When I ask (default), or Always.

### Worlds
- Café: the street outside is no longer empty. Two rows of coloured shop buildings with lit windows, curtains, sills and glazing bars, shop signs and striped awnings, seven street lamps, a sky dome, planters and trees (`WorldSurroundings`, new).
- Classroom: teal wainscot, posters, plants. The rolling stand board, which showed a blank bright-green panel, is now a whiteboard with today's lesson on it. The exhibit caption on the blackboard no longer runs past its frame.
- Museum entrance: the gap between the gate and the portico is closed with a threshold. Facade and garden details were added.
- Museum arrival hall: seven public-domain paintings from The Met (Vermeer, Rembrandt, van Gogh, Bruegel, Cézanne).
- Museum wings: each wing has its own wall colour (sage, gallery red, slate blue) with a darker wainscot and brass rail. The natural history wing has a to-scale timeline of the Triassic, Jurassic and Cretaceous, and four specimen cases (ammonites, minerals, shells and corals, fossil teeth). Five more Met paintings hang in the painting gallery and the history wing: Degas, Manet, Cole, Poussin, Homer.
- All museum paintings now use the full-size Met image scaled to 1600 px, and keep their true proportions.

## Test results

Every build from Round 12 to Round 30 compiled with 0 errors and the same 3 existing warnings.

Acceptance suites, run with `Tools/run_acceptance.py` against the built player (Windows, NVIDIA T500, 1600×900 captures unless stated). "Offline" means no language model; "live" means the local model `lumen-qwen3.5-2b-text` on this PC's Ollama, with Kokoro voices and the Gemini key removed from the environment.

| Run | Build | Result |
|---|---|---|
| Functional | Round 30 | 382 checks, 0 failures, 0 overflowing labels (Round 23 had 46 overflows at 1024×768 with the largest text) |
| Characters, offline | Round 30 | 369 checks, 7 failures, all expected without a model: five "local answer within 8 seconds", "Talk opens chat with the person being viewed", "Typed gaze question identifies Earth through the live backend". 82 views, 0 missing components, 0 invalid materials |
| Characters, live | Round 30 | 369 checks, 0 failures |
| Characters, live | Round 27 | 1 failure: the first model answer (Rome) took 17.7 s with the model cold. A museum answer said "Lumen's museum"; both fixed |
| Backend tests (`pytest`) | source | 187 passed |

Voice delay in the game: seconds from the reply text to the guide's first sound. The player is running; one reply per world, so single samples. Round 29 and Round 30 were run back to back.

| World | Round 28 | Round 29 | Round 30 |
|---|---|---|---|
| Hub (first reply; includes waiting for the voice to load) | 2.37 | 3.95 | 3.83 |
| Ancient Rome | 8.96 | 4.37 | 2.43 |
| Museum | 4.04 | 4.73 | 3.50 |
| Café | 0.80 | 0.84 | 0.70 |
| Classroom | 2.14 | 0.94 | 0.90 |

With the player closed, Kokoro took 0.7 s for a 6-word clause and 2.4 s for a 23-word clause on the GPU. Running Kokoro on the CPU instead was slower in the game (first sound after 1.6 to 8.9 s), so the GPU stays.

Live dialogue against the backend (model warm; first text / full reply):
- "Who are you?" and "How can you help me?": different, short answers that name the guide, from local rules (under 0.1 s).
- "Hi, how are you today?", "I'm a bit tired, long day at university.", "I feel a bit down today.": friendly direct replies (under 0.1 s).
- "What did Romans eat for breakfast?", "Why is the sky blue?", "What would you recommend?" (café): correct, one or two sentences, first text 0.1 to 1.9 s, full reply 1.5 to 3.7 s.
- Practice (Meet someone new): starts, advances through three answers and finishes with an invitation to try another. Each scripted step returned in under 0.05 s.

## Ratings (own review of the screenshots, not a user study)

Out of 10, from the captures of Rounds 27 to 30. These are my own judgments against what a polished commercial product would show, not measurements.

| Screen | Rating | What keeps it from 10 |
|---|---|---|
| Front page | 8.5 | Strong; the "Choose a place" button is quieter than it should be, and card captions sit on busy photos |
| Lobby (hub) | 8 | Colourful and clear; the HUD hint is pale on the sky, and the companion panel is large |
| Settings | 8.5 | Opaque, aligned, fits at 1024×768 with the largest text |
| Practice panel | 8.5 | Clear cards; the guide's reaction to each answer depends on the model |
| Map | 8.5 | Readable plan and list; the list needs scrolling for 12 places |
| Chat panel | 8 | Readable over any world now; no visual feedback while the voice is loading |
| Café (inside and street) | 8 | Street windows good; some shop fronts are plain |
| Museum entrance and hall | 8.5 | Gap closed, paintings in true proportion |
| Museum wings | 8 | Colour, timeline, cases; side galleries still sparse in places |
| Classroom | 7.5 | Whiteboard and posters help; windows are plain white |
| Ancient Rome streets | 7.5 | Reads as Rome; materials are simple |
| Arena | 7.5 | Varied crowd; low detail up close |

Nothing is at 10. The largest remaining gaps are art detail in Rome and the classroom, and the voice delay on longer replies.

## Later on 28 December: faster replies, a calmer look, hands-on play

### Faster local replies (the answer is still written by the local model)

| Step | Before | After |
|---|---|---|
| Reading the prompt (player closed, warm model) | 1.5–1.9 s for 526–622 tokens | 0.17–0.18 s |
| First text (player closed) | 1.2–3.1 s | 0.26–0.42 s (0.66 s for the first question) |
| Full one-to-two-sentence reply (player closed) | 2.6–4.0 s | 1.0–1.1 s |
| Rome answer in the game (Round 30 player) | 6.10 s | 2.63 s, then 2.41 s |
| First sound after the question, streamed, in the game (Round 31) | not measured before | Rome 0.30 s, museum 0.12 s, classroom 0.13 s |

What changed:
- **Reused system prompt.** Each guide's system prompt is now identical from question to question. Ollama keeps its reading of it and starts after about 0.2 s. The backend reads the five main guides' prompts at start-up and again after each answer. Everything that changes per question goes into the visitor's message: notes, the world state trimmed to what affects an answer, and visitor facts.
- **Voice starts early.** It starts on the first clause: at a comma, or before a joining word after six words. Short exhibit answers now stream to the voice as they are written. Answers checked against a known fact (Rome aqueducts, Moon phases and others) still wait for the whole sentence, so a wrong first sentence is never shown or spoken.
- **Instant acknowledgement.** For a real question, a guide first says a short line in their own voice, such as "Good question." or "Let me see.". There are three lines per guide, rotated. The lines are voiced at start-up and played from the cache in 0 ms. They are sent only once they are cached, and never during role-play practice or for small talk. The text answer does not change.
- **GPU sharing.** Voicing lines ahead of time pauses while an answer is being written, because the model and the voice share one GPU.
- **Timing logs.** The backend log gives first-token, first-voice-text and synthesis times for every answer (`[timing]` lines).
- **Measuring what players hear.** The acceptance check now also measures the time from the question to the first sound, with clauses voiced as they stream, as in the chat window.

Voice options: Gemini speech (free tier, already supported as "hybrid") reads a complete answer and so starts no sooner than Kokoro. Unofficial free voice services were not used, because of their terms. Kokoro on this PC's GPU stays the voice. Without the player running it takes 0.6–1.0 s for the first clause. In the game it takes 0.6–2.5 s, because the 3D world shares the GPU.

### Calmer, more elegant look

- **Front page.** The coloured tint and moving colour fields are gone; the world shows in its own colours behind a quiet graphite fade. The headline is in two tones of white instead of a gradient, with a white primary button and frosted secondary buttons. Labels are in sentence case, and the card arrows and tags are neutral.
- **Shared style for every world.** Panels and chips are neutral graphite instead of violet. Primary buttons (Chat, Send, Choose a world) are white with dark text, and body text is near-white instead of cream. Each world keeps its colour only as a small dot.
- **Hub and chat.**
  - "Adam · Your guide" replaces "ADAM / YOUR COMPANION".
  - World names are in title case ("Courtyard", "Ancient Rome").
  - Names in the transcript are white and grey instead of blue and orange.
  - The caption reads "Aurelius is speaking…".
  - The chat panel is fully opaque.
  - The hub transcript has more room (the scroll hint was removed).
- **World picker.** Solid graphite cards with a faint edge and one coloured dot. Before, a coloured outline showed through every card.

### Found by playing the game (real mouse and keyboard, isolated profile)

| Found | Fix |
|---|---|
| A passer-by in Rome walked into the camera; a face filled the screen | Ambient people no longer pick a spot within 2.6 m of the visitor, and stop if they walk towards them |
| Visitors could walk onto the museum's tabletop miniatures and stand inside them | Each collection display has a solid case, also used by the guides' paths |
| Hub transcript showed about 3 lines, so your own question scrolled away | Hint removed; about 4 lines now |
| Coloured labels in the world picker, exhibit toolbar and objective card | Neutral, as above |
| Generic "Guide:" and "Assistant:" names in the hub transcript | The guide's own name |

Results after these changes: Round 35, 0 compile errors. Functional suite: 382 checks, 0 failures, 0 overflowing labels. Live characters suite: 0 failures, 82 views, 0 invalid materials. Backend tests: 197 passed. Round 35 live timings: first sound after the question was 0.13 s in the museum and classroom. In Rome it was 3.27 s, because that acknowledgement was not voiced yet. The backend now skips uncached lines and voices each guide's first line before any second ones. Re-measured on Round 35 with that backend (run r35c): first sound after the question 0.16 s in Rome, 0.12 s in the museum and 0.13 s in the classroom (single samples). Without the acknowledgement (run r35b, before the reordering), Rome's first sound was 8.80 s, because a fact-checked answer is voiced only once the whole sentence is written.

## Evening of 28 December: characters, skies, activities and café life

### Characters
- **Aurelius** (Rome's main guide) had a balding head and a plain tunic. He now has a full head of hair (a hair shell built from his own head texture, `CharacterHair`) and a cream tunic with wine-red stripes front and back (clavi), a gold-edged hem and neckline, a belt with a bronze buckle, and a wine-red wool cloak fastened by a bronze brooch on the left shoulder.
- **Lucius** (the guard) wears iron armour: chest and back plates with brass edging, layered shoulder plates, iron hoops at the waist, a studded belt and leather straps over a red tunic.
- **Professor Hassan's** hair looked torn from behind (alpha hair cards). The cards are hidden and his own sculpted hair is drawn as a shell instead.
- **Maya's** bob looked like a dark beanie with a gap at the nape. The cause was a hair crown whose faces pointed inward, so Unity showed the dark inside of the back. The crown is now fitted to her real head shape, faces outward, has fine combed grooves, and runs down to the nape.
- **Roman crowd:** guards in the new armour, workers and townspeople in dyed tunics; some townspeople have hair in different shades. Market sellers are townspeople too.

### Speaking, faces and gestures
- **Mouth:** the voice's frequency bands drive the mouth shapes (open, round, wide), lips close briefly when the voice drops, and the smile is warmer while speaking (`CharacterFacialAnimation`).
- **Expression:** brows lift on stressed syllables; blinks close fast and open slowly, sometimes twice.
- **Body language:** the head nods on stressed syllables instead of a fixed sine; head and shoulders drift slightly; the forearms lift and beat in time with the voice, alternating hands; listening guides give small irregular nods (`AgentAnimator`).
- **Eyes:** the eyes now move on their own. They hold on the visitor with tiny saccades and glance aside for a moment while thinking, with a blink on large shifts.

### Skies
- New sky shader (`LumenSky.shader`): a gradient sky with a soft sun and drifting clouds. Home has a soft daylight sky; Rome a deeper blue with a visible sun. The old galaxy skybox, the pink sky dome and the floating coloured lanterns are removed (6 MB of third-party skybox files deleted).

### Activities ("Things to do")
- Each world has a short checklist under the world name that completes itself from what the visitor does (`WorldActivities`). Progress is saved on this PC. The header folds the list away.
  - Ancient Rome: explore three landmarks, read a sign, talk with a resident, ask your guide, rehearse in Practice.
  - Café: order, collect the order, chat with the barista, get to know a guest, rehearse in Practice.
  - Classroom: open a 3D model, explore three, ask your teacher, rehearse a short talk.
  - Museum: ask about a painting or object, study three works, turn an object around in 3D, ask your guide.
- A short note appears at the top when a step is done.

### Side characters
- **Café:** every so often a guest walks up to the counter, orders out loud ("A flat white, please."), the barista works and answers ("Coming right up!"), and the guest goes back to their seat. One guest at a time, and never through the visitor.
- **Rome:** market sellers call out their goods when the visitor is near ("Fresh figs! Sweet as honey!").
- Spoken lines float briefly over the person.
- Each Roman resident now has a trade and a manner (baker, stonemason, wine seller, retired soldier, dyer…), so their replies differ.
- A café guest was called Omar, like the museum guide. He is now Bilal.

### Fixes
- **Café arrival:** the bright bar across the top of the view was a neon strip under the front awning, just above the arrival camera. It is turned off. A second, thinner neon band under the roof showed as a stray line at 1600×900; it is also off (checked in the Round 47 studio capture).
- **Front page:** the guide's greeting bubble could stay empty if its typing animation was interrupted. The full line is now always restored.
- **Accounts:** the player read the account's creation time as text although the service sends a number. It is now read as a number.
- **Microphone pill:** with the largest text at 1024×768 it covered the exhibit card in the classroom. It now moves beside the card, or above it when there is no room.
- **Museum:** the activity list did not appear, because the museum's HUD uses the name "Museum", which the scenario lookup did not recognise. Fixed in Round 44.
- **Activity list:** with the largest text on small screens its header spilled past its box (the functional suite caught this in Round 42). The card now sizes to its text and no longer stretches across the top-left column.
- **Museum progress:** museum visits were saved to the account as "general_assistant", so "worlds explored" could not reach 4 of 4. Seen in Round 44 after visiting the café and the museum (the account showed 1/4). The scenario lookup now knows the name "Museum", which also fixes the activity list at the root.
- **Signing out:** the form kept the green "Welcome, …" line and reopened on "Create account". It now says you are signed out and opens on "Sign in".
- **Sign-in form:** the password box showed the sign-up rule ("8+ characters, not only letters"). It now just says "Password" when signing in.
- **Account summary:** a short line under the numbers now says what fills them in, or that progress is saved after every visit.
- **Greeting bubble:** for the first half-second it was an empty white box. The "Adam · Your guide" line now shows at once, and only the message types out.
- **Hint wording:** the interaction card said "Aim at an exhibit or a person" in every world, including the café and Rome. It now says "a person or an object".
- **About:** the faint "About ›" box is now a dark "What is Embodied AI? ›" pill on the "Pick a place" line, readable even when the guide stands behind it. The About page now covers all four worlds, the "Things to do" lists and the local model.
- **Home hint:** now on a dark chip, so it no longer turns pale against the sky.
- **Microphone right after start-up** (reported from your own play on Round 47): the pill said "Speech service unavailable…", cut off. The game log showed two speech requests and several status checks timing out together. The service was overloaded while its models warmed up. Afterwards a test clip was transcribed in 18 ms. Round 48 now retries the same words once after 2 s and says "Speech is warming up… one moment" meanwhile. If it still fails, the pill says "Can't reach the speech service. Is it running?" in full, then clears after 10 s so you can try again. Compiled with 0 errors; **not yet tried with a real microphone**.
- **Arena:** checked in the Round 46 studio capture. The two fighters wear the guard's and the worker's costumes, so neither looks like Aurelius any more; the old look-alike note is removed.

### Checks
- **Sign up and sign in**, against a separate service with a temporary data folder:
  - New account: 201.
  - Same email again: 409, "An account with this email already exists".
  - Short password: 400.
  - Profile: 200; a progress event: 200.
  - Sign out: 200; the old token is then refused (401).
  - Wrong password: 401.
  - Sign in with the email in different capitals: 200.
- **Accounts in the game itself** (Round 44, real mouse and keyboard, isolated profile, temporary data folder):
  - Create account: the tab changed to the name and the summary opened.
  - Sign out, then a wrong password: "That email and password don't match an account."
  - Right password with Enter: signed in, and the front page said "Welcome back, Sana."
  - After a café visit with an order: 1/4 worlds, 2 conversations, 1-day streak. After the museum it still said 1/4, which is how the museum bug above was found.
- **Café in the game** (Round 44): ordered a cappuccino and a croissant, collected order #564, and the list showed 2 of 5. Two guests walked to the counter and ordered during the visit (game log).
- **Café queue,** in the game log (Round 42): a guest walked 8.9 m to the counter and ordered within 45 s of arrival.
- **Functional suite,** Round 43: 387 checks, 0 failures, 0 overflowing labels. This includes the new checks for the classroom and café activities and for Practice. Round 42 had one failure: the activity header overflowed at the largest text.
- **Live characters suite,** Round 44: passed, 372 checks, 0 failures (local model lumen-qwen3.5-2b-text, Kokoro voices).
- **Functional suite,** Round 45: 387 checks, 1 failure. The new check that walking to a Roman landmark counts toward "Things to do" failed: the market stalls are built a few seconds after the list looked for landmarks. The list now looks again every few seconds.
- **Functional suite,** Round 46: 388 checks, 0 failures, 0 overflowing labels. The landmark check passed (2 landmarks counted after the map walk to the market).
- **Builds:** Rounds 39 to 47 compiled with 0 errors.
- **Backend tests:** 197 passed.

## Night of 28 December: microphone, greetings and CPU (Round 49)

### Why the microphone "did not work"
Two separate causes, both found on this PC:
- **Speech recognition was starved of CPU.** A 3.8 s spoken sentence took 26.5 and 30.8 s to recognise while the game ran, and 2.2 s once it was closed. The game gives up after 20 s, so every attempt failed. Measured with the player's own counters in the café at 1280×720: main thread 21.7 ms per frame, GPU-bound (the main thread waited about 13 to 39 ms for the GPU in profiles of the home and Rome), and the process used 5.9 of 8 cores.
- **The microphone itself delivers silence.** Recorded directly with Windows (winmm), the default microphone gave an RMS level of 0.0000 for 7 s, including while the speakers played a sentence. Windows reports it as not muted, level 100 %, peak 0.0000. The laptop's microphone mute key or a driver privacy switch is the likely cause; it is outside the game. The game still said "Listening".

### Fixes
- **While your words are recognised** the world drops to 15 fps. Recognition waits up to 30 s instead of 20, and a timed-out request is no longer sent again (the backend was recognising the same words twice).
- **Behind another window** the world renders at 15 fps (not in the automated suites).
- **Two Unity job workers** instead of one per core. In the café, CPU use dropped from 5.9 to 4.1 cores at the same 21.7 ms frame.
- **Unity's "HIDInput" thread** spins at a full core on this laptop even when idle (read by thread name: 99.5 %). Switching the gamepad backend to XInput did not change it, so the game now moves that thread to idle priority. It then only uses CPU nothing else needs. Keyboard and mouse were unaffected in play.
- **A silent microphone is now reported:** "Microphone is silent: check its mute key or Windows settings", in red. When sound is heard but no words are found, the pill says "Didn't catch that. Try again, a little closer". Seen in the game (Round 49).
- Switching the microphone off during recognition no longer resends the words.

### Guides speak first
- When the app opens, Adam says: "Hi! I'm Adam, your guide. Here you can walk into a museum, a science classroom, Ancient Rome or a café, and talk with the people you meet. Where shall we go first?"
- Each world's guide greets you on arrival, and the same words open the chat. Later visits get a short "Welcome back…".
  - Maya in the café, Aurelius in Rome, Professor Hassan in the classroom, Omar in the museum.
  - The greeting stays quiet when the voice is muted, an answer is already on its way, an exhibit was asked for on the way in, or you are talking.
- The lines are written in the game, so they need no language model and start at once. All five greetings and the welcome-back lines were heard in play: the game log names each one, and the backend logged the voice requests.

### Better answer
- "What happens inside the Colosseum?" got an invented reply ("games that ended when the crowd grew too loud… people stood on the ground"). The local knowledge now has a checked reference for what happened inside: about 50,000 spectators, gladiator fights, animal hunts and executions, seats by rank, free games. A fact check rejects the invented claims. Asked again in the game: "Inside the Colosseum, crowds of about 50,000 watched gladiator fights, wild-animal hunts and public executions from tiers of seats arranged by social rank…"
- Retrieval check: 46 of 48 held-out and unrelated questions. The 2 misses were already missed before this change.

### Checks
- Backend tests: 197 passed.
- Builds: Round 49 compiled with 0 errors.
- Functional suite, Round 49: 388 checks, 0 failures, 0 overflowing labels.
- Played in Round 49 (real mouse and keyboard, isolated profile, separate service with a temporary data folder):
  - all greetings above;
  - a typed question in Rome, answered and spoken;
  - the silent-microphone message.
- Recognition beside the game in the background (15 fps): 1.2 to 1.9 s for the 3.8 s test sentence.

## Known issues and limits

Seen in testing:
- **Back to the museum by itself.** Once, after "‹ Worlds" from the museum, the game went back into the museum about 3 s after reaching the courtyard, with no input. It did not happen again on a second try; the cause was not found.
- **First voice right after start-up.** In the suites a question arrives seconds after the backend starts, while Kokoro is still loading: the first voice took 12.5 s in Round 35. In normal use the front page covers this time; it is untested with a real visitor.
- The first sound still comes 0.7 to 3.8 s after a complete reply in the game (table above). The GPU is shared with the 3D world; the lower frame rate before the first sound helps but does not remove it. In normal play, sentences are spoken while the reply is still streaming, which this check does not measure.
- The first reply after start-up waits for the voice to finish loading (about 3.8 s in Round 30) instead of using the Windows voice.
- The cold first answer took 17.7 s in Round 27. The backend now loads the model at start; this is **untested in a cold state**, because the model stayed loaded on this PC's Ollama between runs.
- The world behind Settings could not be dimmed: a full-screen veil rendered only inside the drawer, cause not found. Instead the drawer is opaque and opening it closes the chat.
- The specimen cases have no glass: a transparent URP material rendered opaque.
- The Pictures setting is saved between sessions. Test questions that ask for no pictures turn it off, so captures show "off".
- In the functional suite the front-page tabs are captured 0.3 s after a click, during the entrance animation, so buttons look faded in those captures only.
- The classroom exhibit caption on the blackboard is partly hidden by the 3D model in front of it.

Not tested:
- Speaking to the guides with a real microphone. The suites type their questions, and on 28 December the laptop microphone delivered only silence (see above). Recognition itself was tested by sending recorded speech to the service.
- How long recognition takes beside the game in the foreground with the new 15 fps step; it was measured with the game behind another window only.
- How the guide's spoken reaction to practice answers sounds in the game; the backend path and the three-step script are tested.
- "Always" picture mode in the game.
- Other PCs, GPUs and resolutions besides 1024×768, 1600×900 and 1920×1080.
- Long sessions and memory growth.
- Shared materials and caches attached to the scene-resources object can belong to the previous scene during a load; the hair-shell case was fixed, others were not audited.
