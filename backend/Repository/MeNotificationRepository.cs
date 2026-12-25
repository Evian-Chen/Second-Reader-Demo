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
using backend.Service.Email;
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
        private readonly NotificationEmailOutbox? _emails;
        /// <param name="emails">沒有設定寄信時不會註冊，為 null</param>
        public MeNotificationRepository(ApplicationDBContext context, NotificationEmailOutbox? emails = null)
        {
            _emails = emails;
            _context = context;
        }

        private async Task<NotificationDto> AddAsync(NotificationType type, Guid receiverId, (Guid Id, string AccountId)? actor, object? parameters)
        {
            var notification = new Notification
            {
                ReceiverId = receiverId,
                ActorId = actor?.Id,
                NotificationType = type,
                ParamsJson = parameters == null ? "{}" : JsonConvert.SerializeObject(parameters, ParamSettings),
            };
            var created = await _context.Notifications.AddAsync(notification);
            _emails?.Add(type, notification.Id);
            return created.Entity.ToDtoFromModel(actor?.AccountId);
        }

        private async Task<(string Title, Guid SellerId, string SellerAccountId)> LoadBookAsync(Guid? userBookId)
        {
            var row = await _context.UserBooks.AsNoTracking()
                .Where(b => b.Id == userBookId)
                .Select(b => new { b.Book!.Title, SellerId = b.AppUser!.Id, Seller = b.AppUser.AccountId })
                .FirstOrDefaultAsync()
                ?? throw new NotFoundException(ErrorCodes.BookNotFound, "Book not found, can not send notification.");
            return (row.Title, row.SellerId, row.Seller);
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
            return await AddAsync(NotificationType.OrderCreated, buyer.Id, null, new { orderId, bookTitles = titles });
        }

        public async Task<NotificationDto> CreateOrderRequestAsync(AppUser buyer, Guid? userBookId, Guid? orderItemId = null)
        {
            var (title, sellerId, _) = await LoadBookAsync(userBookId);
            return await AddAsync(NotificationType.OrderRequest, sellerId, (buyer.Id, buyer.AccountId),
                new { orderItemId, userBookId, bookTitle = title, buyerAccountId = buyer.AccountId });
        }

        private async Task<NotificationDto> NotifyBuyerAsync(NotificationType type, AppUser buyer, Guid? userBookId, Guid? orderItemId)
        {
            var (title, sellerId, seller) = await LoadBookAsync(userBookId);
            return await AddAsync(type, buyer.Id, (sellerId, seller),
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
            var (title, sellerId, _) = await LoadBookAsync(userBookId);
            return await AddAsync(NotificationType.OrderCompletedByBuyer, sellerId, (buyer.Id, buyer.AccountId),
                new { orderItemId, userBookId, bookTitle = title, buyerAccountId = buyer.AccountId });
        }

        // ===== 排隊 / 購物車 =====
        public async Task<NotificationDto> CreateWaitlistAcceptedAsync(AppUser user, Guid? userBookId)
        {
            var (title, _, _) = await LoadBookAsync(userBookId);
            return await AddAsync(NotificationType.WaitlistAccepted, user.Id, null, new { userBookId, bookTitle = title });
        }

        public async Task<NotificationDto> CreateWaitlistCanceledAsync(AppUser user, Guid? userBookId)
        {
            var (title, _, _) = await LoadBookAsync(userBookId);
            // 通知被取消排隊的人（不是賣家）
            return await AddAsync(NotificationType.WaitlistCanceled, user.Id, null, new { userBookId, bookTitle = title });
        }

        public async Task<NotificationDto> CreateCartItemExpiredAsync(AppUser user, Guid? userBookId)
        {
            var (title, _, _) = await LoadBookAsync(userBookId);
            return await AddAsync(NotificationType.CartItemExpired, user.Id, null, new { userBookId, bookTitle = title });
        }

        public Task<NotificationDto> CreateWelcomeMessageAsync(AppUser user)
            => AddAsync(NotificationType.WelcomeMsg, user.Id, null, null);

        // ===== 按讚 / 追蹤 =====
        public async Task<NotificationDto?> NotifyPostLikedAsync(AppUser liker, Guid postId)
        {
            var post = await _context.ReadingPosts.AsNoTracking()
                .Where(p => p.Id == postId)
                .Select(p => new { p.Title, p.AuthorId })
                .FirstOrDefaultAsync();
            if (post == null || post.AuthorId == liker.Id) return null;

            // 取消再按讚不會洗版：同一個人對同一篇只通知一次
            var key = JsonConvert.SerializeObject(new { postId });
            var already = await _context.Notifications.AnyAsync(n =>
                n.ReceiverId == post.AuthorId && n.ActorId == liker.Id
                && n.NotificationType == NotificationType.PostLiked
                && EF.Functions.JsonContains(n.ParamsJson, key));
            if (already) return null;

            return await AddAsync(NotificationType.PostLiked, post.AuthorId, (liker.Id, liker.AccountId), new { postId, postTitle = post.Title });
        }

        public async Task<NotificationDto?> NotifyUserFollowedAsync(AppUser follower, AppUser followed)
        {
            if (follower.Id == followed.Id) return null;
            var already = await _context.Notifications.AnyAsync(n =>
                n.ReceiverId == followed.Id && n.ActorId == follower.Id
                && n.NotificationType == NotificationType.UserFollowed);
            if (already) return null;
            return await AddAsync(NotificationType.UserFollowed, followed.Id, (follower.Id, follower.AccountId),
                new { followerAccountId = follower.AccountId });
        }

        // ===== 留言 =====
        public async Task<NotificationDto> InformPostCreaterNewCommentAsync(AppUser commenter, Guid postId, Guid? commentId = null)
        {
            var post = await _context.ReadingPosts.AsNoTracking()
                .Where(p => p.Id == postId)
                .Select(p => new { p.Title, p.AuthorId })
                .FirstOrDefaultAsync()
                ?? throw new NotFoundException(ErrorCodes.PostNotFound, "No such post.");
            return await AddAsync(NotificationType.InformPostCreaterNewComment, post.AuthorId, (commenter.Id, commenter.AccountId),
                new { postId, postTitle = post.Title, commentId });
        }

        public async Task<NotificationDto> InformCommentCreaterNewCommentAsync(AppUser commenter, Guid rootCommentId, Guid? commentId = null)
        {
            var root = await _context.Comments.AsNoTracking()
                .Where(c => c.Id == rootCommentId)
                .Select(c => new { c.PostId, c.AuthorId })
                .FirstOrDefaultAsync()
                ?? throw new NotFoundException(ErrorCodes.CommentNotFound, "No such root comment.");
            return await AddAsync(NotificationType.InformRootCommentCreaterNewComment, root.AuthorId, (commenter.Id, commenter.AccountId),
                new { postId = root.PostId, rootCommentId, commentId });
        }

        // ===== 讀取 / 已讀 =====
        public async Task<List<NotificationDto>> GetNotificationAsync(bool unReadOnly, AppUser user, int pageNum = 1, int pageSize = 20)
        {
            pageNum = Math.Max(1, pageNum);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var query = _context.Notifications.AsNoTracking().Include(n => n.Actor).Where(n => n.ReceiverId == user.Id);
            if (unReadOnly) query = query.Where(n => n.UnRead);
            var result = await query.OrderByDescending(n => n.CreatedAt).ThenBy(n => n.Id)
                .Skip((pageNum - 1) * pageSize).Take(pageSize).ToListAsync();
            return [.. result.Select(n => n.ToDtoFromModel())];
        }

        public async Task<NotificationDto?> GetNotificationByIdAsync(AppUser user, Guid id)
        {
            var n = await _context.Notifications.AsNoTracking().Include(c => c.Actor)
                .FirstOrDefaultAsync(c => c.Id == id && c.ReceiverId == user.Id);
            return n?.ToDtoFromModel();
        }

        public async Task<NotificationDto?> MarkReadAsync(AppUser user, Guid id)
        {
            // 條件式更新：已讀的不會被改寫 ReadAt（冪等）
            await _context.Notifications
                .Where(n => n.Id == id && n.ReceiverId == user.Id && n.UnRead)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.UnRead, false).SetProperty(n => n.ReadAt, DateTime.UtcNow));
            return await GetNotificationByIdAsync(user, id);
        }

        public async Task ReadAllAsync(AppUser user)
        {
            await _context.Notifications
                .Where(n => n.ReceiverId == user.Id && n.UnRead)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.UnRead, false).SetProperty(n => n.ReadAt, DateTime.UtcNow));
        }
    }
}
