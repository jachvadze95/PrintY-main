import { createSessionHandler } from '../../utils/auth-handlers'
import { useBff } from '../../utils/bff'

export default createSessionHandler(useBff)
