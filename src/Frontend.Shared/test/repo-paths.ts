import { readdirSync } from 'node:fs'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'

/** The repository root, from src/Frontend.Shared/test. */
export const repoRoot = fileURLToPath(new URL('../../../', import.meta.url))

/** Folders whose components must take design values from the tokens. */
export const componentRoots = ['src/Frontend.Shared/src/ui', 'src/PrintX/PrintX.Web/app']

/** Repo-relative paths of the `.vue` files under `root`, with forward slashes. */
export function vueFiles(root: string): string[] {
  return readdirSync(join(repoRoot, root), { recursive: true, encoding: 'utf8' })
    .filter((file) => file.endsWith('.vue'))
    .map((file) => join(root, file).replaceAll('\\', '/'))
}
