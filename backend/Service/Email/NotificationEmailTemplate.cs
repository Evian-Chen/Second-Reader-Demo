using System.Net;
using backend.Enums;

namespace backend.Service.Email
{
    /// <summary>會寄信的通知與信件內容。只寄需要使用者處理或關心結果的類型，按讚、留言等只有站內通知。</summary>
    public static class NotificationEmailTemplate
    {
        private sealed record Copy(string Subject, string Intro, string Action, string Path);

        // {0} = 對方帳號
        private static readonly Dictionary<NotificationType, Copy> Copies = new()
        {
            [NotificationType.OrderRequest] = new("你有新的訂單", "@{0} 向你下單，請確認是否接受：", "查看我的銷售", "/orders?tab=sell"),
            [NotificationType.OrderAccepted] = new("賣家已接受你的訂單", "@{0} 接受了你的訂單，現在可以看到對方的聯絡方式：", "查看訂單", "/orders"),
            [NotificationType.OrderRejected] = new("賣家無法接受你的訂單", "@{0} 婉拒了你的訂單：", "查看訂單", "/orders"),
            [NotificationType.WaitlistAccepted] = new("你排隊的書輪到你了", "以下的書已經放進你的購物車，請在保留期限內結帳：", "前往購物車", "/cart"),
        };

        public static bool Supports(NotificationType type) => Copies.ContainsKey(type);

        public static EmailMessage Build(NotificationType type, string to, string? actorAccountId, IReadOnlyList<string> bookTitles, string siteUrl)
        {
            var copy = Copies[type];
            // 書名與帳號來自使用者，放進 HTML 前一律編碼
            static string E(string s) => WebUtility.HtmlEncode(s);
            var site = siteUrl.TrimEnd('/');
            var books = string.Concat(bookTitles.Select(t => $"<li>《{E(t)}》</li>"));
            var firstTitle = bookTitles.Count == 0 ? string.Empty : string.Join(' ', bookTitles[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            var subject = bookTitles.Count switch
            {
                0 => copy.Subject,
                1 => $"{copy.Subject}：《{firstTitle}》",
                _ => $"{copy.Subject}：《{firstTitle}》等 {bookTitles.Count} 本",
            };
            var html = $"""
                <!DOCTYPE html>
                <html lang="zh-Hant"><body style="margin:0;padding:24px;background:#f5f5f5;font-family:sans-serif;color:#1f2937">
                <div style="max-width:520px;margin:0 auto;padding:24px;background:#ffffff;border-radius:8px">
                <h1 style="margin:0 0 16px;font-size:20px">{E(copy.Subject)}</h1>
                <p>{E(string.Format(copy.Intro, actorAccountId ?? string.Empty))}</p>
                <ul>{books}</ul>
                <p style="margin:24px 0"><a href="{E(site + copy.Path)}" style="padding:10px 16px;border-radius:6px;background:#1f2937;color:#ffffff;text-decoration:none">{E(copy.Action)}</a></p>
                <p style="font-size:12px;color:#6b7280">這封信由黑白冊 Second Reader 自動寄出。不想再收到的話，可以到<a href="{E(site)}/me">個人頁</a>的「編輯個人檔案」關閉 email 通知。</p>
                </div></body></html>
                """;
            return new EmailMessage(to, subject, html);
        }
    }
}
