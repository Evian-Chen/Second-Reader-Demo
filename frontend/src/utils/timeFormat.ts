import { translate } from '@/i18n'
import { formatDate } from '@/i18n/format'

/** 相對時間（依目前語系）；超過一週顯示日期 */
export function formatTimeAgo(iso: string): string {
  const t = new Date(iso).getTime()
  if (Number.isNaN(t)) return iso
  const sec = Math.floor((Date.now() - t) / 1000)
  if (sec < 45) return translate('common.time.justNow')
  if (sec < 3600) return translate('common.time.minutesAgo', { n: Math.floor(sec / 60) })
  if (sec < 86400) return translate('common.time.hoursAgo', { n: Math.floor(sec / 3600) })
  if (sec < 604800) return translate('common.time.daysAgo', { n: Math.floor(sec / 86400) })
  return formatDate(iso)
}
