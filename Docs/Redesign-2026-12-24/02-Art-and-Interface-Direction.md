# Art and interface direction

This describes the final build of branch `odyvia-redesign-20261224`, checked from 2026-12-24 to 2026-12-26. Evidence paths are relative to `D:\Lumen-Redesign-20261224\` unless they start with `web/`.

## Direction

**An evening museum you can step into.** The 3D world fills the screen. The interface is a quiet dark layer over it. Each world has one warm accent colour.

The redesign follows five principles:

1. **The world comes first.** There are only two kinds of surface:
   - HUD chips that float over the world.
   - Panels that hold reading.

   The guide is framed in the part of the screen the panels leave free. The camera uses the panels' top, right and bottom insets, so the guide is never behind a panel.
2. **One accent per world.** The accent colours the kicker labels, the focus ring, the active chip, the discovery dots, the portal rim and the postcard. Nothing else is coloured.
3. **Reading comfort beats glass effects.**
   - Reading panels are close to opaque, and sheets are fully opaque.
   - Larger text, reduced motion and high contrast are one tap away in Settings, and the browser remembers them.
4. **Motion explains.**
   - The camera flies between views, and the talk shot drifts slightly. Sheets fade in over 0.2 s and slide up on a spring.
   - The "Reduced" setting stops the drift and the flights, and shortens interface transitions to almost nothing.
5. **Guides are dressed for their world.** The Roman guides wear tunics. The café companion wears casual clothes instead of a chef's uniform.

## Tokens

These are defined in `web/src/app/globals.css` (`@theme inline`) and used through Tailwind.

### Colour

Contrast ratios were computed with the WCAG 2.x relative-luminance formula. The panel colour is `#111218`, the top of the panel and sheet gradient.

| Token | Value | Use | Contrast |
|---|---|---|---|
| `ink` | `#07090c` | Page background | — |
| `ink-2` | `#0c1016` | Secondary background | — |
| `paper` | `#ede8de` | Main text | 16.3 : 1 on ink; 15.3 : 1 on panel |
| `paper/70` | `#ede8de` at 70 % | Secondary text | 7.9 : 1 on panel |
| `paper/55` | `#ede8de` at 55 % | Captions and hints | 5.3 : 1 on panel |
| `mute` | `#9aa3ad` | Muted labels | 7.8 : 1 on ink |
| `line` | white at 9 % | Hairlines and borders | — |
| `glow` | `#f2c26b` | Brand and hub accent | 11.3 : 1 on panel |
| `rome` | `#f2a65a` | Ancient Rome accent | 9.2 : 1 on panel |
| `museum` | `#c3a6f5` | Museum accent | 9.0 : 1 on panel |
| `science` | `#7cb8f2` | Classroom accent | 8.9 : 1 on panel |
| `cafe` | `#6fd3a0` | Café accent | 10.2 : 1 on panel |
| Selected chip | ink on paper | Segmented control, primary buttons | 16.3 : 1 |

Every pair above passes WCAG 2.2 AA (4.5 : 1 for body text), and all but `paper/55` pass AAA (7 : 1).

HUD chips are translucent over the 3D scene, so their real contrast depends on what is behind them. High-contrast mode makes them solid (`rgb(8 9 12 / 0.97)`) with a stronger border.

### Type

| Role | Face | Notes |
|---|---|---|
| Interface and body | Inter (variable, `next/font`) | `--font-inter` |
| Display: world names, sheet titles, the portal headline | Fraunces (variable, optical sizing) | `.display`, −0.02 em tracking |
| Kicker labels | Inter 11 px, semibold, uppercase, 0.22 em tracking | Shown in the world accent |
| Conversation text | 15 px, 17 px or 19 px | The Standard, Large and Largest settings (`--chat-text`) |
| Postcard | Fraunces and Inter, drawn on canvas at 1080 × 1350 | `lib/postcard.ts` |

### Surfaces

