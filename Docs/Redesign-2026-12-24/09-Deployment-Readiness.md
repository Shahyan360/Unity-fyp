# Deployment

- **Released:** 2026-12-26, at your request ("commit and push it, then deploy to production"). Live AI was moved to a free provider on 2026-12-27, at your request ("look at ways we can do this for free and do that … it should not cost me anything").
- **Paths:** evidence paths are relative to `D:\Lumen-Redesign-20261224\`.

## Where things stand

| Item | State |
|---|---|
| Live site | `odyvia.vercel.app` (Vercel project `embodied-ai`, Root Directory `web`) serves commit `2b986a2`. **Live AI works, free of charge:** Gemma 4 through Google's Gemini API. When Google's free capacity is busy, a question falls back to verified notes. |
| Production branch | `main`, fast-forwarded from `73302b9`. No force-push. |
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
| `a3b5564` | Docs: the release record and the Live AI refusal |
| `c1a7b34` | Live AI: Gemma 4 on Google's free Gemini API, with retries while it is busy |
| `2b986a2` | Live AI: follow-up questions and single-subject questions now carry their verified notes |

## Release checks

| Check | Result | Evidence |
|---|---|---|
| Production build (Next.js 16.5.3, Turbopack) | Exit 0, 19 routes | `logs/web-build-final10.txt` |
| TypeScript, ESLint | Clean | Run after every change |
| End-to-end, production server | 22/22 on the deployed build; see [06 §2](06-Test-Plan-and-Results.md#2-end-to-end-flow-production-server) | `logs/e2e-local-final6.txt` |
| Live site | Pages, health, five worlds in a browser, accounts API; then Live AI answering in all five worlds; see [06 §2, "Live site after deployment"](06-Test-Plan-and-Results.md#live-site-after-deployment-odyviavercelapp-2026-12-26) | `logs/prod-smoke-final.txt`, `logs/prod-knowledge.txt`, `logs/prod-accounts-roundtrip.txt`, `logs/prod-gemini-batch*.txt`, `logs/prod-live*.txt` |
| Backend tests (desktop runtime) | 179 passed, including the new allowed origin `odyvia.vercel.app` | `logs/backend-pytest-final2.txt` |
| Secrets in source, reports and logs | No matches: 32 changed or new text files, 105 evidence text files | Pattern scan for API keys, private keys, tokens and database URLs with passwords |
| Asset hashes and licences | Recorded | `reports/asset-hashes.tsv`, [08](08-Assets-and-Licences.md) |
| Cache safety | Changed portraits got new file names (`/media/*` is cached as immutable). Guide models use `?v=20261224` (`/guides/*` is cached for 7 days). | `web/next.config.ts`, `web/src/lib/guide-assets.ts` |

## Environment the deployment needs

Variable names only; no values belong in the repository.

| Purpose | Variables | Notes |
|---|---|---|
| Live AI (default, free) | `GEMINI_API_KEY`, optional `GEMINI_MODELS` | **Set on 2026-12-27** as a Secret for Production and Preview. It holds your Google AI Studio key. The default model is `gemma-4-26b-a4b-it`; `GEMINI_MODELS` can add `gemma-4-31b-it`, which is slow when busy. Use only Gemma models here: Gemma has no paid tier, while Gemini models would be billed if billing were ever turned on for the Google project. |
| Live AI (optional extra hosts, tried after Gemma) | `LLM_BASE_URL`, `LLM_API_KEY`, optional `LLM_MODELS`; or `AI_GATEWAY_API_KEY` | Not set. With a Gemini key, Vercel AI Gateway is no longer called unless configured, so it costs nothing and adds no delay. |
| Accounts | `DATABASE_URL` (or `POSTGRES_URL` / `NEON_DATABASE_URL`), `AUTH_SECRET` | Neon was connected earlier. Without a database, accounts are disabled; the worlds still work. |
| Site address | Optional `NEXT_PUBLIC_SITE_URL` | Defaults to `https://odyvia.vercel.app` for link previews |

## What was done

1. Committed in reviewable groups (the table above). Secret scan of every diff: no matches.
2. Pushed the branch, and fast-forwarded `main` to it in three pushes (`82f0cc4`, `c4d990b`, `1902fdf`). Vercel built a production deployment from `main` each time.
3. After `c4d990b` went live, the first real call to the Gateway showed the refusal (403 `customer_verification_required` for both models). `1902fdf` makes the site handle this properly: visitors start in Knowledge mode instead of failing over on every question.
4. Checked production after `1902fdf`; the results are in [06](06-Test-Plan-and-Results.md#live-site-after-deployment-odyviavercelapp-2026-12-26).
5. **2026-12-27, Live AI for free.** You chose not to add a payment method to Vercel. The steps:
   - **Provider.** Gemma 4 through Google's Gemini API, using the AI Studio key already on this PC.
   - **Vercel access.** You approved a one-time Vercel CLI device login, so the key could be stored as a Secret (`GEMINI_API_KEY`). It never appears in the code, the docs or the logs.
   - **Deploys.** `c1a7b34` switched the provider; `2b986a2` improved the notes each question carries.
   - **Checks.** Production was re-checked; results are in [06](06-Test-Plan-and-Results.md#live-site-after-deployment-odyviavercelapp-2026-12-26).

## Live AI: why it costs nothing

- **Gemma can't be billed.** Google's Gemini API pricing lists Gemma 4 as "Free of charge" on the free tier and "Not available" on the paid tier (https://ai.google.dev/gemini-api/docs/pricing, read 2026-12-27). There is no paid tier to fall into, even if billing were turned on for the Google project.
- **Limits fail, they don't bill.** When the free quota for the day or minute is used up, Google refuses the request (429) instead of billing it, and the guide answers from verified notes.
- **Vercel isn't involved.** The site no longer calls Vercel AI Gateway, so the Vercel payment method is no longer needed.
- **Data use.** On the free tier Google may use what is sent to improve its products, and people may review it. The privacy page says so, and asks visitors not to type personal information.
- **Busy periods.** On 2026-12-27 the free Gemma model was often overloaded: single calls got through 6 of 18 times. The site retries every 0.6 s for up to 10 s; in testing, that got 9 of 10 questions through. A question that still fails gets verified notes, and the guide says so.
- **The key.** It is your Google AI Studio key. To replace it, create a new key in AI Studio, then update `GEMINI_API_KEY` in Vercel (Settings → Environment Variables) and redeploy.

### Vercel access from this PC

The Vercel CLI on this PC is now signed in as `khalidshahyan0-1999`, and the folder `web/` is linked to the project. The link is in `web/.vercel/`, which git ignores. To remove the access, sign out with `npx vercel logout`, or revoke it in Vercel under Account Settings → Tokens. Vercel also recommends turning on two-factor authentication for the account: https://vercel.com/account/settings/authentication.

## Rollback

- **Site:** Vercel's Instant Rollback to an earlier production deployment (from the project's Deployments page).
- **Code:** every branch is kept, and nothing was deleted or force-pushed. `main` before this release was `73302b9`.

## Risks

| Risk | Likelihood | Mitigation |
|---|---|---|
| Google's free Gemma capacity is busy | Frequent at times (6 of 18 single calls on 2026-12-27) | Quick retries for up to 10 s, then verified notes with a notice. Production runs answered 10 of 10 and 5 of 5 worlds. |
| Google changes the free tier (limits, or Gemma's price) | Unknown | The status check and the fallback keep the site working on verified notes. Recheck the pricing page if answers stop. |
| Many visitors at once use up the free quota (limits are per Google project) | Low for a project demo | Requests are refused, not billed; visitors get verified notes. |
| Streaming answers hit the function time limit on Hobby | Low | Answers are short: 1.4–5.6 s in testing, well under the 30 s limit. |
| Studio voices (88 MB) come from a third-party CDN (Hugging Face) | Low | They load only on request or on fast desktop links. The browser's own speech is the fallback. |
| Visitors on machines without graphics acceleration see slow world start-up (about 14 s or more here) | Known | Adaptive quality; the portal keeps Kai's portrait there. See [05](05-Issues.md) O4 and [07](07-Performance.md). |
| Unity desktop client | Not releasable from this machine | No fresh Windows build: the editor licence is blocked (exit 198). The `/download` page links to the existing GitHub releases. |
