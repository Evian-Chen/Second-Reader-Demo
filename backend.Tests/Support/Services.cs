using backend.Data;
using backend.Dto.Notification;
using backend.Interface;
using backend.Model;
using backend.Repository;
using backend.Service;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace backend.Tests.Support;

/// <summary>
/// 一個「請求」的物件圖：一個 DbContext + 用它組出來的所有 Repository。
/// 同一個測試要模擬多個請求時，就建立多個 <see cref="Services"/>（共用同一個 <see cref="TestDb"/>）。
/// </summary>
public sealed class Services : IDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    public ApplicationDBContext Ctx { get; }
    public FakeTimeProvider Time { get; }
    public CartOptions Options { get; }
    public MeNotificationRepository Notifications { get; }
    public MeCartRepository Cart { get; }
    public WaitlistRepository Waitlist { get; }
    public MeSalesRepository Sales { get; }
    public MeOrderRepository Orders { get; }
    public CartExpiryService Expiry { get; }

    public Services(TestDb db, FakeTimeProvider? time = null, CartOptions? options = null)
    {
        Ctx = db.NewContext();
        Time = time ?? new FakeTimeProvider(Start);
        Options = options ?? new CartOptions();
        var opts = Microsoft.Extensions.Options.Options.Create(Options);

        Notifications = new MeNotificationRepository(Ctx);
        Cart = new MeCartRepository(Ctx, Notifications, Time, opts);
        Waitlist = new WaitlistRepository(Ctx, Notifications, Cart);
        Sales = new MeSalesRepository(Ctx, Notifications, Waitlist);
        Orders = new MeOrderRepository(Ctx, Notifications);
        Expiry = new CartExpiryService(Ctx, Cart, Notifications, Time, opts, NullLogger<CartExpiryService>.Instance);
    }

    /// <summary>從這個請求的 context 取得使用者（模擬 middleware 把使用者放進 HttpContext）。</summary>
    public AppUser User(AppUser user) =>
        Ctx.AppUsers.Include(u => u.UserProfile).First(u => u.Id == user.Id);

    public void Dispose() => Ctx.Dispose();
}

public static class DbAssert
{
    public static List<Notification> NotificationsFor(this TestDb db, AppUser user, Enums.NotificationType? type = null)
    {
        using var ctx = db.NewContext();
        var q = ctx.Notifications.AsNoTracking().Include(n => n.Actor).Where(n => n.ReceiverId == user.Id);
        if (type != null) q = q.Where(n => n.NotificationType == type);
        return q.OrderBy(n => n.CreatedAt).ToList();
    }
}

/// <summary>
/// 記錄呼叫、什麼都不寫入的通知實作。
/// 按讚通知使用 Postgres 專用的 jsonb 查詢（<c>JsonContains</c>），SQLite 跑不了，所以按讚相關測試改用這個。
/// </summary>
public sealed class RecordingNotifications : IMeNotificationRepository
{
    public List<(AppUser Liker, Guid PostId)> Likes { get; } = [];
    public NotificationDto? LikeResult { get; set; }

    public Task<NotificationDto?> NotifyPostLikedAsync(AppUser liker, Guid postId)
    {
        Likes.Add((liker, postId));
        return Task.FromResult(LikeResult);
    }

    private static Exception NotUsed() => new NotSupportedException("Not needed by this test.");
    public Task<List<NotificationDto>> GetNotificationAsync(bool unReadOnly, AppUser user, int pageNum = 1, int pageSize = 20) => throw NotUsed();
    public Task<NotificationDto?> GetNotificationByIdAsync(AppUser user, Guid id) => throw NotUsed();
    public Task<NotificationDto?> MarkReadAsync(AppUser user, Guid id) => throw NotUsed();
    public Task ReadAllAsync(AppUser user) => throw NotUsed();
    public Task<NotificationDto> CreateOrderCreatedAsync(AppUser buyer, Guid? orderId) => throw NotUsed();
    public Task<NotificationDto> CreateOrderRequestAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null) => throw NotUsed();
    public Task<NotificationDto> CreateOrderAcceptedAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null) => throw NotUsed();
    public Task<NotificationDto> CreateOrderRejectedAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null) => throw NotUsed();
    public Task<NotificationDto> CompleteOrderItemFromSellerAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null) => throw NotUsed();
    public Task<NotificationDto> CompleteOrderItemFromBuyerAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null) => throw NotUsed();
    public Task<NotificationDto> CreateWaitlistAcceptedAsync(AppUser user, Guid? userBookId) => throw NotUsed();
    public Task<NotificationDto> CreateWaitlistCanceledAsync(AppUser user, Guid? userBookId) => throw NotUsed();
    public Task<NotificationDto> CreateCartItemExpiredAsync(AppUser user, Guid? userBookId) => throw NotUsed();
    public Task<NotificationDto> CreateWelcomeMessageAsync(AppUser user) => throw NotUsed();
    public Task<NotificationDto?> NotifyUserFollowedAsync(AppUser follower, AppUser followed) => throw NotUsed();
    public Task<NotificationDto> InformPostCreaterNewCommentAsync(AppUser commenter, Guid postId, Guid? commentId = null) => throw NotUsed();
    public Task<NotificationDto> InformCommentCreaterNewCommentAsync(AppUser commenter, Guid rootCommentId, Guid? commentId = null) => throw NotUsed();
}
