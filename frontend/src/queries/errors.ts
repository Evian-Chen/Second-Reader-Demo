import { computed, type Ref } from 'vue'
import { errorMessage } from '@/i18n/errors'

/**
 * 要顯示給使用者的載入錯誤。背景更新失敗時保留畫面上的舊資料、不顯示錯誤；
 * 但伺服器說資料已經不存在（404）時一定要顯示。
 */
export const useLoadError = (query: { error: Ref<unknown>; data: Ref<unknown> }, fallbackKey: string) =>
  computed(() => {
    const err = query.error.value as { response?: { status?: number } } | null
    if (!err || (query.data.value !== undefined && err.response?.status !== 404)) return ''
    return errorMessage(err, fallbackKey)
  })
