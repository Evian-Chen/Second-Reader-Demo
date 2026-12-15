using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace backend.Util
{
    public static class Accounts
    {
        public const string System = "System";

        /// <summary>AccountId 格式：小寫英數、底線、點，3–30 字。</summary>
        public const string AccountIdPattern = @"^[a-z0-9_.]{3,30}\z";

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