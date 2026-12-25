using backend.Dto.Book;
using backend.Enums;
using backend.Model;
using backend.Repository;
using backend.Tests.Support;

namespace backend.Tests.Data;

/// <summary>書籍頁一次取得的資料：書籍內容 + 登入者的收藏、購物車、排隊狀態。</summary>
public class BookDetailTests
{
    private static async Task<UserBookListingDetailDto> Detail(TestDb db, UserBook ub, AppUser? viewer)
    {
        using var s = new Services(db);
        return (await new BooksRepository(s.Ctx, s.Waitlist).GetDetailAsync(ub.Id, viewer))!;
    }

    private static (bool Saved, bool Cart, bool Queue) Mine(UserBookListingDetailDto d) => (d.SavedByMe, d.InMyCart, d.InMyQueue);

    [Fact]
    public async Task Includes_the_listing_and_the_book()
    {
        using var db = new TestDb();
        var seller = db.AddUser();
        var ub = db.AddUserBook(seller, db.AddBook("挪威的森林"), price: 180);

        var d = await Detail(db, ub, null);

        Assert.Equal((ub.Id, 180, UserBookStatus.Listed, seller.AccountId), (d.UserBookId, d.Price, d.UserBookStatus, d.SellerAccountId));
        Assert.Equal([PayMethod.Cash], d.SellerPayMethods);
        Assert.Equal([DeliveryMethod.FaceToFace], d.SellerDeliveryMethods);
        Assert.Equal(("挪威的森林", 180, seller.AccountId), (d.Book.Title, d.Book.Price, d.Book.SellerAccountId));
        Assert.Equal(0, d.WaitingCount);
    }

    [Fact]
    public async Task A_missing_book_is_null()
    {
        using var db = new TestDb(); using var s = new Services(db);
        Assert.Null(await new BooksRepository(s.Ctx, s.Waitlist).GetDetailAsync(Guid.NewGuid(), null));
    }

    [Fact]
    public async Task Each_viewer_sees_only_their_own_state()
    {
        using var db = new TestDb();
        var seller = db.AddUser(); var buyer = db.AddUser(); var waiter = db.AddUser(); var fan = db.AddUser();
        var ub = db.AddUserBook(seller);
        var other = db.AddUserBook(seller);
        using (var s = new Services(db))
        {
            await s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id);
            await s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, true, s.User(waiter));
            s.Ctx.SavedBooks.Add(new SavedBooks { UserId = fan.Id, UserBookId = ub.Id });
            await s.Ctx.SaveChangesAsync();
        }

        Assert.Equal((false, true, false), Mine(await Detail(db, ub, buyer)));
        Assert.Equal((false, false, true), Mine(await Detail(db, ub, waiter)));
        Assert.Equal((true, false, false), Mine(await Detail(db, ub, fan)));
        Assert.Equal((false, false, false), Mine(await Detail(db, ub, null)));
        Assert.Equal(1, (await Detail(db, ub, null)).WaitingCount);

        // 不會把別本書的狀態算進來
        foreach (var viewer in new[] { buyer, waiter, fan })
            Assert.Equal((false, false, false), Mine(await Detail(db, other, viewer)));
    }

    [Fact]
    public async Task Only_people_still_waiting_are_counted()
    {
        using var db = new TestDb();
        var seller = db.AddUser(); var former = db.AddUser(); var waiting = db.AddUser();
        var ub = db.AddUserBook(seller, status: UserBookStatus.Reserved);
        using (var ctx = db.NewContext())
        {
            ctx.Waitlists.Add(new Waitlist { UserBookId = ub.Id, WaiterId = former.Id, WaitlistStatus = WaitlistStatus.Canceled });
            ctx.Waitlists.Add(new Waitlist { UserBookId = ub.Id, WaiterId = waiting.Id, WaitlistStatus = WaitlistStatus.Waiting });
            ctx.SaveChanges();
        }

        var d = await Detail(db, ub, former);
        Assert.Equal(1, d.WaitingCount);
        Assert.False(d.InMyQueue);
    }
}
