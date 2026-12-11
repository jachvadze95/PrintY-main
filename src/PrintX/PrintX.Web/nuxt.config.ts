// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
  compatibilityDate: '2026-12-01',
  ssr: true,
  devtools: { enabled: false },
  typescript: { strict: true },
  // Its origin must equal the printx-web redirect URI and post-logout URI in deploy/keycloak/printverse-realm.json.
  devServer: { port: 5173 },
  runtimeConfig: {
    // Server-only BFF config (ADR 0019); never under `public`. Secrets come from the
    // environment (the AppHost's generated parameters), never from this file.
    appOrigin: 'http://localhost:5173', // NUXT_APP_ORIGIN
    printxApiUrl: 'http://localhost:5280', // NUXT_PRINTX_API_URL
    oidc: {
      issuer: 'http://localhost:18080/realms/printverse', // NUXT_OIDC_ISSUER
      clientId: 'printx-web', // NUXT_OIDC_CLIENT_ID
      clientSecret: '', // NUXT_OIDC_CLIENT_SECRET
    },
    session: {
      secret: '', // NUXT_SESSION_SECRET, at least 32 characters
      insecureLocalhost: false, // NUXT_SESSION_INSECURE_LOCALHOST, http://localhost only
    },
  },
  // The app calls PrintX.Api on its own origin under /api (ADR 0019): the BFF proxy route
  // serves development and production alike, so the API needs no CORS.
  nitro: {
    // BFF sessions: in memory, one instance (ADR 0019, decision 3).
    storage: { 'printx-sessions': { driver: 'memory' } },
  },
  modules: ['@nuxt/eslint', '@nuxtjs/i18n'],
  // The UI kit ships .vue and TypeScript sources; Nuxt compiles them with the app.
  build: { transpile: ['@printverse/frontend-shared'] },
  // Design tokens (docs/design/tokens.css) and the kit's base rules, loaded once for every page.
  css: ['@printverse/frontend-shared/styles.css'],
  i18n: {
    defaultLocale: 'en',
    strategy: 'no_prefix',
    locales: [
      { code: 'en', language: 'en-US', file: 'en.json', name: 'English' },
      { code: 'ka', language: 'ka-GE', file: 'ka.json', name: 'ქართული' },
    ],
  },
  app: {
    head: {
      htmlAttrs: { lang: 'en' },
    },
  },
})
