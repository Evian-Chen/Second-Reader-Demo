using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using backend.Dto.Notification;
using backend.Model;

namespace backend.Interface
{
    /// <summary>
    /// 建立通知的方法只會 Add 到 DbContext，不會 SaveChanges（由呼叫端的交易一起儲存）。
    /// 通知只存類型與參數，文案與導向連結由前端依語系組出。
    /// </summary>
    public interface IMeNotificationRepository
    {
        Task<List<NotificationDto>> GetNotificationAsync(bool unReadOnly, AppUser user, int pageNum = 1, int pageSize = 20);
        /// <summary>讀取單筆（不改變已讀狀態；標記已讀請用 <see cref="MarkReadAsync"/>）</summary>
        Task<NotificationDto?> GetNotificationByIdAsync(AppUser user, Guid id);
        /// <summary>標記單筆已讀（冪等）；不是自己的通知回傳 null</summary>
        Task<NotificationDto?> MarkReadAsync(AppUser user, Guid id);
        Task ReadAllAsync(AppUser user);

        // 買家結帳：買家收到「訂單成立」，賣家每本書各收到一則「被下單」（含 orderItemId）
        Task<NotificationDto> CreateOrderCreatedAsync(AppUser buyer, Guid? orderId);
        Task<NotificationDto> CreateOrderRequestAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null);
        // 賣家處理：通知買家（actor = 賣家）
        Task<NotificationDto> CreateOrderAcceptedAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null);
        Task<NotificationDto> CreateOrderRejectedAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null);
        Task<NotificationDto> CompleteOrderItemFromSellerAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null);
        // 買家確認收貨：通知賣家（actor = 買家）
        Task<NotificationDto> CompleteOrderItemFromBuyerAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null);

        Task<NotificationDto> CreateWaitlistAcceptedAsync(AppUser user, Guid? userBookId);
        Task<NotificationDto> CreateWaitlistCanceledAsync(AppUser user, Guid? userBookId);
        Task<NotificationDto> CreateCartItemExpiredAsync(AppUser user, Guid? userBookId);
        Task<NotificationDto> CreateWelcomeMessageAsync(AppUser user);

        /// <summary>有人對貼文按讚 → 通知作者（自己按自己、同一個人對同一篇重複按讚不會再通知）；貼文不存在時回傳 null</summary>
        Task<NotificationDto?> NotifyPostLikedAsync(AppUser liker, Guid postId);
        /// <summary>有人追蹤你 → 通知被追蹤者（同一個人重複追蹤不會再通知）；回傳 null 代表略過</summary>
        Task<NotificationDto?> NotifyUserFollowedAsync(AppUser follower, AppUser followed);
        /// <summary>有人在貼文底下留言 → 通知貼文作者</summary>
        Task<NotificationDto> InformPostCreaterNewCommentAsync(AppUser commenter, Guid postId, Guid? commentId = null);
        /// <summary>有人回覆留言 → 通知主留言作者</summary>
        Task<NotificationDto> InformCommentCreaterNewCommentAsync(AppUser commenter, Guid rootCommentId, Guid? commentId = null);
    }
}
