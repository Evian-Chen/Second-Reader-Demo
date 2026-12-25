using Npgsql;

namespace backend.Util
{
    /// <summary>
    /// 將 <c>postgresql://user:pass@host/db?sslmode=require</c> 形式的 URL（Neon 等服務提供）轉成 Npgsql 連線字串。
    /// </summary>
    public static class DatabaseUrl
    {
        public static string ToNpgsqlConnectionString(string url)
        {
            // 已經是 Npgsql 連線字串（Host=...）就原樣回傳
            if (!url.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }

            var uri = new Uri(url);
            var userInfo = uri.UserInfo.Split(':', 2);
            var query = System.Web.HttpUtility.ParseQueryString(uri.Query);

            var builder = new NpgsqlConnectionStringBuilder
            {
                Host = uri.Host,
                Port = uri.Port > 0 ? uri.Port : 5432,
                Database = uri.AbsolutePath.TrimStart('/'),
                Username = Uri.UnescapeDataString(userInfo[0]),
                Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
                SslMode = ParseSslMode(query["sslmode"]),
                Timeout = 30,           // Neon 免費方案閒置會休眠，第一次連線需要喚醒
                CommandTimeout = 30,
                // 建一條新連線要來回好幾趟（TCP、TLS、驗證），所以盡量重用；
                // 但要比 Neon 的 5 分鐘自動休眠早一點關掉，才不會拿到已經被伺服器切斷的連線。
                ConnectionIdleLifetime = 240,
            };

            // 連線池端點（PgBouncer transaction mode）不需要、也不適合在歸還連線時送 DISCARD ALL
            if (uri.Host.Contains("-pooler.", StringComparison.OrdinalIgnoreCase))
                builder.NoResetOnClose = true;

            if (string.Equals(query["channel_binding"], "require", StringComparison.OrdinalIgnoreCase))
                builder.ChannelBinding = ChannelBinding.Require;

            return builder.ConnectionString;
        }

        private static SslMode ParseSslMode(string? value) => value?.ToLowerInvariant() switch
        {
            "disable" => SslMode.Disable,
            "prefer" => SslMode.Prefer,
            "verify-ca" => SslMode.VerifyCA,
            "verify-full" => SslMode.VerifyFull,
            _ => SslMode.Require,
        };

        /// <summary>
        /// 取得連線字串。優先順序：設定檔 / user-secrets 的 ConnectionStrings:DefaultConnection，
        /// 其次環境變數 DATABASE_URL_POOLED（或 DATABASE_URL_POOL；執行時走連線池），最後 DATABASE_URL（直連）。
        /// </summary>
        public static string Resolve(IConfiguration configuration)
        {
            var configured = configuration.GetConnectionString("DefaultConnection");
            if (!string.IsNullOrWhiteSpace(configured)) return ToNpgsqlConnectionString(configured);

            var url = PooledUrl() ?? Environment.GetEnvironmentVariable("DATABASE_URL");
            if (string.IsNullOrWhiteSpace(url))
            {
                throw new InvalidOperationException(
                    "No database connection configured. Set ConnectionStrings:DefaultConnection, or DATABASE_URL / DATABASE_URL_POOLED (e.g. in a .env file).");
            }
            return ToNpgsqlConnectionString(url);
        }

        private static string? PooledUrl() =>
            Environment.GetEnvironmentVariable("DATABASE_URL_POOLED")
            ?? Environment.GetEnvironmentVariable("DATABASE_URL_POOL");

        /// <summary>
        /// 設計階段（dotnet ef migrations / database update）使用直連網址，避免連線池（PgBouncer）影響 migration。
        /// </summary>
        public static string ResolveDirect()
        {
            var url = Environment.GetEnvironmentVariable("DATABASE_URL") ?? PooledUrl();
            if (string.IsNullOrWhiteSpace(url))
                throw new InvalidOperationException("DATABASE_URL is not set (put it in the repo-root .env file).");
            return ToNpgsqlConnectionString(url);
        }
    }
}
