import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vitest/config'

// Plain Node by default; component tests opt in with `// @vitest-environment happy-dom`.
export default defineConfig({
  plugins: [vue()],
  test: {
    environment: 'node',
    include: ['src/**/*.test.ts', 'test/**/*.test.ts'],
  },
})
