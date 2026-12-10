import { createApiProxyHandler } from '../../utils/api-proxy'
import { useBff } from '../../utils/bff'

// Until part 3 of #152 removes nitro.devProxy, `nuxt dev` still sends /api to the dev proxy.
export default createApiProxyHandler(useBff)
