using backend.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Domain.StateMachines;
using backend.Util;
using backend.Dto.Cart;
using backend.Dto.Me;
using backend.Dto.Waitlist;
using backend.Enums;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using Microsoft.EntityFrameworkCore;

namespace backend.Repository
{
    public class WaitlistRepository : IWaitlistRepository
    {
        private readonly ApplicationDBContext _context;
        private readonly IMeNotificationRepository _notiRepo;
        private readonly IMeCartRepository _cartRepo;
        public WaitlistRepository(ApplicationDBContext context, IMeNotificationRepository notiRepo, IMeCartRepository cartRepo)
        {
            _context = context;
            _notiRepo = notiRepo;
            _cartRepo = cartRepo;
        }

        public async Task<Waitlist?> AddOrRemoveWaitlistAsync(Guid userBookId, bool addToWaitlist, AppUser user)
        {
            var existing = await _context.Waitlists.FirstOrDefaultAsync(w => w.UserBookId == userBookId && w.WaiterId == user.Id);
            if (addToWaitlist)
            {
                var userBook = await _context.UserBooks.AsNoTracking().Include(ub => ub.AppUser).FirstOrDefaultAsync(ub => ub.Id == userBookId)
                    ?? throw new NotFoundException(ErrorCodes.BookNotFound, "UserBook not found.");
                if (userBook.AppUser?.Id == user.Id) throw new ConflictException(ErrorCodes.WaitlistOwnBook, "Can not wait for your own book.");
                // 只有書被別人預約（在購物車或等待賣家確認）時才能排隊；上架中沒人預約就該直接加入購物車
                if (userBook.UserBookStatus == UserBookStatus.Listed)
                    throw new ConflictException(ErrorCodes.WaitlistBookAvailable, "The book is available. Add it to the cart directly instead of queueing.");
                if (userBook.UserBookStatus is not (UserBookStatus.Reserved or UserBookStatus.WaitForConfirmation))
                    throw new ConflictException(ErrorCodes.WaitlistBookNotListed, "Can only queue for a book that is reserved by someone else.");

                // 加入等待清單
                if (existing != null && existing.WaitlistStatus == WaitlistStatus.Waiting) throw new ConflictException(ErrorCodes.WaitlistAlreadyWaiting, "User is already waiting.");
                else if (existing != null && existing.WaitlistStatus == WaitlistStatus.Rejected) throw new ConflictException(ErrorCodes.WaitlistRejected, "User was rejected by the seller.");
                else if (existing != null)
                {
                    // Canceled / Accepted（之前遞補過又離開）：重新排隊，排在隊伍最後
                    WaitlistStateMachine.Instance.EnsureTransition(existing.WaitlistStatus, WaitlistStatus.Waiting);
                    existing.WaitlistStatus = WaitlistStatus.Waiting;
                    existing.CreatedAt = DateTime.UtcNow;
                }
                else
                {
                    var waitlist = new Waitlist
                    {
                        UserBookId = userBookId,
                        WaiterId = user.Id,
                        AppUser = user,
                        WaitlistStatus = WaitlistStatus.Waiting
                    };
                    var saved = await _context.Waitlists.AddAsync(waitlist);
                    existing = saved.Entity;
                }

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException ex) when (ex.IsUniqueViolation())
                {
                    // (UserBookId, WaiterId) 唯一索引：同時送出兩次加入排隊
                    throw new ConflictException(ErrorCodes.WaitlistAlreadyWaiting, "User is already waiting.");
                }
                return existing;
            }
            else
            {
                if (existing == null) throw new NotFoundException(ErrorCodes.WaitlistNotFound, "Waitlist entry not found.");
                if (existing.WaitlistStatus == WaitlistStatus.Canceled) return existing;  // 已取消，冪等
                if (existing.WaitlistStatus == WaitlistStatus.Accepted)
                    throw new ConflictException(ErrorCodes.WaitlistInvalidStatus, "The book is already in your cart. Remove it from the cart instead.");

                WaitlistStateMachine.Instance.EnsureTransition(existing.WaitlistStatus, WaitlistStatus.Canceled);
                existing.WaitlistStatus = WaitlistStatus.Canceled;
                await _context.SaveChangesAsync();
                return existing;
            }
        }

        public async Task<List<Waitlist>> GetAllByBookIdAsync(Guid userBookId)
        {
            var waitlist = await _context.Waitlists.Include(w => w.AppUser).Where(w => w.UserBookId == userBookId)
                .OrderBy(w => w.CreatedAt).ThenBy(w => w.Id).AsNoTracking().ToListAsync();
            return waitlist;
        }

        public Task<CartItemListingDto?> ProcessNextInWaitlistAsync(AppUser formerBuyer, AppUser seller, Guid userBookId)
        {
            // 釋放與遞補邏輯集中在 IMeCartRepository.ReleaseOrPromoteAsync（會加入呼叫端已開啟的交易）
            return _cartRepo.ReleaseOrPromoteAsync(userBookId);
        }

        public async Task<List<UserDto>?> RemoveWaitlistAsync(Guid userBookId)
        {
            // 只取消仍在等待的人；已遞補 / 已取消 / 已被拒絕的紀錄不動，也不重複通知
            var waitlists = await _context.Waitlists.Include(w => w.AppUser)
                .Where(w => w.UserBookId == userBookId && w.WaitlistStatus == WaitlistStatus.Waiting)
                .ToListAsync();
            if (waitlists.Count == 0) return null;

            List<UserDto> users = [];
            foreach (var waiter in waitlists)
            {
                WaitlistStateMachine.Instance.EnsureTransition(waiter.WaitlistStatus, WaitlistStatus.Canceled);
                waiter.WaitlistStatus = WaitlistStatus.Canceled;
                var user = waiter.AppUser!;
                users.Add(user.ToUserDto());
                await _notiRepo.CreateWaitlistCanceledAsync(user, userBookId);
            }
            await _context.SaveChangesAsync();
            return users;
        }

        public async Task<List<MyWaitlistEntryDto>> GetMyWaitingBooksAsync(AppUser user)
        {
            var entries = await _context.Waitlists
                .AsNoTracking()
                .Where(w => w.WaiterId == user.Id && w.WaitlistStatus == WaitlistStatus.Waiting)
                .OrderByDescending(w => w.CreatedAt)
                .ToListAsync();
            if (entries.Count == 0) return new List<MyWaitlistEntryDto>();

            var ids = entries.Select(e => e.UserBookId).Distinct().ToList();
            var userBooks = await _context.UserBooks
                .AsNoTracking()
                .Include(ub => ub.Book)
                .Include(ub => ub.AppUser)
                .Where(ub => ids.Contains(ub.Id))
                .ToListAsync();
            var byId = userBooks.ToDictionary(ub => ub.Id);

            var list = new List<MyWaitlistEntryDto>();
            foreach (var w in entries)
            {
                if (!byId.TryGetValue(w.UserBookId, out var ub) || ub.Book == null || ub.AppUser == null) continue;
                list.Add(new MyWaitlistEntryDto
                {
                    UserBookId = w.UserBookId,
                    QueuedAt = w.CreatedAt,
                    Book = ub.ToUserBookSummaryDto()
                });
            }
            return list;
        }
    }
}