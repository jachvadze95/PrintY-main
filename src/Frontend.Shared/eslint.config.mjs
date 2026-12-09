// @ts-check
// The same rule set as PrintX.Web, without the Nuxt module: `standalone` sets up the
// JavaScript, TypeScript and Vue rules only. The kit itself stays free of Nuxt at runtime.
import { createConfigForNuxt } from '@nuxt/eslint-config/flat'
import prettier from 'eslint-config-prettier'

export default createConfigForNuxt({
    features: { standalone: true, typescript: true },
}).append(prettier)
