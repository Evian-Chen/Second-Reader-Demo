using System;
using backend.Exceptions;
using Npgsql;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Dto.Book;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using Microsoft.EntityFrameworkCore;

namespace backend.Service
{
    public class AppUserService : IAppUserService
    {
        private readonly ApplicationDBContext _context;
        private readonly IAppUserRepository _userRepo;
        private readonly IMeNotificationRepository _notiRepo;
        private readonly ILogger<AppUserService> _logger;
        public AppUserService(ApplicationDBContext context, IAppUserRepository userRepo, IMeNotificationRepository notiRepo, ILogger<AppUserService> logger)
        {
            _logger = logger;
            _context = context;
            _userRepo = userRepo;
            _notiRepo = notiRepo;
        }

        public async Task<List<UserBook>> CreateUserBookAsync(List<UploadUserBooksDto> uploadDtos, AppUser appUser)
        {
            var userBooksModels = new List<UserBook>();
            foreach (var dto in uploadDtos)
            {
                // 同一個使用者不允許上傳同本書兩次
                var existing = await _context.UserBooks.Include(u => u.AppUser).Where(u => u.AppUser!.AccountId == appUser.AccountId && u.Book!.ISBN == dto.Book.ISBN).FirstOrDefaultAsync();
                if (existing != null) continue;

                // 確認所有要新增的書都存在 Books 資料表
                var book = await _context.Books.FirstOrDefaultAsync(b => b.ISBN == dto.Book.ISBN);
                if (book == null)
                {
                    var bookModel = dto.Book.ToBookModelDto();
                    book = _context.Books.Add(bookModel).Entity;
                }

                var model = dto.ToUserBookModelFromUpload();
                model.AppUser = appUser;
                model.UserBookStatus = Enums.UserBookStatus.Listed;
                model.Book = book;

                userBooksModels.Add(model);
            }
            await _context.UserBooks.AddRangeAsync(userBooksModels);
            await _context.SaveChangesAsync();

            return userBooksModels;
        }

        public async Task<AppUser> EnsureLocalUserAsync(string clerkUserId, string? email)
        {
            email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();

            var user = await _context.AppUsers.Include(u => u.UserProfile).FirstOrDefaultAsync(x => x.ClerkUserId == clerkUserId);
            if (user != null)
            {
                await SyncEmailAsync(user, email);
                return user;
            }

            // 建立使用者。AccountId 是隨機字串（使用者首次設定個人資料時可選擇是否更改，之後鎖定）。
            // 並發的第一次請求或隨機碼碰撞會觸發唯一索引衝突，重試即可。
            for (var attempt = 0; attempt < 5; attempt++)
            {
                var newUser = new AppUser
                {
                    ClerkUserId = clerkUserId,
                    AccountId = Util.Random.RandomStringGenerator(15),
                    Email = email ?? PlaceholderEmail(clerkUserId),
                };
                _context.AppUsers.Add(newUser);
                await _notiRepo.CreateWelcomeMessageAsync(newUser);

                try
                {
                    await _context.SaveChangesAsync();
                    return newUser;
                }
                catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg)
                {
                    _context.ChangeTracker.Clear();

                    // 別的並發請求已經建立了同一個 Clerk 使用者
                    var existing = await _context.AppUsers.Include(u => u.UserProfile).FirstOrDefaultAsync(x => x.ClerkUserId == clerkUserId);
                    if (existing != null) return existing;

                    // Email 已被其他本地帳號使用 → 這次改用佔位 email，之後由 SyncEmail 嘗試同步
                    if (pg.ConstraintName?.Contains("Email", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        _logger.LogWarning("Clerk email already used by another local user; falling back to placeholder email.");
                        email = null;
                    }
                    // AccountId 碰撞：迴圈會重新產生
                }
            }

            throw new ConflictException(ErrorCodes.AccountProvisionFailed, "Unable to create the local user. Please retry.");
        }

        private static string PlaceholderEmail(string clerkUserId) => $"{clerkUserId}@no-email.invalid";

        private async Task SyncEmailAsync(AppUser user, string? email)
        {
            if (email == null || string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)) return;

            var taken = await _context.AppUsers.AnyAsync(u => u.Email == email && u.Id != user.Id);
            if (taken)
            {
                _logger.LogWarning("Cannot sync email for user {UserId}: email already used by another local user.", user.Id);
                return;
            }

            user.Email = email;
            user.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
    }
}