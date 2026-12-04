import type { DeliveryMethod, PayMethod } from '@/api/types/secondReader'
import { i18n, translate } from '@/i18n'

/** 若該 key 有翻譯就回傳翻譯，否則回傳原始代碼 */
function labelOrCode(key: string, code: string) {
  return i18n.global.te(key) ? translate(key) : code
}

// label 用 getter，每次讀取時才依目前語系翻譯
export const payMethodOptions: { value: PayMethod; label: string }[] = [
  { value: 'Cash', get label() { return translate('orders.payMethod.Cash') } },
  { value: 'BankTransfer', get label() { return translate('orders.payMethod.BankTransfer') } },
  { value: 'Other', get label() { return translate('orders.payMethod.Other') } },
]

export const deliveryMethodOptions: { value: DeliveryMethod; label: string }[] = [
  { value: 'FaceToFace', get label() { return translate('orders.deliveryMethod.FaceToFace') } },
  { value: 'Mail', get label() { return translate('orders.deliveryMethod.Mail') } },
  { value: 'ConvenienceStore', get label() { return translate('orders.deliveryMethod.ConvenienceStore') } },
  { value: 'Other', get label() { return translate('orders.deliveryMethod.Other') } },
]

export function bookConditionLabel(code: string) {
  if (!code) return '—'
  return labelOrCode(`orders.bookCondition.${code}`, code)
}

export function orderItemStatusLabel(status: string) {
  return labelOrCode(`orders.itemStatus.${status}`, status)
}

export function orderStatusLabel(status: string) {
  return labelOrCode(`orders.orderStatus.${status}`, status)
}

export function payMethodLabel(m: string) {
  return labelOrCode(`orders.payMethod.${m}`, m)
}

export function deliveryMethodLabel(m: string) {
  return labelOrCode(`orders.deliveryMethod.${m}`, m)
}
