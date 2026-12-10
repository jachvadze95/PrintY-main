# 0023. First 3D model TRELLIS, user-chosen model

- Status: Proposed (accepted when the product owner merges the PR that adds it; records the product owner's decision of 2026-12-09, project chat, relayed by the lead)
- Date: 2026-12-09
- Issue: #18 (spike: #127)
- Amends: [0017](0017-ai-generation-strategy.md) (adds the first 3D model and a user-chosen model; replaces none of its decisions)
- Related: [0006](0006-ai-generation-providers.md)

## Context
ADR 0017 set the generation strategy but named no first 3D model. It left the provider choice to spike [#127](https://github.com/jachvadze95/PrintY-main/issues/127). The owner then said, on 2026-12-09: "yeah ive ment trellis, so we can start with that, maybe add hyian also in future and let user choose which model generates".

Licences were checked on 2026-12-09:
- **TRELLIS:** the code and weights of Microsoft TRELLIS and TRELLIS.2 are MIT (GitHub `microsoft/TRELLIS`, `microsoft/TRELLIS.2`; Hugging Face `TRELLIS-image-large`, `TRELLIS.2-4B`). Their READMEs list dependencies with their own licences:
  - TRELLIS.2: nvdiffrast and nvdiffrec;
  - the first TRELLIS: diffoctreerast and a modified FlexiCubes.

  nvdiffrast's licence allows non-commercial use only ("research or evaluation purposes only").
- **Hunyuan3D:** the Tencent Hunyuan 3D 2.1 community licence excludes the European Union, the United Kingdom and South Korea, and it forbids using the model or its output there. A licensee whose products had more than 1 million monthly active users on a version's release date must get a separate licence from Tencent.

## Decision
1. **The first 3D generation model is Microsoft TRELLIS.**
   - **Version:** spike #127 picks it. TRELLIS.2 (4B) is image-to-3D only; the first TRELLIS also has text-to-3D models.
   - **Text prompts:** an image-to-3D model fits ADR 0017's 2D concept stage (decision 3). A text prompt reaches TRELLIS through the concept image the user picked.
   - **Adapter:** TRELLIS is one `IModelGenerator` adapter, like any provider. ADR 0017 decision 8 still holds: the real adapter waits for #127's numbers, and only the fake exists until then.
2. **Where TRELLIS runs is not decided here.** There are two options:
   - a hosted endpoint (for example fal or Replicate);
   - self-hosted on the owner's homelab GPU.

   Spike #127 compares them. ADR 0017 decision 4 still governs: hosted provider APIs at launch, and self-hosting needs its own ADR. Running TRELLIS on the homelab GPU therefore needs that ADR first.

   **Licence check before self-hosting:** the self-hosting ADR must show that the generation path we run needs none of the non-MIT dependencies listed in Context, or that their licences allow our use. A hosted endpoint's own terms of service are checked in #127.
3. **More models later, starting with Hunyuan3D.** Hunyuan3D may be added later as another adapter. Before a Hunyuan3D model appears in the offered list, the issue that adds it records two things (or an ADR does, if the answer changes a decision here):
   - how the excluded regions are kept out, or which licence covers them;
   - how the user count is tracked.

   This applies to a self-hosted Hunyuan3D. It also applies to a hosted Hunyuan3D endpoint, including one used through bring-your-own key (ADR 0017 decision 2), unless that host's terms grant broader rights. The issue that adds the hosted provider checks the host's terms.
4. **Users choose the model.** A generation request carries a model choice: one of the 3D models the platform offers, from a list held in configuration. Each entry names a provider, a provider model, the stages it serves and its own credit prices.
   - When the user makes no choice, a default model applies.
   - A model that is not on the list is rejected.
   - With bring-your-own key, the key's provider must match the chosen model's provider.
   - The choice is part of the cache key, which already includes the provider and the provider model (ADR 0017 decision 6).
   - Credit prices are set per model and per stage, together with the others (ADR 0017 decision 8).

   The choice exists in the request from the first adapter on, even while TRELLIS is the only model offered.

## Consequences
- Adding a model is one adapter plus a configuration entry, with no change in Application or Domain (ADR 0006).
- #127 compares TRELLIS versions, hosted versus homelab cost, and the dependency licences, and proposes credit prices per model and stage.
- The issues for staged jobs and requests under #18 include the model choice field and the offered-models configuration.
- Hunyuan3D cannot be offered in the EU, the UK or South Korea under its community licence. If PrintX serves those regions, a second model there needs region gating or a different licence.
- ADR 0017's status line and README row point here; its body is unchanged.
