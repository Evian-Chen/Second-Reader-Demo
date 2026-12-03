namespace backend.Service
{
    /// <summary>購物車相關設定（appsettings 的 "Cart" 區段）。</summary>
    public class CartOptions
    {
        public const string SectionName = "Cart";

        /// <summary>書放進購物車（或排隊遞補進購物車）後的保留時間，逾期未結帳就釋出。預設 24 小時。</summary>
        public TimeSpan ReservationDuration { get; set; } = TimeSpan.FromHours(24);

        /// <summary>背景 worker 檢查逾期購物車項目的間隔。預設 10 分鐘。</summary>
        public TimeSpan ExpiryCheckInterval { get; set; } = TimeSpan.FromMinutes(10);

        /// <summary>是否啟用逾期清理 worker。預設關閉，測試完成後再開。</summary>
        public bool EnableExpiryWorker { get; set; } = false;

        /// <summary>每次檢查最多處理幾筆逾期項目（剩下的下一輪處理）。</summary>
        public int ExpiryBatchSize { get; set; } = 200;
    }
}
