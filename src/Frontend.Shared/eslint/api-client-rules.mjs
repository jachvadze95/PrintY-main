// @ts-check
// Shared by the kit's and the apps' ESLint configs. The generated SDK functions take
// `{ client }` (openapi-ts.config.ts sets the SDK's `client: false`); this keeps code from
// reaching the generated module-level client, whose state a Nuxt server would share across
// requests. Create clients with createPrintxApi instead.

/** @type {import('eslint').Linter.Config} */
export const apiClientRules = {
    name: 'printverse/api-client',
    rules: {
        'no-restricted-imports': [
            'error',
            {
                patterns: [
                    {
                        group: ['**/generated/client.gen', '**/generated/client.gen.ts'],
                        message:
                            'Do not use the generated global API client. Create one with createPrintxApi and pass { client }.',
                    },
                    {
                        group: ['@printverse/frontend-shared/src/**'],
                        message:
                            'Import the kit through its package exports (e.g. @printverse/frontend-shared/api/printx).',
                    },
                ],
            },
        ],
    },
}
