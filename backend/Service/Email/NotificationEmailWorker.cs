using backend.Data;
using backend.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Newtonsoft.Json.Linq;

namespace backend.Service.Email
{
    /// <summary>
    /// 把通知寄成 email。在背景執行：寄信慢或失敗都不影響使用者的操作。
    /// 只在有通知時才查資料庫，沒有定期輪詢，資料庫才能正常休眠。
    /// </summary>
    public class NotificationEmailWorker(
        NotificationEmailQueue queue, IServiceScopeFactory scopes, IOptions<EmailOptions> options, TimeProvider time, ILogger<NotificationEmailWorker> logger)
        : BackgroundService
    {
        private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10)];

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var ids in queue.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await ProcessAsync(ids, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Failed to process {Count} notification email(s).", ids.Count);
                }
            }
        }

        /// <summary>寄出一批通知；同一位收件人的同類通知合併成一封（例如一次結帳買了同一位賣家的多本書）</summary>
        public async Task ProcessAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
        {
            using var scope = scopes.CreateScope();
            var rows = await scope.ServiceProvider.GetRequiredService<ApplicationDBContext>().Notifications.AsNoTracking()
                .Where(n => ids.Contains(n.Id) && n.Receiver!.EmailNotificationsEnabled)
                .OrderBy(n => n.CreatedAt)
                .Select(n => new { n.NotificationType, n.ReceiverId, n.Receiver!.Email, Actor = n.Actor!.AccountId, n.ParamsJson })
                .ToListAsync(cancellationToken);
            if (rows.Count == 0) return;

            var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
            foreach (var group in rows.GroupBy(r => (r.ReceiverId, r.NotificationType, r.Actor)))
            {
                var email = group.First().Email;
                if (email.EndsWith(AppUserService.PlaceholderEmailDomain, StringComparison.OrdinalIgnoreCase)) continue;  // 沒有真正的信箱

                var titles = group.Select(r => (string?)JObject.Parse(r.ParamsJson)["bookTitle"]).OfType<string>().ToList();
                var message = NotificationEmailTemplate.Build(group.Key.NotificationType, email, group.Key.Actor, titles, options.Value.SiteUrl);
                await SendWithRetryAsync(sender, message, group.Key.NotificationType, cancellationToken);
            }
        }

        private async Task SendWithRetryAsync(IEmailSender sender, EmailMessage message, NotificationType type, CancellationToken cancellationToken)
        {
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    await sender.SendAsync(message, cancellationToken);
                    logger.LogInformation("Sent {Type} email.", type);  // 不記收件人（個資）
                    return;
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    var transient = ex is HttpRequestException or OperationCanceledException or EmailSendException { Transient: true };
                    if (!transient || attempt >= RetryDelays.Length)
                    {
                        logger.LogError(ex, "Failed to send {Type} email.", type);
                        return;
                    }
                    await Task.Delay(RetryDelays[attempt], time, cancellationToken);
                }
            }
        }
    }
}
