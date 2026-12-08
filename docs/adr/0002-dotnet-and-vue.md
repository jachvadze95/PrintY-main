# 0002. .NET 10 backend, Vue 3 / Nuxt frontend

- Status: Accepted
- Date: 2026-12-08
- Issue: #1

## Context
Existing code is .NET 7 / .NET 8 with a Vue 3 starter. .NET 7 is out of support. The owner's experience is .NET.

## Decision
- Backend: .NET 10 LTS, C# 14, ASP.NET Core Minimal APIs, .NET Aspire for local orchestration.
- PrintX frontend: Nuxt (Vue 3, TypeScript strict) for SSR/SEO on public marketplace pages.
- PrintY admin: Vue 3 + Vite SPA.
- Shared UI kit and OpenAPI-generated TypeScript clients in `src/Frontend.Shared`.
- 3D viewing: three.js via TresJS.

## Consequences
- Supported until Nov 2028 (.NET 10 LTS); plan upgrade to the next LTS before then.
- All existing projects must be retargeted or rebuilt; legacy projects are removed in F-14.
