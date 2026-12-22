using System.ComponentModel.DataAnnotations;
using backend.Dto.Book;
using backend.Dto.Comment;
using backend.Dto.ReadingPost;
using backend.Dto.UserBook;
using backend.Enums;
using backend.Exceptions;
using backend.Model;
using backend.Repository;
using backend.Service;
using backend.Tests.Support;
using backend.Util;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.Tests.Data;

/// <summary>Phase 11：列表過濾 / 排序 / 分頁、上架回報略過項目、驗證。</summary>
public class ListAndUploadTests
{
    private static BooksRepository Books(Services s) => new(s.Ctx, s.Waitlist);
    private static AppUserService Users(Services s) => new(s.Ctx, null!, s.Notifications, NullLogger<AppUserService>.Instance);

    private static UploadUserBooksDto Upload(string isbn, string title = "T") => new()
    {
        Price = 100,
        BookCondition = BookCondition.Good,
        SellerPayMethods = [PayMethod.Cash],
        SellerDeliveryMethods = [DeliveryMethod.FaceToFace],
        Book = new UserBookSummaryDto { ISBN = isbn, Title = title, Author = "A" },
    };

    // ===== 列表 =====

    [Fact]
    public async Task Market_list_shows_only_listed_books_newest_first_and_pages_without_overlap()
    {
        using var db = new TestDb();
        var seller = db.AddUser();
        var listed = Enumerable.Range(0, 3).Select(_ => db.AddUserBook(seller)).ToList();
        foreach (var status in new[] { UserBookStatus.Drafted, UserBookStatus.Delisted, UserBookStatus.Reserved, UserBookStatus.Completed })
            db.AddUserBook(seller, status: status);
        using var s = new Services(db);

        var first = await Books(s).GetAllAsync(1, 2);
        var second = await Books(s).GetAllAsync(2, 2);

        var ids = first.Concat(second).Select(b => b.UserBookId).ToList();
        Assert.Equal(listed.AsEnumerable().Reverse().Select(b => b.Id), ids);
        Assert.All(first, b => Assert.Equal(seller.AccountId, b.SellerAccountId));
    }

    [Fact]
    public async Task A_sellers_shelf_shows_every_status_only_to_the_seller()
    {
        using var db = new TestDb();
        var seller = db.AddUser(); var visitor = db.AddUser();
        db.AddUserBook(seller);
        db.AddUserBook(seller, status: UserBookStatus.Delisted);
        using var s = new Services(db);
        var repo = Books(s);
        var all = new UserBookStatusFilterDto();
        var delisted = new UserBookStatusFilterDto { Status = UserBookStatus.Delisted };

        Assert.Equal(2, (await repo.GetBooksByAccountIdAsync(seller.AccountId, all, s.User(seller))).Count);
        Assert.Single(await repo.GetBooksByAccountIdAsync(seller.AccountId, all, s.User(visitor)));
        Assert.Single(await repo.GetBooksByAccountIdAsync(seller.AccountId, all, null));
        Assert.Empty(await repo.GetBooksByAccountIdAsync(seller.AccountId, delisted, null));   // 不能用篩選條件繞過
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData(" ab ", "ab")]
    [InlineData("愛", "愛")]
    public void Search_keywords_are_trimmed_and_single_cjk_characters_are_allowed(string? input, string? expected)
        => Assert.Equal(expected, SearchKeyword.Validate(input));

    [Fact]
    public void Search_keywords_that_are_too_short_or_too_long_are_rejected()
    {
        Assert.Equal(ErrorCodes.SearchKeywordTooShort, Assert.Throws<BadRequestException>(() => SearchKeyword.Validate("a")).Code);
        Assert.Equal(ErrorCodes.ValidationError, Assert.Throws<BadRequestException>(() => SearchKeyword.Validate(new string('a', 201))).Code);
    }

    // ===== 上架 =====