| Class | Background | Blur | Used for |
|---|---|---|---|
| `.hud` | `rgb(12 13 18 / 0.62)`, 12 % white border | 16 px | Header chips, the mode switch, the gaze chip, landmark markers |
| `.panel` | Gradient from `rgb(17 18 24 / 0.84)` to `rgb(10 11 15 / 0.9)` | 22 px | Conversation panel |
| `.panel.sheet` | Opaque gradient from `rgb(17 18 24)` to `rgb(10 11 15)` | — | Journal, Postcard, Quiz, Settings, Help |
| `.glass` | White at 6.5 % fading to 2.5 % | 18 px | Portal cards, engine chooser |
| High contrast | `rgb(8 9 12 / 0.97)`, 35 % white border | none | Applies to all of the above |

### Shape, focus and targets

- **Radii:** panels and sheets 28 px (`1.75rem`). Chips and buttons are full pills. Journal cards are 16 px.
- **Focus:** a 2 px outline in the world accent with a 3 px offset (`:focus-visible`). Sheets trap focus, close on Esc and return focus to where it was.
- **Targets:** most controls are 40–44 px (`min-h-10`, `size-11`). The smallest is 24 px (the mobile "Controls" link), which meets WCAG 2.2 SC 2.5.8 (Target Size, Minimum). The mobile e2e check reports no target under 24 px.

### Motion

