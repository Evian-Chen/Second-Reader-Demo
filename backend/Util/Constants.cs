using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace backend.Util
{
    public static class Constants
    {
        /// <summary>購物車保留時間（秒）：24 小時。Phase 6 會改為設定檔 CartOptions。</summary>
        public const int ExpiredTime = 24 * 60 * 60;
    }

    public static class Literals
    {
        public const string OrderCreatedTitle = "您的訂單已確認！";
        public const string OrderAcceptedTitle = "您的訂單已被接受！";
        public const string OrderRejectedTitle = "您的訂單已被拒絕！";
        public const string OrderRequestTitle = "有人下單您的書籍哦！";
        public const string OrderCompletedBySellerTitle = "您訂購的書籍已出貨！";
        public const string OrderCompletedByBuyerTitle = "已收到訂購的書籍！";
        public const string WaitlistCanceled = "您排隊的書已被取消！";
        public const string WaitlistAccepted = "您排隊的書已成功遞補！";
        public const string CartItemExpiredTitle = "您的購物車商品逾期！";
        public const string InformPostCreaterNewCommentTitle = "有人在您的貼文底下留言哦！";
        public const string InformRootCommentCreaterNewCommentTitle = "有人回覆您的留言哦！";
        public const string WelcomeMsg = "歡迎來到黑白冊！";
    }

    public static class Accounts
    {
        public const string System = "System";

        /// <summary>AccountId 格式：小寫英數、底線、點，3–30 字。</summary>
        public const string AccountIdPattern = @"^[a-z0-9_.]{3,30}$";

        /// <summary>不可被使用者註冊的 AccountId（路由、系統帳號等）。比對時不分大小寫。</summary>
        public static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
        {
            "system", "admin", "administrator", "root", "support", "api", "me", "user", "users",
            "search", "login", "logout", "book", "books", "post", "posts", "cart", "order", "orders",
            "sales", "notification", "notifications", "comment", "comments", "waitlist", "follow",
            "settings", "null", "undefined",
        };
    }
}