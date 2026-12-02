using backend.Util;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace backend.Data
{
    /// <summary>
    /// 給 <c>dotnet ef</c> 使用：讀取 repo 根目錄 .env 的 DATABASE_URL（直連），不需啟動整個應用程式。
    /// </summary>
    public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDBContext>
    {
        public ApplicationDBContext CreateDbContext(string[] args)
        {
            EnvFile.LoadFromParents(Directory.GetCurrentDirectory());
            var options = new DbContextOptionsBuilder<ApplicationDBContext>()
                .UseNpgsql(DatabaseUrl.ResolveDirect())
                .Options;
            return new ApplicationDBContext(options);
        }
    }
}