| Element | Value | Under "Reduced" |
|---|---|---|
| Sheet | Fades in over 0.2 s; panel springs up (damping 32, stiffness 340) | Fades only, with no slide (Motion's `reducedMotion`) |
| Talk camera | Slow drift, a few centimetres | Off |
| View changes | Camera flight | Cut (1 ms) |
| Guide idle (breathing, sway, gaze) | Full | 30 % |
| Spinning models, portal shaders | Running | Slowed; portal shaders paused |
| Loading still | Ken Burns, 32 s | Off |
| Portal | Swirl, rim and drifting motes | Off |

"Match device" follows `prefers-reduced-motion`.

## Screens

| Screen | What it holds | Reference (final build) |
|---|---|---|
| Portal (`/`) | Kai at centre, four arched world portals, "Talk to Kai" and "Continue in …" | `screenshots/e2e-prod-final3/15-portal.png`, `screenshots/skeleton-share/portal-gpu-2.png` |
| World, talk mode | Header (Worlds, world name, Talk/Walk switch, Live AI, journal count, settings, save), the guide framed left, the conversation panel right, suggestion chips, input with microphone | `screenshots/skeleton-share/rome-talk-ui.png`, `rome-lucius-talk.png` |
| World, walk mode | Landmark markers, the gaze chip ("Looking at … — E to ask"), a collapsed conversation panel | `screenshots/e2e-prod-final3/09-walk-spawn.png`, `screenshots/labels/museum-entrance.png` |
| Journal | Progress bar, one card per landmark with the guide's takeaway, "Make a postcard", "Quick check" | `screenshots/sheets-legibility/journal-over-large-chat.png` |
| Postcard | A 1080 × 1350 image made on the device, with Share, Download and Copy link | `screenshots/e2e-prod-final3/04-postcard.png` |
| Quiz | Three questions with feedback and a score | `screenshots/e2e-prod-final3/05-quiz.png` |
| Settings | Answers (engine), Voice, Reading and comfort | `screenshots/sheets-legibility/settings-over-large-chat.png` |
| Help | Controls and keyboard shortcuts | `screenshots/e2e-prod-final3/08-help.png` |
| Engine chooser | Live AI, desktop runtime, on-device AI, offline knowledge | `screenshots/sheets-legibility/engine-panel.png` |
| Phone (390 × 844) | Header, world, the conversation as a bottom panel, one scrolling chip row | `screenshots/e2e-prod-final3/17-mobile-rome.png`, `18-mobile-answer.png` |

## Guides

| Guide | World | Look | Changed in this pass |
|---|---|---|---|
| Kai | Hub (courtyard) | T-shirt and jeans; a friendly, modern discovery companion | No |
| Orion | Museum | Leather jacket over a bright T-shirt | No |
| Professor Theo | Classroom | Grey jacket over a shirt | No |
| Aurelius | Ancient Rome | Linen tunic, woven skirt to the ankle, leather belt, and a terracotta sash tucked into the belt at the front and back | Rebuilt. Before, he wore a modern shirt and khakis. |
| Lucius | Ancient Rome | Madder-red tunic to the knee, belt, a straight leather baldric tucked into the belt, wool leg wraps, dark leather boots | Rebuilt. Before, he wore the same tunic over modern trousers and trainers, with a wavy strap. |
| Maya | Café | New base avatar with a casual top | Replaced. Before, she wore chef's whites and a toque, which read as café staff, not a companion to practise with. |

Two notes on the guides:

- **Hats:** no guide wears a hat in the final build. The fitted accessories are the Roman belts, sash and baldric. They were checked from the front and the back, with close-ups of the belt line (`characters/out2/romans-front-back-v7.jpg`, `aurelius-belt-zoom-v7.jpg`, `lucius-belt-zoom-v7.jpg`).
- **Remaining character fault:** a small notch where Aurelius's sash meets his shirt collar. It is visible in the bust portrait and listed in [05-Issues](05-Issues.md).
- **Without graphics acceleration:** the portal and the world's loading stand-in keep the guide's studio portrait instead of the live close-up. In these half-body stages the portrait fades out at the chest, so it never ends in a hard edge behind the caption and buttons (`screenshots/software-portrait/portal-sw.png`). With a GPU, Kai is live (`portal-gpu.png`).

## Worlds

- **Ancient Rome** (procedural, `set-pieces.ts`):
  - An amphitheatre with a 40-bay, three-storey arcade, a corridor wall and an inner cavea.
  - A seated crowd that cheers.
  - An interpretive gladiator bout, labelled as staged and not a recreation of a known fight.
  - A 21-arch aqueduct and the Forum's market stalls.
  - Two guides.
- **Museum:** a courtyard of plinths and replicas with eight labelled exhibits.
- **Classroom:** desks, a board and a large atom model; eight models to ask about.
- **Café:** a counter, shelves and seating; a practice-ordering scenario.
- **Hub (the courtyard):** a portal arch and the four destinations.
- **Landmark labels:**
  - In walk mode, labels never overlap each other or the header. The gazed label, then the nearest, keeps its place; the others step aside or wait.
  - Measured in 10 viewpoints across four worlds: 0 overlapping pairs (`screenshots/labels/label-overlap.json`).
  - Labels are not yet hidden by walls: see [05-Issues](05-Issues.md).
- **Unity desktop client:**
  - The Earth preview's green "continent" sphere is replaced by land patches on the globe.
  - The classroom board's chroma-key green becomes slate.
  - Both changes compile but were not seen in Unity, because the editor licence is blocked.
  - All four non-atlas characters used in Unity labels (→, −, │, ●) exist in the font that TextMeshPro's dynamic fallback draws from. This was checked statically, not on screen.

## Before and after

All "before" images come from the baseline commit `5554b2a`. "After" images come from the final build.

| What | Before | After |
|---|---|---|
| All five worlds, same viewport, same GPU, both production builds | Left column of `reports/before-after-worlds.jpg` | Right column of the same sheet |
| Portal, deployed site (old build) | `baseline/deployed/desktop_.png` | `screenshots/e2e-prod-final3/15-portal.png` |
| Phone | `baseline/deployed/mobile_world_hub.png` | `screenshots/e2e-prod-final3/17-mobile-rome.png` |
| Roman guides | `characters/out/romans-full.png` (first rebuild; earlier faults visible) | `characters/out2/romans-front-back-v7.jpg` |
| Roman portraits | Left of each pair in `characters/out2/portraits-old-new.jpg` | Right of each pair |
| Unity Earth preview | `baseline/earth-0.png` … `earth-3.png` | Not rendered: Unity licence unavailable |
| Unity classroom board | `baseline/green-board-crop.png` | Not rendered: Unity licence unavailable |

What the world comparison shows:

- **Framing.**
  - Before: the guide stood in the middle of the screen, partly under a see-through chat panel, and a floating "Look closer" box sat over the scene.
  - After: the guide is framed left of a solid panel, and the landmark list lives in the header's journal count.
- **Modes.** Before, a single "Walk around" button. After, a Talk/Walk switch that says which guide you are talking to.
- **Clothing.** The two Rome guides and Maya now dress for their worlds.
- **Scene.** The museum and courtyard scenes show their exhibits and architecture instead of a dimmed background.
