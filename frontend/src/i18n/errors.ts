import { i18n, translate } from '@/i18n'
import type { ErrorResponseDTO } from '@/api/types/ErrorResponseDTO'

/**
 * 把任何錯誤轉成目前語系下的訊息。
 * - 後端回應有穩定錯誤碼（`code`）→ 用 `errors.<code>` 翻譯
 * - 沒有回應（斷線、逾時）→ `errors.NETWORK`
 * - 其他 → 呼叫端給的 `fallbackKey`（例如 'cart.checkoutFailed'），再不然 `errors.UNKNOWN`
 * 後端的 `error` 英文訊息只給開發除錯，不直接顯示給使用者。
 */
export function errorMessage(err: unknown, fallbackKey?: string): string {
  const e = err as { response?: { data?: Partial<ErrorResponseDTO> }; request?: unknown } | null
  const code = e?.response?.data?.code
  if (code && i18n.global.te(`errors.${code}`)) return translate(`errors.${code}`)
  if (e && !e.response && e.request) return translate('errors.NETWORK')
  if (fallbackKey && i18n.global.te(fallbackKey)) return translate(fallbackKey)
  return translate('errors.UNKNOWN')
}
