// @ts-check
import { apiClientRules } from '@printverse/frontend-shared/eslint'
import prettier from 'eslint-config-prettier'
import withNuxt from './.nuxt/eslint.config.mjs'

export default withNuxt(apiClientRules, prettier)
