# Lumen Web

The website and browser edition of **Lumen**, an embodied AI learning experience (FYP-F25-35).
Visitors create an account, pick a world (Ancient Rome, the Museum, the Classroom or the Café)
and talk to its AI guide by text or voice. Answers are generated **on the visitor's own device**.
There are no cloud AI calls and no API keys.

## How answers are generated

The world screen picks the best engine available and lets the visitor switch:

| Engine | When | What it uses |
| --- | --- | --- |
| **Desktop runtime** | The Lumen backend is running on the same computer (`http://127.0.0.1:5000`) | Qwen 3.5 2B through Ollama, Kokoro neural voices, Whisper speech recognition |
| **On-device browser AI** | Chrome or Edge with WebGPU | Qwen 3.5 (2B or 0.8B) via WebLLM, downloaded once and cached; the browser's own speech voices |
| **Knowledge mode** | Everywhere else | The same verified knowledge notes the desktop backend uses (`src/data/knowledge.json`) |

The desktop runtime allows requests from `https://lumen-embodied-ai.vercel.app` and any
`localhost` origin. Add more with the `LUMEN_WEB_ORIGINS` environment variable
(comma-separated) before starting the backend.

## Accounts

- Email and password sign-up and sign-in, hashed with bcrypt; sessions are HTTP-only, signed JWT cookies.
- Changing the password or choosing "Sign out of all devices" revokes every session.
- Progress (worlds visited, conversations, discoveries, day streak) is saved per account.
- Storage is **Postgres** when `DATABASE_URL` (or `POSTGRES_URL` / `NEON_DATABASE_URL`) is set.
  In local development without one, accounts are kept in `web/.data/accounts.json`.

## Develop

```bash
cd web
npm install
npm run dev            # http://localhost:3000
npm run build && npm start
npm run lint
npm run sync-knowledge # after editing embodied-ai-backend/data/knowledge/*.txt
```

Requires Node.js 20.9 or later.

## Deploy on Vercel

1. Import the GitHub repository in Vercel and set **Root Directory** to `web`. The framework is detected as Next.js.
2. Add a Postgres database. In the project's **Storage** tab, add **Neon**, which sets `DATABASE_URL`, or paste any Postgres connection string.
   Tables are created automatically on first use.
3. Add `AUTH_SECRET`, a long random string such as the output of `openssl rand -hex 32`.
4. Optionally set `NEXT_PUBLIC_SITE_URL` to the production URL so social previews point there.
5. Deploy. `GET /api/health` reports `"accounts": "postgres"` when the database is connected.

Without a database the site still renders, and the account pages explain that sign-up is being set up.
It never silently loses accounts.

## Structure

```
src/app/                 routes: landing, login, signup, /app (dashboard, world, settings), download, privacy, api/*
src/components/          landing, auth, app shell, world experience (chat, voice, engine panel)
src/lib/auth.ts, db.ts   sessions, password rules, rate limiting, Postgres/file stores
src/lib/engine/          desktop client, WebLLM worker, knowledge retrieval, voice in/out
src/lib/content.ts       worlds, guides, voices and suggestions shared with the desktop app
```
