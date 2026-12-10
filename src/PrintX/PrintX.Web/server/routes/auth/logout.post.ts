import { createLogoutHandler } from '../../utils/auth-handlers'
import { useBff } from '../../utils/bff'

export default createLogoutHandler(useBff)
