# Lumen Web

The website and browser edition of **Lumen**, an embodied AI learning experience (FYP-F25-35), served at **odyvia.vercel.app**.

Visitors arrive at a portal and step into one of five explorable 3D worlds: the Courtyard hub, Ancient Rome, the Museum, the Classroom and the Café. Each has its own AI guide, who can be asked questions by text or voice. Nothing has to be installed or downloaded first.

## How answers are generated

The world screen starts with **Live AI** and lets the visitor switch engines in Settings:

| Engine | When | What it uses |
| --- | --- | --- |
| **Live AI** (default) | On the deployed site | `/api/chat` streams from Gemma 4 (`gemma-4-26b-a4b-it`) through Google's Gemini API, using the `GEMINI_API_KEY` secret. Gemma has no paid tier there, so it is free of charge and can't be billed. Busy answers are retried for up to 10 s; after that, or when the free quota is used up, the guide answers from Knowledge mode for that question and says so. |
| **Desktop runtime** | The Lumen backend is running on the same computer (`http://127.0.0.1:5000`) | Qwen 3.5 2B through Ollama, Kokoro neural voices, Whisper speech recognition. Fully local. |
| **On-device browser AI** | Chrome or Edge with WebGPU, when the visitor opts in | Qwen 3.5 (2B or 0.8B) via WebLLM, downloaded once and cached |
| **Knowledge mode** | When nothing else answers | The verified knowledge notes the desktop backend uses (`src/data/knowledge.json`). The interface says when it is answering from these notes. |

By default the desktop runtime accepts requests from `https://odyvia.vercel.app`, `https://lumen-embodied-ai.vercel.app` and any `localhost` origin. Add more with the `LUMEN_WEB_ORIGINS` environment variable (comma-separated) before starting the backend; setting it replaces the defaults.

### Voices

- **Studio voices** (Kokoro, about 88 MB) load only when the visitor turns them on, or 1.5 s after a world is live on a fast desktop connection.
- They are skipped on phones, with data saver on, on slow links and below 4 GB of device memory.
- Otherwise the browser's own speech is used.

## The world screen

- **Talk and Walk modes.** Walk with W/A/S/D or the arrow keys, drag to look, or tap to walk. When you look at a landmark, press E to ask about it.
- **Journal.** Discoveries and the guide's takeaways. It also holds:
  - a **postcard** made on the device (1080 × 1350, with Share, Download and Copy link);
  - a three-question **quiz**.
- **Settings.** Answer engine, voice, text size, reduced motion and high contrast. The browser remembers them.
- **Keyboard.** T talk or walk, / type, M microphone, J journal, ? help, Esc close.
- **Adaptive quality.** Phones, small CPUs and machines without graphics acceleration start lighter, and slow frames step quality down. On software rendering the decorative guide close-ups keep their studio portrait.
- **Test hooks.** `?quality=0..3` pins the quality step, and `?qa=1` exposes a test hook (`window.__lumenWorld`).

## Accounts

- Email and password sign-up and sign-in, hashed with bcrypt. Sessions are HTTP-only, signed JWT cookies.
- Changing the password or choosing "Sign out of all devices" revokes every session.
- Progress (worlds visited, conversations, discoveries, day streak) is saved per account.
- Storage is **Postgres** when `DATABASE_URL` (or `POSTGRES_URL` / `NEON_DATABASE_URL`) is set. In local development without one, accounts are kept in `web/.data/accounts.json`.

## Develop

```bash
cd web
npm install
npm run dev            # http://localhost:3000 (Turbopack)
npm run build && npm start
npm run lint
npm run sync-knowledge # after editing embodied-ai-backend/data/knowledge/*.txt
```

Requires Node.js 20.9 or later.

Locally, Live AI needs one of these:

- `GEMINI_API_KEY`, a free Google AI Studio key (the default; `GEMINI_MODELS` changes the Gemma models);
- `LLM_BASE_URL` and `LLM_API_KEY` for any OpenAI-compatible server, with an optional `LLM_MODELS` list. These are tried after Gemma;
- `AI_GATEWAY_API_KEY` for Vercel AI Gateway, which needs a payment method on the Vercel team.

Without any of them, the world falls back to Knowledge mode. Keep `GEMINI_MODELS` to Gemma models: Gemini models have a paid tier and would be billed if billing were turned on for the Google project.

## Deploy on Vercel

1. Import the GitHub repository in Vercel and set **Root Directory** to `web`. The framework is detected as Next.js.
2. **Live AI (free):** create an API key in Google AI Studio, and add it to the Vercel project as a sensitive variable `GEMINI_API_KEY` for Production and Preview. Gemma 4 on the Gemini API is free of charge. On the free tier Google may use the prompts to improve its products, which the privacy page tells visitors. Without a Gemini key, the site falls back to Vercel AI Gateway through the deployment's OIDC token. The Gateway needs a payment method on the team, even for its free monthly credit.
3. **Accounts:** add a Postgres database. In the project's **Storage** tab, add **Neon**, which sets `DATABASE_URL`, or paste any Postgres connection string. Tables are created automatically on first use.
4. Add `AUTH_SECRET`, a long random string such as the output of `openssl rand -hex 32`.
5. Optionally set `NEXT_PUBLIC_SITE_URL`. It defaults to `https://odyvia.vercel.app` for social previews.
6. Deploy, then check:
   - `GET /api/health` reports `"accounts": "postgres"` when the database is connected.
   - `GET /api/chat` reports `"ok": true` when Live AI is configured and its key is accepted. For Gemini, this reads the model's description, which uses no generation quota. When a key is refused, `reason` says why, for example `API_KEY_INVALID`. A refusal is re-checked every 5 minutes per server instance, so Live AI comes back on by itself once the key is fixed.

Without a database the site still renders, and the account pages explain that sign-up is being set up. It never silently loses accounts.

`/media/*` is cached as immutable, and `/guides/*` for 7 days. Give a changed image a new file name, and bump the `?v=` in `src/lib/guide-assets.ts` when a guide model changes.

## Structure

```
src/app/                    routes: portal (/), /world/[slug], login, signup, /app (dashboard, settings), about, download, privacy, api/*
src/components/portal/      the portal with Kai and the world arches
src/components/world/       world screen, three.js scene (world-scene.ts), Rome set pieces, sheets (journal, settings, help)
src/components/guide/       live 3D guides (avatar-scene.ts) with the studio-portrait fallback
src/lib/engine/             Live AI, desktop client, WebLLM worker, knowledge retrieval, voice in/out (Kokoro, browser speech)
src/lib/worlds3d.ts         per-world cameras, walls, floors, exhibits and views
src/lib/content.ts          worlds, guides, voices and suggestions shared with the desktop app
src/lib/journal.ts, quiz.ts, postcard.ts, prefs.ts, intent.ts, gpu.ts
src/lib/auth.ts, db.ts      sessions, password rules, rate limiting, Postgres/file stores
```

## Tests and evidence

The latest design, test, performance and deployment documents are in [`Docs/Redesign-2026-12-24`](../Docs/Redesign-2026-12-24/README.md).
