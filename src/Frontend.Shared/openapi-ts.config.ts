import { defineConfig } from '@hey-api/openapi-ts'

// Generates the PrintX API client from the committed OpenAPI document, never a running host
// (src/PrintX/CLAUDE.md). Run `npm run generate:api` after the document changes; CI runs
// `check:api`, which fails when the committed client is stale. Never edit the output by hand.
export default defineConfig({
  input: '../PrintX/PrintX.Api/openapi/printx-api.json',
  output: { path: 'src/api/printx/generated', postProcess: [] },
  plugins: [
    '@hey-api/client-fetch',
    '@hey-api/typescript',
    { name: '@hey-api/sdk', client: false },
  ],
})
