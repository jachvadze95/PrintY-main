import { defineVitestConfig } from '@nuxt/test-utils/config'

// Plain Node by default; component tests opt in with `// @vitest-environment nuxt`.
export default defineVitestConfig({
  test: {
    environment: 'node',
    include: ['app/**/*.test.ts', 'server/**/*.test.ts'],
    setupFiles: ['./test/no-keycloak.setup.ts'],
  },
})
