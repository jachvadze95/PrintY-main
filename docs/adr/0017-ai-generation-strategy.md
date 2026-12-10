# 0017. AI generation strategy: credits first, bring-your-own key for 3D providers only

- Status: Proposed (accepted when the product owner merges the PR that adds it; records the product owner's decision on [#18](https://github.com/jachvadze95/PrintY-main/issues/18#issuecomment-7548774147), 2026-12-09); "Stripe under ADR 0008" in Consequences is overtaken by [0021](0021-payments-provider-open-georgia-first.md)'s amendment of 0008 (payment provider open); amended 2026-12-09 by [0023](0023-first-3d-model-trellis-user-chosen-model.md) (first 3D model TRELLIS, user-chosen model)
- Date: 2026-12-09
- Issue: #128
- Supersedes (in part): [0006](0006-ai-generation-providers.md) (its beta order, "one provider plus bring-your-own key, platform credits after beta", and its key scope, "their own AI subscription")
- Related: [0008](0008-payments.md), [0014](0014-file-storage-port.md)

## Context
ADR 0006 put bring-your-own key (BYOK) first in beta and platform credits after it, and spoke of users bringing "their own AI subscription". Two facts change that:
- Consumer AI subscriptions (ChatGPT, Claude and similar) give no API key a server may use, and general LLM keys cannot produce a printable 3D mesh. A useful key has to be one for a 3D generation provider, which few users have.
- Generation cost per model varies a lot between a cheap preview and a high-quality pass, and identical requests are common. Without a preview step, caching and a known per-model cost, the platform cannot price credits.

The owner accepted the lead's plan default on #18 (project chat, 2026-12-09). Options considered: keep ADR 0006's order (BYOK first; few users could use it), credits only (simplest, but power users with their own provider contract are turned away), or credits first with BYOK as an option (chosen).

## Decision
1. **Platform credits are the main path.** A user can generate without any key; Generation charges credits through Billing.
2. **BYOK is an optional power-user feature, for 3D generation providers only**: providers that have an `IModelGenerator` adapter (for example Meshy, Tripo, or a hosted Hunyuan3D endpoint on fal or Replicate). Keys for LLM providers (Claude, OpenAI and similar) are not accepted, and consumer AI subscriptions are not supported. ADR 0006's key rules stay: encrypted at rest, never logged, never returned by the API.
3. **Preview first, paid pass second.** A request goes through up to three stages, and the user picks the result of one stage before the next stage runs (owner, 2026-12-09):
   - **2D concept image**, very cheap. Each user gets a few free 2D previews per day; the number is set with the credit prices (item 8). This stage needs an image generation provider, a new kind of provider behind its own port with a fake for tests. It always runs on platform keys, because bring-your-own key stays limited to 3D providers (item 2).
   - **3D preview**, costs a small amount of credit. It gets cheaper once self-hosting comes (item 4).
   - **High-quality final pass**, costs credits, and runs only on the preview the user picks.

   Each stage is its own generation job with its own credit price, and each job references the result the user picked from the stage before it. One job per stage means a job still maps to one provider call, one charge and one result.
4. **Hosted provider APIs at launch.** Self-hosted Hunyuan3D or TRELLIS may come later as another adapter behind the same `IModelGenerator` port, with no change in Application or Domain. Self-hosting (GPU hosting) needs its own ADR.
5. **Print repair and printability checks on every generated model.** Before a generated model can be saved as a model version or ordered, it passes an automatic repair step and a printability check. Both sit behind a port with a fake for tests; the tool is chosen in its own issue. A model that fails the check cannot be saved or ordered. The user is told why and shown suggested fixes, and can repair or correct the model several times; these repair and correction attempts do not count against the per-user generation limits (owner, 2026-12-09). How many attempts are allowed and whether a repair costs credits are set with the credit prices (item 8) and in the repair-tool issue.
6. **Caching of identical requests.** A request whose normalized input (prompt text or image hash), provider, provider model, stage and parameters match an earlier one returns the stored result instead of calling the provider again. The cache is per user by default. Results are shared across users only for prompts behind models that are published publicly; private prompts are never shared, because sharing them would reveal what a user made and give two users the identical model (owner, 2026-12-09). Of those, only models published publicly and free are shared; prompts behind paid Marketplace listings are not, because sharing them would give paid models away. Unpublishing a model must stop it from being served from the shared cache; that detail is left to the implementing issue. Whether a cache hit costs credits is set together with the credit prices (item 8).
7. **LLMs only in a supporting role**, paid by the platform and behind their own port: rewriting a vague prompt into a good generation prompt, or generating parametric OpenSCAD parts. An LLM never stands in for the 3D provider and never runs on a user's key.
8. **Numbers before building.** No real provider adapter (only the fake), 3D or 2D image, is built until the cost spike [#127](https://github.com/jachvadze95/PrintY-main/issues/127) confirms provider prices (3D and 2D image providers), per-model cost for each stage (2D concept, 3D preview, final pass), the free 2D quota, and the credit price. That spike is the provider choice ADR 0006 asked for.

Everything else in ADR 0006 still holds: the `IModelGenerator` port, one adapter per provider plus a fake, and asynchronous jobs with a worker, SignalR status and the result in storage (through `IFileStorage`, ADR 0014).

## Consequences
- Every user can generate on day one; BYOK becomes a smaller feature in Accounts, limited to the providers we have adapters for.
- Credits (Billing, Stripe under ADR 0008) are now a beta dependency of Generation instead of a later step. Platform-paid generation needs per-user limits against abuse.
- A request becomes several jobs (previews, then one final pass), and each job gains steps (cache lookup before the provider call; repair and printability check after it), so a finished model takes longer; previews and the cache cut provider cost.
- OpenSCAD runs as an external process, which is security-sensitive under ADR 0015, and the repair and printability tools need a licence check (MIT/Apache/BSD or an ADR) when chosen.
- Next: spike #127; then follow-up issues for credits in Billing, staged jobs (2D concept, 3D preview, final pass), the image-provider port with a fake and its first adapter after #127, repair and printability checks, the request cache (per user, plus the shared cache for published free models, including how unpublishing removes a model from it), the prompt assistant, and BYOK keys in Accounts.
- `docs/architecture/overview.md` and `src/PrintX/CLAUDE.md` are updated to match; ADR 0006's status line points here.
