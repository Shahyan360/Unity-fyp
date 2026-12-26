# Deployment readiness

- **Checked:** 2026-12-26.
- **Nothing was pushed, deployed or changed on any live service in this pass.** Each step below needs your explicit approval.
- **Paths:** evidence paths are relative to `D:\Lumen-Redesign-20261224\`.

## Where things stand

| Item | State |
|---|---|
| Live site | `odyvia.vercel.app` (Vercel project `embodied-ai`, Root Directory `web`) still serves the old build. `/world/*` and `/api/chat` return 404 there (`baseline/deployed/results.json`). |
| Production branch | `main`. The local copy of `origin/main` is `73302b9`; it was not fetched in this pass. Pushes to other branches create preview deployments only. |
| This work | Branch `odyvia-redesign-20261224`, based on `5554b2a`. All changes are uncommitted in the working tree. |
| Previous work | Branch `lumen-world-class-20261223` (`5554b2a`, pushed earlier) is untouched. A clean path back is `git switch lumen-world-class-20261223`. |

## Release checks

| Check | Result | Evidence |
|---|---|---|
| Production build (Next.js 16.5.3, Turbopack) | Exit 0, 19 routes | `logs/web-build-final7.txt` |
| TypeScript, ESLint | Clean | Run after every change |
| End-to-end, production server | See [06 §2](06-Test-Plan-and-Results.md#2-end-to-end-flow-production-server) | `logs/e2e-prod-final*.txt` |
| Backend tests (desktop runtime) | 179 passed, including the new allowed origin `odyvia.vercel.app` | `logs/backend-pytest-final2.txt` |
| Secrets in source, reports and logs | No matches: 32 changed or new text files, 105 evidence text files | Pattern scan for API keys, private keys, tokens and database URLs with passwords |
| Asset hashes and licences | Recorded | `reports/asset-hashes.tsv`, [08](08-Assets-and-Licences.md) |
| Cache safety | Changed portraits got new file names (`/media/*` is cached as immutable). Guide models use `?v=20261224` (`/guides/*` is cached for 7 days). | `web/next.config.ts`, `web/src/lib/guide-assets.ts` |

## Environment the deployment needs

Variable names only; no values belong in the repository.

| Purpose | Variables | Notes |
|---|---|---|
| Live AI (hosted) | None on Vercel: the deployment's OIDC token authorises AI Gateway | If the Gateway refuses OIDC, add `AI_GATEWAY_API_KEY`, or enable AI Gateway on the team |
| Live AI (any OpenAI-compatible server instead) | `LLM_BASE_URL`, `LLM_API_KEY`, optional `LLM_MODELS` | `LLM_MODELS` replaces the default list `google/gemma-4-31b-it,openai/gpt-oss-120b` |
| Accounts | `DATABASE_URL` (or `POSTGRES_URL` / `NEON_DATABASE_URL`), `AUTH_SECRET` | Neon was connected earlier. Without a database, accounts are disabled; the worlds still work. |
| Site address | Optional `NEXT_PUBLIC_SITE_URL` | Defaults to `https://odyvia.vercel.app` for link previews |

## Steps to release

Each step needs your approval.

1. **Review and commit** on `odyvia-redesign-20261224`. The diff is large (25 tracked files changed, +1,789 / −662 lines, plus new files), but it is grouped as shown in [04](04-Implementation-Log.md).
2. **Push the branch** to GitHub. Vercel builds a preview deployment with a hashed URL. This is visible to anyone with the link, because Vercel Authentication is off on this project.
3. **Check the preview:**
   - `GET /api/health` returns 200.
   - `GET /api/chat` returns `ok: true`.
   - A question in Rome streams an answer from the hosted model. *This has never been tested against the real Gateway.*
   - The five worlds load.
   - The portal offers "Continue in …".
4. **Promote to production.** Merge into `main`, or promote the preview in the Vercel dashboard. Merging into `main` has never been authorised.
5. **Check production** with the same list. Then hard-refresh once to confirm the new portraits and guides, not cached ones.

## Rollback

- **Site:** Vercel's Instant Rollback to the previous production deployment.
- **Code:** both branches are kept, and nothing was deleted or force-pushed.

## Risks

| Risk | Likelihood | Mitigation |
|---|---|---|
| AI Gateway refuses OIDC or has no credit | Medium | The fallback chain still answers from verified notes, and the interface says so (tested). Add `AI_GATEWAY_API_KEY` if needed. |
| Streaming answers hit the function time limit on Hobby | Low | Answers are short. Check in the preview. |
| Studio voices (88 MB) come from a third-party CDN (Hugging Face) | Low | They load only on request or on fast desktop links. The browser's own speech is the fallback. |
| Visitors on machines without graphics acceleration see slow world start-up (about 14 s or more here) | Known | Adaptive quality; the portal keeps Kai's portrait there. See [05](05-Issues.md) O4 and [07](07-Performance.md). |
| Unity desktop client | Not releasable from this machine | No fresh Windows build: the editor licence is blocked (exit 198). The `/download` page links to the existing GitHub releases. |
