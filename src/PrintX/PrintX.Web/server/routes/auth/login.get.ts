import { createLoginHandler } from '../../utils/auth-handlers'
import { useBff } from '../../utils/bff'

export default createLoginHandler(useBff)
