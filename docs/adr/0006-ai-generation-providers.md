# 0006. AI generation through provider adapters

- Status: Accepted; beta order (own key first, credits after) superseded by [0017](0017-ai-generation-strategy.md)
- Date: 2026-12-08
- Issue: #1

## Context
AI model generation is PrintX's key feature. Users may bring their own AI subscription or use the platform's. Providers change quickly.

## Decision
- The Generation module defines a port `IModelGenerator` (text-to-3D, image-to-3D, status, result download). Each provider is one adapter in Infrastructure; a fake adapter exists for tests.
- Beta: one provider, chosen in a spike issue, plus bring-your-own key. Platform credits come after beta (Billing).
- User keys are encrypted at rest and never logged or returned by the API.
- Generation is asynchronous: a job record, a background worker polling or receiving webhooks, status pushed via SignalR, result stored in object storage.

## Consequences
Adding a provider = one adapter + config, no changes in Application/Domain.
