using backend.Data;
using backend.Enums;
using backend.Model;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace backend.Tests.Support;

/// <summary>
/// 與正式環境相同的模型，但跑在 SQLite in-memory。
/// 差異（只影響測試，不影響正式資料庫）：
/// 1. xmin 並發權杖（<c>UserBook.Version</c>）在 SQLite 不存在，改成普通欄位。
/// 2. <c>ContactGrant</c> 的 check constraint 比較 Guid：Postgres 依位元組比較，SQLite 依文字比較，順序不同，所以移除。
/// </summary>
public sealed class SqliteDbContext(DbContextOptions<ApplicationDBContext> options) : ApplicationDBContext(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<UserBook>().Property(ub => ub.Version)
            .IsConcurrencyToken(false).ValueGeneratedNever();

        var grant = (IMutableEntityType)builder.Entity<ContactGrant>().Metadata;
        grant.RemoveCheckConstraint("CK_ContactGrant_Ordered");
    }
}

/// <summary>一個測試一個資料庫。同一個測試內可以開多個 context（模擬不同請求）共用同一份資料。</summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;

    public TestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        using var ctx = NewContext();
        ctx.Database.EnsureCreated();
    }

    public ApplicationDBContext NewContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDBContext>()
            .UseSqlite(_connection)
            .Options;
        return new SqliteDbContext(options);
    }

    public void Dispose() => _connection.Dispose();

    // ===== 種子資料 =====
    private static int _counter;

    public static AppUser NewUser(string? accountId = null)
    {
        var n = Interlocked.Increment(ref _counter);
        var id = accountId ?? $"user{n}";
        return new AppUser
        {
            ClerkUserId = $"clerk_{id}",
            AccountId = id,
            Email = $"{id}@example.com",
        };
    }

    public AppUser AddUser(string? accountId = null, bool withProfile = false)
    {
        var user = NewUser(accountId);
        if (withProfile) user.UserProfile = new UserProfile { DisplayName = user.AccountId, UserId = user.Id };
        using var ctx = NewContext();
        ctx.AppUsers.Add(user);
        ctx.SaveChanges();
        return user;
    }

    public Book AddBook(string? title = null, string? isbn = null)
    {
        var n = Interlocked.Increment(ref _counter);
        var book = new Book
        {
            Title = title ?? $"Book {n}",
            ISBN = isbn ?? $"978{n:D10}",
            Author = "Author",
        };
        using var ctx = NewContext();
        ctx.Books.Add(book);
        ctx.SaveChanges();
        return book;
    }

    /// <summary>賣家上架一本書（預設 Listed，現金 + 面交）。</summary>
    public UserBook AddUserBook(AppUser seller, Book? book = null, UserBookStatus status = UserBookStatus.Listed, int price = 100)
    {
        book ??= AddBook();
        var ub = new UserBook
        {
            BookId = book.Id,
            BookCondition = BookCondition.Good,
            Price = price,
            UserBookStatus = status,
        };
        ub.SellerPayMethods.Add(new UserBookPayMethod { UserBookId = ub.Id, PayMethod = PayMethod.Cash });
        ub.SellerDeliveryMethods.Add(new UserBookDeliveryMethod { UserBookId = ub.Id, DeliveryMethod = DeliveryMethod.FaceToFace });
        using var ctx = NewContext();
        ctx.Attach(seller);
        ub.AppUser = seller;
        ctx.UserBooks.Add(ub);
        ctx.SaveChanges();
        return ub;
    }

    public UserBookStatus StatusOf(Guid userBookId)
    {
        using var ctx = NewContext();
        return ctx.UserBooks.AsNoTracking().Where(u => u.Id == userBookId).Select(u => u.UserBookStatus).Single();
    }
}
