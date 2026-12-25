using backend.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Domain.StateMachines;
using backend.Dto.Cart;
using backend.Dto.Order;
using backend.Enums;
using backend.Interface;
using backend.Mapper;
using backend.Service;
using backend.Model;
using backend.Util;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Repository
{
    public class MeCartRepository : IMeCartRepository
    {
        private readonly ApplicationDBContext _context;
        private readonly IMeNotificationRepository _notiRepo;
        private readonly TimeProvider _time;
        private readonly CartOptions _options;
        public MeCartRepository(ApplicationDBContext context, IMeNotificationRepository notiRepo, TimeProvider time, IOptions<CartOptions> options)
        {
            _context = context;
            _notiRepo = notiRepo;
            _time = time;
            _options = options.Value;
        }

        private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

        private IQueryable<Cart> CartQueryForDisplay()
        {
            return _context.Carts
                .Include(c => c.AppUser)
                .Include(c => c.CartItems)
                    .ThenInclude(ci => ci.UserBook)
                        .ThenInclude(ub => ub!.AppUser)
                .Include(c => c.CartItems)
                    .ThenInclude(ci => ci.UserBook)
                        .ThenInclude(ub => ub!.Book)
                .Include(c => c.CartItems)
                    .ThenInclude(ci => ci.UserBook)
                        .ThenInclude(ub => ub!.SellerPayMethods)
                .Include(c => c.CartItems)
                    .ThenInclude(ci => ci.UserBook)
                        .ThenInclude(ub => ub!.SellerDeliveryMethods);
        }

        private IQueryable<CartItem> CartItemForDisplay()
        {
            return _context.CartItems
                .Include(ci => ci.UserBook).ThenInclude(ub => ub!.AppUser)
                .Include(ci => ci.UserBook).ThenInclude(ub => ub!.Book)
                .Include(ci => ci.UserBook).ThenInclude(ub => ub!.SellerPayMethods)
                .Include(ci => ci.UserBook).ThenInclude(ub => ub!.SellerDeliveryMethods);
        }

        /// <summary>
        /// 取得使用者的購物車，沒有就建立（每位使用者只有一個，由 Cart.UserId 唯一索引保證）。
        /// 用 INSERT ... ON CONFLICT DO NOTHING，兩個請求同時建立也不會丟唯一衝突
        /// （在交易裡丟錯會讓整個 Postgres 交易失效，所以不能靠 catch）。
        /// </summary>
        private async Task<Cart> GetOrCreateCartAsync(AppUser user)
        {
            var cart = await _context.Carts.FirstOrDefaultAsync(c => c.UserId == user.Id);
            if (cart != null) return cart;

            var now = DateTime.UtcNow;
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $@"INSERT INTO ""Cart"" (""Id"", ""CreatedAt"", ""UpdatedAt"", ""UserId"") VALUES ({Guid.NewGuid()}, {now}, {now}, {user.Id}) ON CONFLICT (""UserId"") DO NOTHING");
            return await _context.Carts.FirstAsync(c => c.UserId == user.Id);
        }

        public async Task<CartItemListingDto?> AddItemToCartByIdAsync(AppUser user, Guid userBookId, bool fromWaitlistOrPromotion = false)
        {
            // 重新從資料庫讀（不追蹤），確保檢查用的是最新狀態
            var userBook = await _context.UserBooks.AsNoTracking()
                                    .Include(ub => ub.AppUser)
                                    .FirstOrDefaultAsync(ub => ub.Id == userBookId)
                                    ?? throw new NotFoundException(ErrorCodes.BookNotFound, "Book not found.");
            if (userBook.AppUser!.Id == user.Id) throw new ConflictException(ErrorCodes.CartCannotAddOwnBook, "User can not add their own book to the cart.");

            var cart = await GetOrCreateCartAsync(user);

            // 防重複加入（idempotent）：已經在自己的購物車就直接回傳
            var existing = await CartItemForDisplay().FirstOrDefaultAsync(ci => ci.CartId == cart.Id && ci.UserBookId == userBookId);
            if (existing != null) return existing.ToCartItemListingFromCartItem();

            if (userBook.UserBookStatus != UserBookStatus.Listed)
            {
                var reserved = userBook.UserBookStatus is UserBookStatus.Reserved or UserBookStatus.WaitForConfirmation;
                throw reserved
                    ? new ConflictException(ErrorCodes.CartBookReservedByOthers, "Book is reserved by others.")
                    : new ConflictException(ErrorCodes.CartBookNotListed, "Can not add a book that is not listed.");
            }

            if (!fromWaitlistOrPromotion)
            {
                var anyoneWaiting = await _context.Waitlists.AnyAsync(w =>
                    w.UserBookId == userBookId && w.WaitlistStatus == WaitlistStatus.Waiting);
                if (anyoneWaiting)
                    throw new ConflictException(ErrorCodes.CartWaitlistInProgress, "Can not add to cart while others are in the waitlist.");
            }

            return await _context.RunInTransactionAsync(async () =>
            {
                // 條件式更新 Listed → Reserved：同時兩個人加入時，只有一個會成功，另一個得到 409
                await _context.TransitionUserBookAsync(userBookId, UserBookStatus.Listed, UserBookStatus.Reserved);

                var now = UtcNow;
                var cartItem = new CartItem
                {
                    CartId = cart.Id,
                    UserBookId = userBookId,
                    LockedAt = now,
                    ExpiredAt = now + _options.ReservationDuration  // 對商品上鎖（遞補者也是全新的保留期限）
                };
                _context.CartItems.Add(cartItem);
                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException ex) when (ex.IsUniqueViolation())
                {
                    // CartItem.UserBookId 唯一索引：最後一道防線
                    throw new ConflictException(ErrorCodes.CartBookReservedByOthers, "Book is reserved by others.");
                }

                // 回傳 listing dto（再查一次把 navigation 載齊）
                var created = await CartItemForDisplay().FirstAsync(ci => ci.Id == cartItem.Id);
                return (CartItemListingDto?)created.ToCartItemListingFromCartItem();
            });
        }

        /// <summary>
        /// 把一個購物車項目放回架上：移除項目、書 Reserved → Listed，並結束持有人因遞補而取得的排隊紀錄
        /// （狀態變成 Canceled，之後可以立即重新排隊）。不負責遞補下一位。
        /// </summary>
        private async Task ReleaseCartItemAsync(CartItem item)
        {
            var fromStatus = item.UserBook!.UserBookStatus;
            var userBookId = item.UserBookId;
            var holderId = item.Cart!.UserId;

            _context.CartItems.Remove(item);
            await _context.SaveChangesAsync();
            await _context.TransitionUserBookAsync(userBookId, fromStatus, UserBookStatus.Listed);

            var holderEntry = await _context.Waitlists.FirstOrDefaultAsync(w => w.UserBookId == userBookId && w.WaiterId == holderId);
            if (holderEntry != null && holderEntry.WaitlistStatus == WaitlistStatus.Accepted)
            {
                WaitlistStateMachine.Instance.EnsureTransition(holderEntry.WaitlistStatus, WaitlistStatus.Canceled);
                holderEntry.WaitlistStatus = WaitlistStatus.Canceled;
                await _context.SaveChangesAsync();
            }
        }

        public async Task<CartItemListingDto?> ReleaseOrPromoteAsync(Guid userBookId)
        {
            return await _context.RunInTransactionAsync(async () =>
            {
                // 1. 如果這本書還在某個購物車裡（買家移除 / 清空 / 逾期），先釋放它
                var item = await CartItemForDisplay().Include(ci => ci.Cart)
                    .FirstOrDefaultAsync(ci => ci.UserBookId == userBookId);
                if (item != null) await ReleaseCartItemAsync(item);

                // 2. 書必須已經在架上（Listed）才能遞補；賣家拒絕的情況在呼叫前就已轉回 Listed
                var status = await _context.UserBooks.AsNoTracking()
                    .Where(ub => ub.Id == userBookId)
                    .Select(ub => (UserBookStatus?)ub.UserBookStatus)
                    .FirstOrDefaultAsync();
                if (status != UserBookStatus.Listed) return null;

                // 3. 有人排隊就遞補；沒人排隊就維持 Listed
                return await PromoteNextWaiterAsync(userBookId);
            });
        }

        private async Task<CartItemListingDto?> PromoteNextWaiterAsync(Guid userBookId)
        {
            return await _context.RunInTransactionAsync(async () =>
            {
                // 依排隊時間取第一位仍在等待的人
                var waitlist = await _context.Waitlists.Include(w => w.AppUser)
                    .Where(w => w.UserBookId == userBookId && w.WaitlistStatus == WaitlistStatus.Waiting)
                    .OrderBy(w => w.CreatedAt)
                    .FirstOrDefaultAsync();
                if (waitlist == null) return null;

                // 1. 加入等待者的購物車（條件式更新，只有一個遞補者會成功；保留期限重新計算）
                // 2. 通知等待者
                var nextBuyer = waitlist.AppUser!;
                var listing = await AddItemToCartByIdAsync(nextBuyer, userBookId, fromWaitlistOrPromotion: true);
                await _notiRepo.CreateWaitlistAcceptedAsync(nextBuyer, userBookId);

                WaitlistStateMachine.Instance.EnsureTransition(waitlist.WaitlistStatus, WaitlistStatus.Accepted);
                waitlist.WaitlistStatus = WaitlistStatus.Accepted;
                await _context.SaveChangesAsync();
                return listing;
            });
        }

        public async Task<CartItemListingDto?> DeleteItemFromCartByIdAsync(AppUser user, Guid userBookId)
        {
            return await _context.RunInTransactionAsync(async () =>
            {
                var cart = await _context.Carts.FirstOrDefaultAsync(c => c.UserId == user.Id);
                if (cart == null) return null;

                var item = await CartItemForDisplay().FirstOrDefaultAsync(i => i.UserBookId == userBookId && i.CartId == cart.Id);
                if (item == null) return null;

                var dto = item.ToCartItemListingFromCartItem();

                // 釋放這本書；移出後如果有人在排隊，遞補給下一位
                await ReleaseOrPromoteAsync(userBookId);
                return dto;
            });
        }

        public async Task<CartDto> GetCartAsync(AppUser user)
        {
            // 多數時候購物車已存在：先直接讀，沒有才建立，省一趟資料庫往返
            var cart = await CartQueryForDisplay().AsNoTracking().FirstOrDefaultAsync(c => c.UserId == user.Id);
            if (cart == null)
            {
                await GetOrCreateCartAsync(user);
                cart = await CartQueryForDisplay().AsNoTracking().FirstAsync(c => c.UserId == user.Id);
            }
            return cart.ToCartDtoFromCart();
        }

        public async Task<OrderDto> CreateOrderAsync(AppUser user, CheckoutCartDto checkoutDto)
        {
            // 整個結帳在單一交易內：任何一筆失敗整筆回滾
            return await _context.RunInTransactionAsync(async () =>
            {
                var cart = await CartQueryForDisplay().FirstOrDefaultAsync(c => c.UserId == user.Id);

                if (cart == null || cart.CartItems.Count == 0) throw new ConflictException(ErrorCodes.CartEmpty, "Cart is empty.");
                var now = UtcNow;
                if (cart.CartItems.Any(c => c.ExpiredAt < now)) throw new ConflictException(ErrorCodes.CartItemExpired, "Cart item(s) expired.");

                // 建立 order，並先驗證所有項目（價格、付款 / 收貨方式在這一刻取快照）
                var order = new Order
                {
                    Buyer = user,
                    BuyerId = user.Id,
                    Note = checkoutDto.Note?.Trim() ?? string.Empty,
                    OrderItems = []
                };
                var orderItems = new List<OrderItem>();
                foreach (var item in cart.CartItems)
                {
                    if (item.UserBook!.UserBookStatus != UserBookStatus.Reserved)
                        throw new ConflictException(ErrorCodes.BookStatusChanged, $"Book {item.UserBookId} is no longer reserved for this cart.");

                    var orderItem = item.ToOrderItemFromCartItem();
                    orderItem.OrderItemStatus = OrderItemStatus.Pending;

                    // 買家選擇付款與收費方式
                    if (!checkoutDto.BookMethodsPair.TryGetValue(item.UserBookId, out var methods))
                        throw new BadRequestException(ErrorCodes.CheckoutMethodMissing, $"Pay/delivery method is missing for book {item.UserBookId}.");
                    var paymethod = methods.PaymentMethod;
                    var deliveryMethod = methods.DeliveryMethod;

                    if (!item.UserBook.SellerPayMethods.Any(pm => pm.PayMethod == paymethod)) throw new BadRequestException(ErrorCodes.CheckoutPayMethodNotAllowed, "Pay method is not offered by the seller.");
                    if (!item.UserBook.SellerDeliveryMethods.Any(dm => dm.DeliveryMethod == deliveryMethod)) throw new BadRequestException(ErrorCodes.CheckoutDeliveryMethodNotAllowed, "Delivery method is not offered by the seller.");

                    orderItem.BuyerPayMethodSnapshot = paymethod;
                    orderItem.BuyerDeliveryMethodSnapshot = deliveryMethod;

                    order.OrderItems.Add(orderItem);
                    orderItems.Add(orderItem);
                    order.TotalAmount += orderItem.Price;
                }

                await _context.Orders.AddAsync(order);
                await _context.SaveChangesAsync();

                // 條件式更新 Reserved → WaitForConfirmation；任何一本失敗就丟 409，整筆交易回滾
                foreach (var item in cart.CartItems)
                {
                    await _context.TransitionUserBookAsync(item.UserBookId, UserBookStatus.Reserved, UserBookStatus.WaitForConfirmation);
                }

                // 移除目前的購物車
                _context.CartItems.RemoveRange(cart.CartItems);
                _context.Carts.Remove(cart);

                // 寄送通知給買家和賣家
                await _notiRepo.CreateOrderCreatedAsync(user, order.Id);
                foreach (var book in orderItems)
                {
                    await _notiRepo.CreateOrderRequestAsync(user, book.UserBookId, book.Id);  // 賣家通知帶 orderItemId，前端導向 /sales
                }
                await _context.SaveChangesAsync();
                return order.ToOrderDtoFromOrder();
            });
        }

        public async Task<CartDto?> DeleteAllCartAsync(AppUser user)
        {
            return await _context.RunInTransactionAsync(async () =>
            {
                var cart = await CartQueryForDisplay().FirstOrDefaultAsync(c => c.UserId == user.Id);
                if (cart == null) return null;

                var dto = cart.ToCartDtoFromCart();  // 清空前的內容
                var items = cart.CartItems.ToList();

                // 逐本釋放；有人在等待的書會通知並直接加入那人的購物車
                foreach (var item in items)
                {
                    await ReleaseOrPromoteAsync(item.UserBookId);
                }
                return dto;
            });
        }
    }
}
