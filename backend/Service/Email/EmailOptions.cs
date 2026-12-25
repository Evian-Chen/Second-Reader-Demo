namespace backend.Service.Email
{
    /// <summary>
    /// 寄信設定。正式環境設定 Email__BrevoApiKey 與 Email__FromAddress 後才會寄信，沒設定就只有站內通知。
    /// </summary>
    public class EmailOptions
    {
        public const string SectionName = "Email";

        public string BrevoApiKey { get; set; } = string.Empty;
        /// <summary>寄件地址，必須是在 Brevo 驗證過的寄件者</summary>
        public string FromAddress { get; set; } = string.Empty;
        public string FromName { get; set; } = "黑白冊 Second Reader";
        /// <summary>信中連結的網站網址</summary>
        public string SiteUrl { get; set; } = "http://localhost:5173";
        /// <summary>開發 / 測試用：不寄出，改成把信存成 JSON 檔放在這個資料夾（只在 Development 有效）</summary>
        public string PickupDirectory { get; set; } = string.Empty;

        public bool UseBrevo => BrevoApiKey.Length > 0 && FromAddress.Length > 0;
    }
}
