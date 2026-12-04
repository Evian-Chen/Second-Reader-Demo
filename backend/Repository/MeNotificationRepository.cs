using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Dto.Notification;
using backend.Enums;
using backend.Exceptions;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace backend.Repository
{
    /// <summary>
    /// 通知參數一覽（JSON 鍵為 camelCase；前端依 type 取用）：
    ///   OrderCreated                  : orderId, bookTitles[]
    ///   OrderRequest（賣家收）          : orderItemId, userBookId, bookTitle, buyerAccountId        actor=買家
    ///   OrderAccepted/Rejected/CompletedBySeller（買家收）
    ///                                 : orderItemId, userBookId, bookTitle, sellerAccountId       actor=賣家
    ///   OrderCompletedByBuyer（賣家收） : orderItemId, userBookId, bookTitle, buyerAccountId        actor=買家
    ///   WaitlistAccepted/WaitlistCanceled/CartItemExpired
    ///                                 : userBookId, bookTitle
    ///   InformPostCreaterNewComment   : postId, postTitle, commentId                              actor=留言者
    ///   InformRootCommentCreaterNewComment : postId, rootCommentId, commentId                       actor=回覆者
    ///   PostLiked                     : postId, postTitle                                       actor=按讚者
    ///   UserFollowed                  : followerAccountId                                       actor=追蹤者
    ///   WelcomeMsg                    : （無）
    /// </summary>
    public class MeNotificationRepository : IMeNotificationRepository
    {
        private static readonly JsonSerializerSettings ParamSettings = new()
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            NullValueHandling = NullValueHandling.Ignore,
        };

        private readonly ApplicationDBContext _context;
        public MeNotificationRepository(ApplicationDBContext context)
        {
            _context = context;
        }

        private async Task<NotificationDto> AddAsync(NotificationType type, string receiverAccountId, string? actorAccountId, object? parameters)
        {
            var notification = new Notification
            {
                ReceiverAccountId = receiverAccountId,
                ActorAccountId = actorAccountId ?? Util.Accounts.System,
                NotificationType = type,
                ParamsJson = parameters == null ? "{}" : JsonConvert.SerializeObject(parameters, ParamSettings),
            };
            var created = await _context.Notifications.AddAsync(notification);
            return created.Entity.ToDtoFromModel();
        }

        private async Task<(string Title, string SellerAccountId)> LoadBookAsync(Guid? userBookId)
        {
            var row = await _context.UserBooks.AsNoTracking()
                .Where(b => b.Id == userBookId)
                .Select(b => new { b.Book!.Title, Seller = b.AppUser!.AccountId })
                .FirstOrDefaultAsync()
                ?? throw new NotFoundException(ErrorCodes.BookNotFound, "Book not found, can not send notification.");
            return (row.Title, row.Seller);
        }

        // ===== 訂單 =====
        public async Task<NotificationDto> CreateOrderCreatedAsync(AppUser buyer, Guid? orderId)
        {
            var titles = await _context.OrderItems.AsNoTracking()
                .Where(oi => oi.OrderId == orderId)
                .Select(oi => oi.UserBook!.Book!.Title)
                .ToListAsync();
            if (titles.Count == 0)
                throw new NotFoundException(ErrorCodes.OrderNotFound, "Order not found, can not send notification.");
            return await AddAsync(NotificationType.OrderCreated, buyer.AccountId, null, new { orderId, bookTitles = titles });
        }

        public async Task<NotificationDto> CreateOrderRequestAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null)
        {
            var (title, seller) = await LoadBookAsync(userBookId);
            return await AddAsync(NotificationType.OrderRequest, seller, buyer.AccountId,
                new { orderItemId, userBookId, bookTitle = title, buyerAccountId = buyer.AccountId });
        }

        private async Task<NotificationDto> NotifyBuyerAsync(NotificationType type, AppUser buyer, Guid? userBookId, Guid? orderItemId)
        {
            var (title, seller) = await LoadBookAsync(userBookId);
            return await AddAsync(type, buyer.AccountId, seller,
                new { orderItemId, userBookId, bookTitle = title, sellerAccountId = seller });
        }

        public Task<NotificationDto> CreateOrderAcceptedAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null)
            => NotifyBuyerAsync(NotificationType.OrderAccepted, buyer, userBookId, orderItemId);

        public Task<NotificationDto> CreateOrderRejectedAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null)
            => NotifyBuyerAsync(NotificationType.OrderRejected, buyer, userBookId, orderItemId);

        public Task<NotificationDto> CompleteOrderItemFromSellerAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null)
            => NotifyBuyerAsync(NotificationType.OrderCompletedBySeller, buyer, userBookId, orderItemId);

        public async Task<NotificationDto> CompleteOrderItemFromBuyerAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null)
        {
            var (title, seller) = await LoadBookAsync(userBookId);
            return await AddAsync(NotificationType.OrderCompletedByBuyer, seller, buyer.AccountId,
                new { orderItemId, userBookId, bookTitle = title, buyerAccountId = buyer.AccountId });
        }

        // ===== 排隊 / 購物車 =====
        public async Task<NotificationDto> CreateWaitlistAcceptedAsync(AppUser user, Guid? userBookId)
        {
            var (title, _) = await LoadBookAsync(userBookId);
            return await AddAsync(NotificationType.WaitlistAccepted, user.AccountId, null, new { userBookId, bookTitle = title });
        }

        public async Task<NotificationDto> CreateWaitlistCanceledAsync(AppUser user, Guid? userBookId)
        {
            var (title, _) = await LoadBookAsync(userBookId);
            // 通知被取消排隊的人（不是賣家）
            return await AddAsync(NotificationType.WaitlistCanceled, user.AccountId, null, new { userBookId, bookTitle = title });
        }

        public async Task<NotificationDto> CreateCartItemExpiredAsync(AppUser user, Guid? userBookId)
        {
            var (title, _) = await LoadBookAsync(userBookId);
            return await AddAsync(NotificationType.CartItemExpired, user.AccountId, null, new { userBookId, bookTitle = title });
        }

        public Task<NotificationDto> CreateWelcomeMessageAsync(AppUser user)
            => AddAsync(NotificationType.WelcomeMsg, user.AccountId, null, null);

        // ===== 按讚 / 追蹤 =====
        public async Task<NotificationDto?> NotifyPostLikedAsync(AppUser liker, Guid postId)
        {
            var post = await _context.ReadingPosts.AsNoTracking()
                .Where(p => p.Id == postId)
                .Select(p => new { p.Title, p.AuthorId, Author = p.AppUser!.AccountId })
                .FirstOrDefaultAsync();
            if (post == null || post.AuthorId == liker.Id) return null;

            // 取消再按讚不會洗版：同一個人對同一篇只通知一次
            var key = JsonConvert.SerializeObject(new { postId });
            var already = await _context.Notifications.AnyAsync(n =>
                n.ReceiverAccountId == post.Author && n.ActorAccountId == liker.AccountId
                && n.NotificationType == NotificationType.PostLiked
                && EF.Functions.JsonContains(n.ParamsJson, key));
            if (already) return null;

            return await AddAsync(NotificationType.PostLiked, post.Author, liker.AccountId, new { postId, postTitle = post.Title });
        }

        public async Task<NotificationDto?> NotifyUserFollowedAsync(AppUser follower, AppUser followed)
        {
            if (follower.Id == followed.Id) return null;
            var already = await _context.Notifications.AnyAsync(n =>
                n.ReceiverAccountId == followed.AccountId && n.ActorAccountId == follower.AccountId
                && n.NotificationType == NotificationType.UserFollowed);
            if (already) return null;
            return await AddAsync(NotificationType.UserFollowed, followed.AccountId, follower.AccountId,
                new { followerAccountId = follower.AccountId });
        }

        // ===== 留言 =====
        public async Task<NotificationDto> InformPostCreaterNewCommentAsync(AppUser commenter, Guid postId, Guid? commentId = null)
        {
            var post = await _context.ReadingPosts.AsNoTracking()
                .Where(p => p.Id == postId)
                .Select(p => new { p.Title, Author = p.AppUser!.AccountId })
                .FirstOrDefaultAsync()
                ?? throw new NotFoundException(ErrorCodes.PostNotFound, "No such post.");
            return await AddAsync(NotificationType.InformPostCreaterNewComment, post.Author, commenter.AccountId,
                new { postId, postTitle = post.Title, commentId });
        }

        public async Task<NotificationDto> InformCommentCreaterNewCommentAsync(AppUser commenter, Guid rootCommentId, Guid? commentId = null)
        {
            var root = await _context.Comments.AsNoTracking()
                .Where(c => c.Id == rootCommentId)
                .Select(c => new { c.PostId, Author = c.Author.AccountId })
                .FirstOrDefaultAsync()
                ?? throw new NotFoundException(ErrorCodes.CommentNotFound, "No such root comment.");
            return await AddAsync(NotificationType.InformRootCommentCreaterNewComment, root.Author, commenter.AccountId,
                new { postId = root.PostId, rootCommentId, commentId });
        }

        // ===== 讀取 / 已讀 =====
        public async Task<List<NotificationDto>> GetNotificationAsync(bool unReadOnly, AppUser user, int pageNum = 1, int pageSize = 20)
        {
            pageNum = Math.Max(1, pageNum);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var query = _context.Notifications.AsNoTracking().Where(n => n.ReceiverAccountId == user.AccountId);
            if (unReadOnly) query = query.Where(n => n.UnRead);
            var result = await query.OrderByDescending(n => n.CreatedAt).ThenBy(n => n.Id)
                .Skip((pageNum - 1) * pageSize).Take(pageSize).ToListAsync();
            return [.. result.Select(n => n.ToDtoFromModel())];
        }

        public async Task<NotificationDto?> GetNotificationByIdAsync(AppUser user, Guid id)
        {
            var n = await _context.Notifications.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id && c.ReceiverAccountId == user.AccountId);
            return n?.ToDtoFromModel();
        }

        public async Task<NotificationDto?> MarkReadAsync(AppUser user, Guid id)
        {
            // 條件式更新：已讀的不會被改寫 ReadAt（冪等）
            await _context.Notifications
                .Where(n => n.Id == id && n.ReceiverAccountId == user.AccountId && n.UnRead)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.UnRead, false).SetProperty(n => n.ReadAt, DateTime.UtcNow));
            return await GetNotificationByIdAsync(user, id);
        }

        public async Task ReadAllAsync(AppUser user)
        {
            await _context.Notifications
                .Where(n => n.ReceiverAccountId == user.AccountId && n.UnRead)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.UnRead, false).SetProperty(n => n.ReadAt, DateTime.UtcNow));
        }
    }
}
