import { defineStore } from 'pinia'
import { computed, ref } from 'vue'

/** 請求等超過這個時間還沒回應，就提示使用者伺服器正在喚醒（免費主機閒置會休眠） */
const SLOW_AFTER_MS = 4000

export const useServerStatusStore = defineStore('serverStatus', () => {
  const slowRequests = ref(0)
  const isWaking = computed(() => slowRequests.value > 0)

  /** 請求開始時呼叫；回傳的函式在請求結束（成功或失敗）時呼叫 */
  function track() {
    let slow = false
    const timer = setTimeout(() => {
      slow = true
      slowRequests.value += 1
    }, SLOW_AFTER_MS)
    return () => {
      clearTimeout(timer)
      if (slow) slowRequests.value -= 1
      slow = false
    }
  }

  return { isWaking, track }
})
