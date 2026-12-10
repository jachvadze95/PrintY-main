# Frontend conventions

- Vue 3 `<script setup lang="ts">`, Composition API only. TypeScript `strict`.
- PrintX: Nuxt. PrintY admin: Vue 3 + Vite. Both use the UI kit from `src/Frontend.Shared`.
- State: Pinia stores per feature; server state through composables wrapping the generated API client.
- Folder per feature mirroring backend modules: `features/catalog/`, `features/generation/`...
- Components: `PascalCase.vue`, one component per file, props and emits typed with `defineProps<>()` / `defineEmits<>()`.
- No direct `fetch`/`axios` in components. All calls through the generated client.
- Auth via OIDC (Keycloak) with PKCE.
  - PrintX.Web: the Nuxt server is the backend for frontend (ADR 0019). The browser holds only the httpOnly session cookie and never a token, and calls PrintX.Api through the same-origin `/api` proxy. Auth state (`status`, `name`, `subject`) is resolved on the server from the session and handed to the browser through `useState`; it contains no token, and the route guard runs on the server too.
  - PrintY.Admin: tokens in memory only, never `localStorage` or `sessionStorage`, refreshed through the OIDC library.
- 3D: TresJS / three.js components isolated in `features/viewer/`.
- Styling: the UI kit's tokens, defined in [docs/design](../design/README.md) (light and dark themes); no inline colours, font names or pixel spacing in components.
- Accessibility: every interactive element keyboard reachable, labelled; Playwright checks with axe on key pages.
- Lint and format: ESLint flat config + Prettier; `vue-tsc --noEmit` in CI.
- i18n-ready: all user-facing strings through the i18n layer from the start (English first).
