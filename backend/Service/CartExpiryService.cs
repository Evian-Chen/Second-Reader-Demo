using backend.Data;
using backend.Enums;
using backend.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Service
{
    /// <summary>
    /// 購物車逾期處理。每個逾期項目：移除項目 → 書回到 Listed → 有人排隊就遞補（遞補者得到新的保留期限），
    /// 沒人排隊就維持 Listed → 通知原買家逾期。釋放與遞補共用 <see cref="IMeCartRepository.ReleaseOrPromoteAsync"/>，
    /// 與買家移除、清空購物車、賣家拒絕的行為一致。
    /// </summary>
    public class CartExpiryService : ICartExpiryService
    {
        private readonly ApplicationDBContext _context;
        private readonly IMeCartRepository _cartRepo;
        private readonly IMeNotificationRepository _notiRepo;
        private readonly TimeProvider _time;
        private readonly CartOptions _options;
        private readonly ILogger<CartExpiryService> _logger;

        public CartExpiryService(
            ApplicationDBContext context,
            IMeCartRepository cartRepo,
            IMeNotificationRepository notiRepo,
            TimeProvider time,
            IOptions<CartOptions> options,
            ILogger<CartExpiryService> logger)
        {
            _context = context;
            _cartRepo = cartRepo;
            _notiRepo = notiRepo;
            _time = time;
            _options = options.Value;
            _logger = logger;
        }

        public async Task<int> ProcessExpiredAsync(CancellationToken cancellationToken = default)
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var ids = await _context.CartItems.AsNoTracking()
                .Where(ci => ci.ExpiredAt < now && ci.UserBook!.UserBookStatus == UserBookStatus.Reserved)
                .OrderBy(ci => ci.ExpiredAt)
                .Select(ci => ci.Id)
                .Take(Math.Max(1, _options.ExpiryBatchSize))
                .ToListAsync(cancellationToken);

            var processed = 0;
            foreach (var id in ids)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (await ExpireOneAsync(id, now)) processed++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // 單筆失敗（例如剛好被買家結帳搶先）只記 log 並跳過，不影響其他項目
                    _logger.LogWarning(ex, "Failed to expire cart item {CartItemId}; skipped.", id);
                    _context.ChangeTracker.Clear();
                }
            }

            if (processed > 0) _logger.LogInformation("Released {Count} expired cart item(s).", processed);
            return processed;
        }

        private Task<bool> ExpireOneAsync(Guid cartItemId, DateTime now) =>
            _context.RunInTransactionAsync(async () =>
            {
                // 交易內重新確認：項目還在、仍然逾期、書仍是 Reserved（可能已被買家結帳或移除）
                var item = await _context.CartItems
                    .Include(ci => ci.Cart).ThenInclude(c => c!.AppUser)
                    .Include(ci => ci.UserBook)
                    .FirstOrDefaultAsync(ci => ci.Id == cartItemId
                        && ci.ExpiredAt < now
                        && ci.UserBook!.UserBookStatus == UserBookStatus.Reserved);
                if (item == null) return false;

                var holder = item.Cart!.AppUser!;
                var userBookId = item.UserBookId;

                await _cartRepo.ReleaseOrPromoteAsync(userBookId);
                await _notiRepo.CreateCartItemExpiredAsync(holder, userBookId);
                await _context.SaveChangesAsync();
                return true;
            });
    }
}
