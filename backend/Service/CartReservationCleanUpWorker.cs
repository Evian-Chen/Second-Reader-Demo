using backend.Interface;
using Microsoft.Extensions.Options;

namespace backend.Service
{
    /// <summary>
    /// 定期呼叫 <see cref="ICartExpiryService"/> 清理逾期購物車。
    /// 只有 <c>Cart:EnableExpiryWorker=true</c> 時才會註冊（見 Program.cs）。
    /// </summary>
    public class CartReservationCleanUpWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly TimeProvider _time;
        private readonly CartOptions _options;
        private readonly ILogger<CartReservationCleanUpWorker> _logger;

        public CartReservationCleanUpWorker(
            IServiceScopeFactory scopeFactory,
            TimeProvider time,
            IOptions<CartOptions> options,
            ILogger<CartReservationCleanUpWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _time = time;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var interval = _options.ExpiryCheckInterval > TimeSpan.Zero ? _options.ExpiryCheckInterval : TimeSpan.FromMinutes(10);
            _logger.LogInformation("Cart expiry worker started; checking every {Interval}.", interval);

            using var timer = new PeriodicTimer(interval, _time);
            // 先跑一次再等：主機休眠期間逾期的項目，醒來就會處理
            do
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var service = scope.ServiceProvider.GetRequiredService<ICartExpiryService>();
                    await service.ProcessExpiredAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "CartReservationCleanUpWorker iteration failed.");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
