using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace backend.Util
{
    public static class DbExceptionExtensions
    {
        /// <summary>是否為 Postgres 唯一索引 / 主鍵衝突（SQLSTATE 23505）。</summary>
        public static bool IsUniqueViolation(this DbUpdateException ex) =>
            ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
    }
}