    [Fact]
    public async Task Upload_reports_skipped_items_and_shares_one_catalog_entry_per_isbn()
    {
        using var db = new TestDb();
        var alice = db.AddUser(); var bob = db.AddUser();
        using (var s = new Services(db)) await Users(s).CreateUserBookAsync([Upload("978-0-441-01359-3")], s.User(alice));

        using var s2 = new Services(db);
        var again = await Users(s2).CreateUserBookAsync(
            [Upload("9780441013593", "dup"), Upload("9789573317248"), Upload("978 957 331 724 8", "twice")], s2.User(alice));
        using var s3 = new Services(db);
        var other = await Users(s3).CreateUserBookAsync([Upload("9780441013593")], s3.User(bob));

        Assert.Single(again.Created);
        Assert.Equal(
            [(SkippedUploadDto.AlreadyListed, "9780441013593"), (SkippedUploadDto.DuplicateInRequest, "9789573317248")],
            again.Skipped.Select(x => (x.Reason, x.ISBN)));
        Assert.Single(other.Created);
        using var ctx = db.NewContext();
        Assert.Equal(2, await ctx.Books.CountAsync());
        Assert.Equal(3, await ctx.UserBooks.CountAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    public async Task Upload_without_a_usable_isbn_is_rejected_and_nothing_is_created(string isbn)
    {
        using var db = new TestDb();
        var seller = db.AddUser();
        using var s = new Services(db);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            Users(s).CreateUserBookAsync([Upload("9780441013593"), Upload(isbn)], s.User(seller)));

        Assert.Equal(ErrorCodes.BookIsbnInvalid, ex.Code);
        using var ctx = db.NewContext();
        Assert.Empty(ctx.UserBooks);
        Assert.Empty(ctx.Books);
    }

    // ===== 訂單 / 銷售 =====

    [Fact]
    public async Task Sales_are_matched_by_seller_id_not_by_account_name()
    {
        using var db = new TestDb();
        var seller = db.AddUser(); var buyer = db.AddUser();
        var ub = db.AddUserBook(seller, status: UserBookStatus.WaitForConfirmation);
        using (var ctx = db.NewContext())
        {
            var order = new Order { BuyerId = buyer.Id };
            order.OrderItems.Add(new OrderItem { UserBookId = ub.Id, SellerId = seller.Id, SellerAccountIdSnapshot = "stale_name" });
            ctx.Orders.Add(order);
            ctx.SaveChanges();
        }
        using var s = new Services(db);

        var sale = Assert.Single(await s.Sales.GetSaleItemsByStatusAsync(s.User(seller), null));

        Assert.Equal(ub.Id, sale.UserBookId);
        Assert.Empty(await s.Sales.GetSaleItemsByStatusAsync(s.User(buyer), null));
    }

    // ===== DTO 驗證 =====

    private static bool Valid(object dto) =>
        Validator.TryValidateObject(dto, new ValidationContext(dto), new List<ValidationResult>(), validateAllProperties: true);

    [Fact]
    public void Posts_and_comments_reject_blank_or_oversized_input()
    {
        Assert.True(Valid(new CreateReadingPostDto { Title = "t", Content = "c", Rating = 5 }));
        Assert.False(Valid(new CreateReadingPostDto { Title = "   ", Content = "c", Rating = 5 }));
        Assert.False(Valid(new CreateReadingPostDto { Title = new string('t', 201), Content = "c", Rating = 5 }));
        Assert.False(Valid(new CreateReadingPostDto { Title = "t", Content = "c", Rating = 6 }));
        Assert.False(Valid(new CreateCommentDto { Content = "   " }));
        Assert.False(Valid(new CreateCommentDto { Content = new string('c', 2001) }));
        Assert.False(Valid(new UploadUserBooksDto { Price = -1 }));
        Assert.False(Valid(new UpdateUserBookDto { Price = -1 }));
        Assert.False(Valid(new UserBookSummaryDto { Title = new string('t', 201) }));
    }
}
