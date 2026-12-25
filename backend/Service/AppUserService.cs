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

        public async Task<UploadUserBooksResultDto> CreateUserBookAsync(List<UploadUserBooksDto> uploadDtos, AppUser appUser)
        {
            // 先整批驗證，避免做到一半才失敗
            var items = uploadDtos.Select(dto => (Dto: dto, Isbn: Util.Isbn.Normalize(dto.Book.ISBN))).ToList();
            if (items.Any(i => i.Isbn.Length is < 10 or > 20))
                throw new BadRequestException(ErrorCodes.BookIsbnInvalid, "Every book needs a valid ISBN.");

            return await _context.RunInTransactionAsync(async () =>
            {
                var result = new UploadUserBooksResultDto();
                var created = new List<UserBook>();
                var seen = new HashSet<string>();

                foreach (var (dto, isbn) in items)
                {
                    void Skip(string reason) => result.Skipped.Add(new SkippedUploadDto { ISBN = isbn, Title = dto.Book.Title, Reason = reason });

                    if (!seen.Add(isbn)) { Skip(SkippedUploadDto.DuplicateInRequest); continue; }

                    // 同一個使用者不允許上傳同本書兩次
                    if (await _context.UserBooks.AnyAsync(u => u.AppUser!.Id == appUser.Id && u.Book!.ISBN == isbn))
                    {
                        Skip(SkippedUploadDto.AlreadyListed);
                        continue;
                    }

                    var book = await GetOrCreateBookAsync(dto, isbn);

                    var model = dto.ToUserBookModelFromUpload();
                    model.AppUser = appUser;
                    model.UserBookStatus = Enums.UserBookStatus.Listed;
                    model.Book = book;
                    _context.UserBooks.Add(model);
                    created.Add(model);
                }

                await _context.SaveChangesAsync();
                result.Created = created.Select(u => u.ToUserBookSummaryDto()).ToList();
                return result;
            });
        }

        /// <summary>
        /// 取得或建立書目。用 ON CONFLICT DO NOTHING：兩個賣家同時上架同一個新 ISBN 時，
        /// 晚到的一方直接讀到先建立的那筆（在交易裡丟唯一衝突會讓整個 Postgres 交易失效，不能靠 catch）。
        /// </summary>
        private async Task<Book> GetOrCreateBookAsync(UploadUserBooksDto dto, string isbn)
        {
            var existing = await _context.Books.FirstOrDefaultAsync(b => b.ISBN == isbn);
            if (existing != null) return existing;

            var model = dto.Book.ToBookModelDto();
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $@"INSERT INTO ""Book"" (""Id"", ""Title"", ""ISBN"", ""Author"", ""Description"", ""BookCategory"") VALUES ({model.Id}, {model.Title}, {isbn}, {model.Author}, {model.Description}, {(int)model.BookCategory}) ON CONFLICT (""ISBN"") DO NOTHING");
            return await _context.Books.FirstAsync(b => b.ISBN == isbn);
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

        /// <summary>Clerk 沒有提供 email 時的佔位地址，不能寄信</summary>
        public const string PlaceholderEmailDomain = "@no-email.invalid";
        private static string PlaceholderEmail(string clerkUserId) => clerkUserId + PlaceholderEmailDomain;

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