/** 全站共用文案；各頁專屬文案放在各自的命名空間檔 */
export default {
  appName: '黑白冊',
  actions: {
    confirm: '確定',
    cancel: '取消',
    save: '儲存',
    delete: '刪除',
    edit: '編輯',
    close: '關閉',
    back: '返回',
    retry: '重試',
    submit: '送出',
    search: '搜尋',
    loadMore: '載入更多',
  },
  state: {
    loading: '載入中…',
    loadingMore: '載入更多…',
    empty: '沒有資料',
    end: '已經到底了',
    retryLoad: '載入失敗，點此重試',
    waking: '伺服器喚醒中，第一次載入可能需要約 30 秒…',
    demoOnly: 'DEMO 模式：沒有連線後端，此操作不會送出',
  },
  time: {
    justNow: '剛剛',
    minutesAgo: '{n} 分鐘前',
    hoursAgo: '{n} 小時前',
    daysAgo: '{n} 天前',
  },
  imageInvalid: '無法讀取這張圖片，請改用 JPG、PNG 或 WebP。',
  currency: '{amount} 元',
  theme: {
    toDark: '切換為深色模式',
    toLight: '切換為淺色模式',
  },
  language: {
    label: '語言',
    'zh-TW': '繁體中文',
    en: 'English',
  },
}
