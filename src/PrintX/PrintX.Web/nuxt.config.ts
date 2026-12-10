// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
  compatibilityDate: '2026-12-01',
  ssr: true,
  devtools: { enabled: false },
  typescript: { strict: true },
  // Must equal the printx-web redirect URI and web origin in deploy/keycloak/printverse-realm.json.
  devServer: { port: 5173 },
  // Signed-in pages render only in the browser: the server never holds a session or token.
  routeRules: {
    '/profile': { ssr: false },
  },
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
    public: {
      // NUXT_PUBLIC_KEYCLOAK_URL overrides the URL (the AppHost sets it). Public values only.
      keycloak: { url: 'https://localhost:18080', realm: 'printverse', clientId: 'printx-web' },
    },
  },
  // The app calls PrintX.Api on its own origin under /api (ADR 0019), so the API needs no CORS.
  // In development Nitro forwards /api to PrintX.Api; PRINTX_API_URL comes from the AppHost
  // (its http endpoint). The BFF proxy route (#152) replaces this and also serves production.
  nitro: {
    // BFF sessions: in memory, one instance (ADR 0019, decision 3).
    storage: { 'printx-sessions': { driver: 'memory' } },
    devProxy: {
      '/api': {
        target: `${process.env.PRINTX_API_URL ?? 'http://localhost:5280'}/api`,
        changeOrigin: true,
      },
    },
  },
  modules: ['@nuxt/eslint', '@nuxtjs/i18n'],
  // The UI kit ships .vue and TypeScript sources; Nuxt compiles them with the app.
  build: { transpile: ['@printverse/frontend-shared'] },
  // Design tokens (docs/design/tokens.css) and the kit's base rules, loaded once for every page.
  css: ['@printverse/frontend-shared/styles.css'],
  i18n: {
    defaultLocale: 'en',
    strategy: 'no_prefix',
    locales: [{ code: 'en', language: 'en-US', file: 'en.json', name: 'English' }],
  },
  app: {
    head: {
      htmlAttrs: { lang: 'en' },
    },
  },
})
