# Deployment

- **Released:** 2026-12-26, at your request ("commit and push it, then deploy to production").
- **Paths:** evidence paths are relative to `D:\Lumen-Redesign-20261224\`.

## Where things stand

| Item | State |
|---|---|
| Live site | `odyvia.vercel.app` (Vercel project `embodied-ai`, Root Directory `web`) serves commit `1902fdf`. The site works in Knowledge mode; **Live AI is refused** until the Vercel team has a payment method (05, O13). |
| Production branch | `main`, fast-forwarded from `73302b9` to `1902fdf`. No force-push. |
| This work | Branch `odyvia-redesign-20261224`, pushed and identical to `main`. |
| Previous work | Branch `lumen-world-class-20261223` (`5554b2a`, GitHub's default branch) is untouched. |

### Commits released

| Commit | Contents |
|---|---|
| `a7c5c72` | Unity: Earth preview without the green sphere; slate-tinted classroom board (compiled, not rendered) |
| `341a7ab` | Desktop runtime: allows the `odyvia.vercel.app` origin |
| `15bde44` | Web: redesigned world experience, rebuilt guides, faster first visit |
| `82f0cc4` | Docs: these reports and the updated READMEs |
| `c4d990b` | Live AI: says why the hosted models refused, without secrets |
| `1902fdf` | Live AI refusals start visitors in Knowledge mode; Knowledge mode answers more questions |

## Release checks

| Check | Result | Evidence |
|---|---|---|
| Production build (Next.js 16.5.3, Turbopack) | Exit 0, 19 routes | `logs/web-build-final10.txt` |
| TypeScript, ESLint | Clean | Run after every change |
| End-to-end, production server | 22/22 on the deployed build; see [06 §2](06-Test-Plan-and-Results.md#2-end-to-end-flow-production-server) | `logs/e2e-local-final6.txt` |
| Live site | Pages, health, Live AI status, five worlds in a browser, accounts API; see [06 §2, "Live site after deployment"](06-Test-Plan-and-Results.md#live-site-after-deployment-odyviavercelapp-2026-12-26) | `logs/prod-smoke-final.txt`, `logs/prod-knowledge.txt`, `logs/prod-accounts-roundtrip.txt` |
| Backend tests (desktop runtime) | 179 passed, including the new allowed origin `odyvia.vercel.app` | `logs/backend-pytest-final2.txt` |
| Secrets in source, reports and logs | No matches: 32 changed or new text files, 105 evidence text files | Pattern scan for API keys, private keys, tokens and database URLs with passwords |
| Asset hashes and licences | Recorded | `reports/asset-hashes.tsv`, [08](08-Assets-and-Licences.md) |
| Cache safety | Changed portraits got new file names (`/media/*` is cached as immutable). Guide models use `?v=20261224` (`/guides/*` is cached for 7 days). | `web/next.config.ts`, `web/src/lib/guide-assets.ts` |

## Environment the deployment needs

Variable names only; no values belong in the repository.

| Purpose | Variables | Notes |
|---|---|---|
| Live AI (hosted) | None on Vercel: the deployment's OIDC token authorises AI Gateway | OIDC is accepted, but the Gateway refuses with `customer_verification_required` until the team adds a payment method (O13) |
| Live AI (any OpenAI-compatible server instead) | `LLM_BASE_URL`, `LLM_API_KEY`, optional `LLM_MODELS` | `LLM_MODELS` replaces the default list `google/gemma-4-31b-it,openai/gpt-oss-120b` |
| Accounts | `DATABASE_URL` (or `POSTGRES_URL` / `NEON_DATABASE_URL`), `AUTH_SECRET` | Neon was connected earlier. Without a database, accounts are disabled; the worlds still work. |
| Site address | Optional `NEXT_PUBLIC_SITE_URL` | Defaults to `https://odyvia.vercel.app` for link previews |

## What was done

1. Committed in reviewable groups (the table above). Secret scan of every diff: no matches.
2. Pushed the branch, and fast-forwarded `main` to it in three pushes (`82f0cc4`, `c4d990b`, `1902fdf`). Vercel built a production deployment from `main` each time.
3. After `c4d990b` went live, the first real call to the Gateway showed the refusal (403 `customer_verification_required` for both models). `1902fdf` makes the site handle this properly: visitors start in Knowledge mode instead of failing over on every question.
4. Checked production after `1902fdf`; the results are in [06](06-Test-Plan-and-Results.md#live-site-after-deployment-odyviavercelapp-2026-12-26).

## To turn Live AI on

This is your decision, because it involves payment:

- **Vercel AI Gateway (current setup).** Add a payment method for the team in Vercel. The Gateway's free credit is $5 a month, and auto top-up is off unless you turn it on. The free credit covers only free-tier models; Gemma 4 31B and gpt-oss-120b are not listed as free tier, so purchased credits may also be needed. Sources: Vercel's AI Gateway FAQ (https://vercel.com/docs/ai-gateway/faq) and pricing (https://vercel.com/docs/ai-gateway/pricing).
- **Or another OpenAI-compatible provider.** Set `LLM_BASE_URL`, `LLM_API_KEY` and `LLM_MODELS` in the Vercel project, then redeploy.

Nothing needs redeploying for the Gateway route. Each server instance re-checks within 5 minutes, and Live AI then comes back on by itself. To check, open `https://odyvia.vercel.app/api/chat`; it should say `"ok":true`.

## Rollback

- **Site:** Vercel's Instant Rollback to an earlier production deployment (from the project's Deployments page).
- **Code:** every branch is kept, and nothing was deleted or force-pushed. `main` before this release was `73302b9`.

## Risks

| Risk | Likelihood | Mitigation |
|---|---|---|
| Live AI stays refused | Certain until a payment method is added | Knowledge mode answers from verified notes, and the interface says Live AI isn't reachable (tested on the live site). |
| Streaming answers hit the function time limit on Hobby | Low | Answers are short. Not yet seen against the real Gateway. |
| Studio voices (88 MB) come from a third-party CDN (Hugging Face) | Low | They load only on request or on fast desktop links. The browser's own speech is the fallback. |
| Visitors on machines without graphics acceleration see slow world start-up (about 14 s or more here) | Known | Adaptive quality; the portal keeps Kai's portrait there. See [05](05-Issues.md) O4 and [07](07-Performance.md). |
| Unity desktop client | Not releasable from this machine | No fresh Windows build: the editor licence is blocked (exit 198). The `/download` page links to the existing GitHub releases. |
