// @ts-check
// The same rule set as the other workspaces, without the Nuxt module (`standalone`).
import { createConfigForNuxt } from '@nuxt/eslint-config/flat'
import prettier from 'eslint-config-prettier'

export default createConfigForNuxt({
    features: { standalone: true, typescript: true },
}).append(prettier)
