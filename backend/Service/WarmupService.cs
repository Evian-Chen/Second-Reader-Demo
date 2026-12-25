using backend.Data;
using backend.Mapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Service
{
    /// <summary>
    /// 啟動後在背景暖機：建立 EF 模型、喚醒資料庫並打開第一條連線、下載 Clerk 的簽章金鑰。
    /// 主機休眠後被喚醒時，這些工作和第一個請求同時進行，不必等請求走到那一步才開始。
    /// 失敗只記 log，不影響服務（之後的請求會自己重試）。
    /// </summary>
    public class WarmupService(IServiceScopeFactory scopes, IOptionsMonitor<JwtBearerOptions> jwt, IConfiguration config, ILogger<WarmupService> logger)
        : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.WhenAll(
            RunAsync("database", async () =>
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDBContext>();
                await db.ReadingPosts.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id).Take(1)
                    .ToDtoQuery(db, Guid.Empty).AsNoTracking().ToListAsync(stoppingToken);
            }),
            RunAsync("auth", async () =>
            {
                if (config.GetValue<bool>("Auth:UseDevFakeAuth")) return;
                var manager = jwt.Get(JwtBearerDefaults.AuthenticationScheme).ConfigurationManager;
                if (manager != null) await manager.GetConfigurationAsync(stoppingToken);
            }));

        private async Task RunAsync(string name, Func<Task> work)
        {
            await Task.Yield();  // 不要卡住主機啟動
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                await work();
                logger.LogInformation("Warmup {Name} done in {ElapsedMs:0} ms", name, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Warmup {Name} failed.", name);
            }
        }
    }
}
