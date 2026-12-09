import { fileURLToPath } from 'node:url'

/** The repository root, from src/Frontend.Shared/test. */
export const repoRoot = fileURLToPath(new URL('../../../', import.meta.url))
