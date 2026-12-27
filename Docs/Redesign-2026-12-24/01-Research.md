# Research report

All sources were checked on **2026-12-24** using web search summaries. Where a search returned only excerpts, this report says so. Each topic has three parts:

- **Evidence:** what the source says.
- **Judgment:** what we decided for Lumen, and why.
- **Claims:** marketing or third-party claims we did not rely on.

## 1. Accessibility: WCAG 2.2 criteria that affect the world screen

**Evidence**

WCAG 2.2 adds nine success criteria and removes 4.1.1 Parsing. Two of them apply directly to an interface that floats over a 3D scene:

- **2.4.11 Focus Not Obscured (Minimum), Level AA.** A component with keyboard focus must not be entirely hidden by author-created content. 2.4.12 (Enhanced, AAA) also fails partial hiding.
- **2.5.8 Target Size (Minimum), Level AA.** Pointer targets must be at least 24 × 24 CSS px, with listed exceptions. The 44 × 44 px AAA size (2.5.5) is recommended where possible.

Sources:

- [W3C: What's new in WCAG 2.2](https://w3.org/WAI/standards-guidelines/wcag/new-in-22/)
- [WebAIM: WCAG 2.2](https://webaim.org/standards/wcag/wcag22)
- [W3C WCAG 2.2 implementation report](https://www.w3.org/WAI/WCAG22/implementation-report)

Some secondary pages number the enhanced focus criterion 2.4.13. We follow W3C and WebAIM, which use 2.4.12.

**Judgment**

- Interface controls aim for 44 px. Most buttons are `h-11` or `size-11`, which is 44 px.
- The end-to-end test fails any visible target under 24 px on a 390 × 844 phone. It found one, the "Controls" link at about 15 px, which was fixed.
- Sheets trap focus and return it to where it was, so focus is never hidden behind the 3D canvas.

## 2. Motion: WCAG 2.3.3 Animation from Interactions (AAA), techniques C39 and SCR40

**Evidence**

- C39 is a sufficient technique. It uses the `prefers-reduced-motion` media query to stop motion that a user's interaction triggers.
- SCR40 is the scripted counterpart. It reads the same media query with `window.matchMedia`.

Sources:

- [C39](https://www.w3.org/WAI/WCAG22/Techniques/css/C39.html)
- [SCR40](https://www.w3.org/WAI/WCAG22/Techniques/client-side-script/SCR40.html)
- [Understanding 2.3.3](https://w3.org/WAI/WCAG21/Understanding/animation-from-interactions)
- [web.dev: motion](https://web.dev/learn/accessibility/motion)

**Judgment**

The Motion setting offers Match device, Reduced and Full. It sets `html[data-motion]`, which CSS uses to suppress transitions and animations. The 3D world reads the same setting through `reducedMotion()` and responds as follows:

- Camera drift stops.
- Flights become short.
- The crowd's cheering freezes.
- Exhibit spin is reduced.

The device setting is also honoured through the CSS media query.

## 3. Immersive accessibility: W3C XR Accessibility User Requirements (XAUR)

**Evidence**

XAUR is a W3C Working Group Note published on 25 August 2021. It lists user needs for immersive environments and is explicitly not a set of baseline requirements. It covers:

- Captioning and subtitles you can customise.
- Speech as the primary input.
- Control over speech-synthesis speed, volume and voice.

Sources:

- [XAUR (W3C Note)](https://www.w3.org/TR/2021/NOTE-xaur-20210825)
- [Media in XR (APA wiki draft)](https://www.w3.org/WAI/APA/wiki/Media_in_XR)
- [XR captioning user needs (draft)](https://w3c.github.io/silver/subgroups/xr/captioning/xr-captioning-user-needs.html)

The wiki and GitHub pages are drafts.

**Judgment**

Lumen is a desktop and mobile 3D page, not head-mounted XR, so XAUR is guidance rather than a requirement. We applied the parts that transfer:

- Every spoken reply is also shown as text in a resizable transcript (Text size: Standard, Large or Largest).
- Voice can be muted from the panel or from Settings.
- Speech input is always optional, because the composer is a text field.
- Not done: control over voice speed. It is listed as an open item in [05-Issues](05-Issues.md).

## 4. Visibility of system status: Nielsen Norman Group heuristic 1

**Evidence**

Systems should keep users informed through appropriate, timely feedback. Progress indicators reassure users during longer waits.

Source: [NN/g: Visibility of system status](https://www.nngroup.com/articles/visibility-system-status/)

**Judgment**

These decisions follow from the heuristic:

- **World loading:** a "Building Ancient Rome · NN %" card states that you can start talking now.
- **Guide status pill:** shows Ready to talk, Thinking, Answering, Speaking or Listening.
- **Answers chip:** says where answers come from (Live AI, Desktop, On-device or Knowledge mode).
- **Knowledge mode notice:** appears when Live AI can't be reached.
- **Postcard status line:** states that the image was "made on your device — nothing was uploaded".

## 5. Sharing: Web Share API and `navigator.canShare`

**Evidence**

MDN marks the Web Share API as not Baseline. File sharing support is patchy, and caniuse and web.dev give conflicting version numbers. MDN recommends feature-detecting with `canShare()` before sharing files. An old Mozilla bug notes that Firefox could share only URLs and a title.

Sources:

- [MDN: Navigator.share](https://developer.mozilla.org/en-US/docs/Web/API/Navigator/share)
- [MDN: Navigator.canShare](https://developer.mozilla.org/en-US/docs/Web/API/Navigator/canShare)
- [caniuse: canShare files](https://caniuse.com/mdn-api_navigator_canshare_data_files_parameter)
- [web.dev: sharing files](https://web.dev/articles/files/share-files?hl=en)
- [W3C Web Share](https://www.w3.org/TR/web-share/)

**Judgment**

The postcard shares in three tiers:

1. Share the image file when `canShare({files})` is true.
2. Otherwise share a link through `navigator.share`.
3. Otherwise download the image.

"Download" and "Copy link" are always offered. If copying is blocked, the link is shown as text. Real share sheets were not exercised in testing; see [06-Tests](06-Test-Plan-and-Results.md).

## 6. Speech recognition in browsers

**Evidence**

Support is uneven and the sources disagree:

- Caniuse lists Chrome and Edge as partial support.
- Microsoft documents an on-device model in Edge.
- Safari 14.1+ is reported only by a vendor blog.
- Firefox is behind a flag.
- MDN advises handling the prefixed `webkitSpeechRecognition`.

Sources:

- [caniuse: speech recognition](https://caniuse.com/speech-recognition)
- [MDN: Using the Web Speech API](https://developer.mozilla.org/en-US/docs/Web/API/Web_Speech_API/Using_the_Web_Speech_API)
- [Microsoft Edge: speech recognition](https://learn.microsoft.com/en-us/microsoft-edge/web-platform/speech-recognition-api)
- [Chrome: Web Speech API intro](https://developer.chrome.com/blog/voice-driven-web-apps-introduction-to-the-web-speech-api?hl=en)

**Judgment**

The microphone stays an optional extra. Typed questions are the main path and are fully tested. Speech capture was not tested end to end in this pass, because the headless browser has no microphone.

## 7. Web performance targets: Core Web Vitals

**Evidence**

At the 75th percentile of page loads, the "good" thresholds are:

| Metric | Good | Poor |
|---|---|---|
| LCP (Largest Contentful Paint) | ≤ 2.5 s | > 4 s |
| INP (Interaction to Next Paint) | ≤ 200 ms | > 500 ms |
| CLS (Cumulative Layout Shift) | ≤ 0.1 | > 0.25 |

Source: [web.dev: Defining the Core Web Vitals thresholds](https://web.dev/articles/defining-core-web-vitals-thresholds)

The English LCP row was cut off in the search excerpt. The value was confirmed from the same table in other languages.

**Judgment**

These are field metrics. We measured only lab timings on one laptop with software WebGL ([07-Performance](07-Performance.md)), so we make **no** Core Web Vitals claim.

The design choices that serve these metrics:

- A still poster image paints first: about 35–69 KB WebP per world.
- The 3D world loads after it and fades in.
- The 88 MB studio voices never download automatically on phones, slow connections or data-saver.

## 8. Rendering many objects: three.js

**Evidence**

The three.js manual says each Mesh is at least one draw call, and suggests merging geometry. Community guidance:

- Use `InstancedMesh` for many copies of one geometry and material.
- `InstancedMesh` reduces draw calls but not vertex count.

Source: [three.js manual: Optimize lots of objects](https://threejs.org/manual/en/optimize-lots-of-objects)

Only excerpts were seen.

**Judgment**

The Colosseum crowd, arcade bays, aqueduct arches and converted Unity primitives are all instanced or merged.

On software WebGL the limit turned out to be pixel fill and shadow passes, not draw calls. That is why this pass adds adaptive quality: shadows off, then 0.75×, then 0.5× resolution ([07-Performance](07-Performance.md)).

## 9. Model and voice licences

| Item | Evidence (source, checked 2026-12-24) | Judgment |
|---|---|---|
| Gemma 4 | Apache 2.0, the first Gemma release under it ([Google Open Source Blog](https://opensource.googleblog.com/2026/03/gemma-4-expanding-the-gemmaverse-with-apache-20.html)). The older [Gemma Terms](https://ai.google.dev/gemma/terms) page points Gemma 4 users to the new licence. | OK as the default hosted model through Vercel AI Gateway. Keep the licence notice. |
| gpt-oss-120b | Apache 2.0 plus a gpt-oss usage policy ([OpenAI model card](https://openai.com/index/gpt-oss-model-card)). The search did not return the usage policy text. | OK as the fallback model. Read the usage policy before any commercial launch. |
| Qwen3.5 (local, desktop runtime) | Hub metadata says `apache-2.0`, with a LICENSE file in each repo ([Qwen3.5-2B](https://huggingface.co/Qwen/Qwen3.5-2B), [LICENSE](https://huggingface.co/Qwen/Qwen3.5-2B/blob/main/LICENSE)). Fine-tunes may differ. | OK. Check the LICENSE in the exact repo that is downloaded. |
| Llama 3.3 (not used) | Community licence: requires showing "Built with Llama" and a Notice file ([Llama FAQ](https://www.llama.com/faq/)). | Not used. The attribution duties are a reason to keep the Apache models. |
| Kokoro-82M voices | Weights Apache-2.0; inference code MIT; **espeak-ng is GPLv3**; some training data CC BY ([model card](https://huggingface.co/hexgrad/Kokoro-82M)). The author warns of scam mirror sites. | The browser build loads ONNX weights through kokoro-js. Before distributing any bundle that ships espeak-ng, check the GPLv3 obligations. |

## 10. Hosting cost: Vercel AI Gateway

**Evidence**

- AI Gateway requires either an API key or a Vercel OIDC token. On Vercel deployments the token is available automatically as `VERCEL_OIDC_TOKEN`.
- Tokens are billed at the provider's list price with no markup.
- The free tier is a monthly included credit. Buying credits moves the team to the paid tier.

Sources:

- [Vercel AI Gateway pricing](https://vercel.com/docs/ai-gateway/pricing)
- [Vercel AI Gateway FAQ](https://vercel.com/docs/ai-gateway/faq)
- [Authentication and BYOK](https://vercel.com/docs/ai-gateway/authentication-and-byok)

**Claims not relied on**

Third-party pages and one forum post disagree about whether the $5 credit recurs each month or is a one-time grant. "Token Pass" ($30 for $150 of credit) is a paid add-on and is marketing material. We did not buy anything.

**Judgment**

Live AI keeps the existing burst limit of questions per visitor per minute. It is best-effort and counted per server instance, so it is not a hard quota across Vercel instances. When the gateway fails or the credit runs out, the site falls back to Knowledge mode. This fallback is tested in the end-to-end flow. Check the current credit in the Vercel dashboard before a demo.

**Outcome (2026-12-26)**

On the live site the Gateway refused every request with `403 customer_verification_required`. The team has no payment method, and the owner chose not to add one. See 10a.

## 10a. Free hosting: Gemma 4 on the Gemini API (checked 2026-12-27)

**Evidence**

- **Pricing.** Google's Gemini API pricing page (https://ai.google.dev/gemini-api/docs/pricing, now served at aistudio.google.com/docs/pricing) lists Gemma 4 as "Free of charge" on the free tier for input, output and caching. On the paid tier every Gemma line is "Not available". So a Gemma request has no price to bill.
- **Data use.** The same page's free tier says "Content used to improve our products"; the paid tier says it is not.
- **Rate limits.** The rate-limits page lists no Gemma values and says current limits "can be viewed in Google AI Studio". The limits are per project.
- **Compatibility.** The OpenAI-compatible endpoint is `https://generativelanguage.googleapis.com/v1beta/openai/` and supports streaming.
- **Measured with the project's key on 2026-12-27:**
  - **Models listed:** `gemma-4-26b-a4b-it` and `gemma-4-31b-it`.
  - **Thinking.** Gemma 4 thinks by default, and in the OpenAI-compatible mode the thinking appeared in the answer text. A thinking budget of 0 is rejected ("Thinking budget is not supported for this model"). `thinkingLevel: "minimal"` on the native API is accepted: first words in about 1.3 s, and the thought parts are flagged `thought: true`.
  - **Availability.** Often "high demand" (503). Single calls got through 6 of 18 times (`logs/gemini-availability-1.txt`). Retrying the 26B model every 0.7 s answered 9 of 10 questions within six tries (`logs/gemini-retry-26b.txt`). When busy, the 31B model queued for 10–40 s.
- **Other options checked (search results, December 2026), not used:**
  - **Neon AI Gateway:** needs prepaid credits.
  - **Cerebras:** reported to have dropped its free tier.
  - **OpenRouter free models:** about 50 requests a day without credits.
  - **Groq:** a free plan with no card, but it needs a sign-up by the owner.
  - **Gemini Flash models:** have a free tier, but would be billed if billing were ever turned on for the Google project. Whether it is, could not be checked without spending.

**Judgment**

Use Gemma 4 26B on the Gemini API as Live AI, with quick retries and Knowledge mode as the fallback. It costs nothing in every case. A second free provider (for example Groq) can be added later with the existing `LLM_BASE_URL` / `LLM_API_KEY` settings, if the owner signs up.

## 11. Character and world assets

The full provenance and file hashes are in [08-Assets-and-Licences](08-Assets-and-Licences.md).

- **Microsoft Rocketbox** avatars: MIT licence, from [github.com/microsoft/Microsoft-Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox). The licence file was downloaded with the new Female_Adult_03 source.
- **Quaternius** packs: CC0.
- **CuteMagic Stylized LowPoly** (Unity only): Unity Asset Store EULA. It may be used inside the built application, but not redistributed as source assets.
- All Roman set pieces in the web world are original procedural code written in this pass: amphitheatre arcade, crowd, gladiators and aqueduct.

## Claims we did **not** make

- **No Core Web Vitals pass.** Field data does not exist for this build.
- **No measured model accuracy.** The test stub returns fixed text, and the real hosted models were not scored in this pass.
- **No "works on every device".** Testing covered one laptop with headless software WebGL at desktop and phone sizes. Real phones and GPU browsers were not tested here.
