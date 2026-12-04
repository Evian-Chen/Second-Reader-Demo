import { currentLocale, translate } from '@/i18n'

/** 金額顯示（含單位，依語系）。例如 zh-TW「280 元」、en「NT$ 280」 */
export function formatPrice(amount: number): string {
  return translate('common.currency', { amount: amount.toLocaleString(currentLocale()) })
}

/** 日期 + 時間，依目前語系 */
export function formatDateTime(iso: string): string {
  const d = new Date(iso)
  return Number.isNaN(d.getTime()) ? iso : d.toLocaleString(currentLocale())
}

/** 只有日期，依目前語系 */
export function formatDate(iso: string): string {
  const d = new Date(iso)
  return Number.isNaN(d.getTime()) ? iso : d.toLocaleDateString(currentLocale())
}
