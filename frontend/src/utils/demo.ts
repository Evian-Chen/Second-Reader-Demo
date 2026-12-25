import { isDemoMode } from '@/config/demoMode'
import { translate } from '@/i18n'
import { notify } from '@/utils/toast'

/** 示範模式沒有後端：提示使用者並回傳 true，呼叫端直接結束。 */
export function demoBlocked(): boolean {
  if (isDemoMode) notify.info(translate('common.state.demoOnly'))
  return isDemoMode
}
