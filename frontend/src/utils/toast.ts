import { toast } from 'vue3-toastify'
import 'vue3-toastify/dist/index.css'

/** 全站訊息提示（取代原 Element Plus 的 ElMessage），底層為 vue3-toastify。 */
export const notify = {
  success: (message: string) => toast.success(message),
  error: (message: string) => toast.error(message),
  warning: (message: string) => toast.warning(message),
  info: (message: string) => toast.info(message),
}
