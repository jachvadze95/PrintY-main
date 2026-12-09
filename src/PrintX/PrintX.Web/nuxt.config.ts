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
    public: {
      // NUXT_PUBLIC_KEYCLOAK_URL overrides the URL (the AppHost sets it). Public values only.
      keycloak: { url: 'https://localhost:18080', realm: 'printverse', clientId: 'printx-web' },
    },
  },
  modules: ['@nuxt/eslint', '@nuxtjs/i18n'],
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
