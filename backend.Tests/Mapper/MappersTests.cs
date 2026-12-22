using backend.Dto.Order;
using backend.Dto.ReadingPost;
using backend.Enums;
using backend.Mapper;
using backend.Model;

namespace backend.Tests.Mapper;

public class MappersTests
{
    private static AppUser User(string id = "alice", string email = "alice@example.com") => new()
    {
        AccountId = id,
        Email = email,
        InstagramAccount = "ig",
        ThreadsAccount = "th",
        UserProfile = new UserProfile { DisplayName = "Alice", Bio = "bio", FollowerCount = 3, FollowingCount = 4 },
    };

    // ===== 使用者 =====

    [Fact]
    public void Public_user_hides_contacts_unless_allowed_and_has_no_email()
    {
        var hidden = User().ToPublicUserDto(showContact: false, isFollowing: false);
        var shown = User().ToPublicUserDto(showContact: true, isFollowing: true);

        Assert.Null(hidden.InstagramAccount);
        Assert.Null(hidden.ThreadsAccount);
        Assert.Equal("ig", shown.InstagramAccount);
        Assert.Equal("th", shown.ThreadsAccount);
        Assert.True(shown.IsFollowing);
        Assert.Equal(3, shown.UserProfile!.FollowerCount);
    }

    [Fact]
    public void Public_user_without_a_profile_has_a_null_profile()
        => Assert.Null(new AppUser { AccountId = "x" }.ToPublicUserDto(true, false).UserProfile);

    [Fact]
    public void Own_user_dto_includes_the_email_and_profile()
    {
        var dto = User().ToUserDto();
        Assert.Equal("alice@example.com", dto.Email);
        Assert.Equal("Alice", dto.UserProfile!.DisplayName);
    }

    // ===== 留言 =====

    [Fact]
    public void Deleted_comment_content_is_blanked_in_the_dto()
    {
        var dto = new Comment { Content = "secret", IsDeleted = true }.FromCommentModelToCommentDto();
        Assert.Equal(string.Empty, dto.Content);
        Assert.True(dto.IsDeleted);
    }

    [Fact]
    public void Live_comment_keeps_its_content_and_thread_fields()
    {
        var root = Guid.NewGuid();
        var dto = new Comment { Content = "hi", RootId = root, Depth = 2, ChildCommentCount = 5, Author = new AppUser { AccountId = "bob" } }.FromCommentModelToCommentDto();
        Assert.Equal("hi", dto.Content);
        Assert.Equal(root, dto.RootId);
        Assert.Equal(2, dto.Depth);
        Assert.Equal(5, dto.ChildCommentCount);
        Assert.Equal("bob", dto.AuthorAccountId);
    }

    // ===== 貼文 =====

    [Fact]
    public void Post_dto_includes_the_book_only_when_loaded()
    {
        var post = new ReadingPost { Title = "t", Content = "c", Rating = 5, Likes = 2, AppUser = User("author") };
        Assert.Null(post.ToReadingPostDto().Book);

        post.Book = new Book { Title = "Dune", Author = "Herbert", ISBN = "9780441013593" };
        post.BookId = post.Book.Id;
        var dto = post.ToReadingPostDto(likedByMe: true);

        Assert.Equal("Dune", dto.Book!.Title);
        Assert.Equal(post.Book.Id, dto.BookId);
        Assert.True(dto.LikedByMe);
        Assert.Equal("author", dto.AccountId);
    }

    [Fact]
    public void Creating_a_post_trims_text_ignores_client_times_and_starts_with_zero_counters()
    {
        var before = DateTime.UtcNow;
        var model = new CreateReadingPostDto
        {
            Title = "  T  ", Content = "\nC\n", Rating = 3,
            UpdatedAt = new DateTime(1999, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        }.ToReadingPostFromCreate();

        Assert.Equal("T", model.Title);
        Assert.Equal("C", model.Content);
        Assert.True(model.CreatedAt >= before);
        Assert.Equal(model.CreatedAt, model.UpdatedAt);
        Assert.Equal(0, model.CommentCount);
        Assert.Equal(0, model.Likes);
    }

    // ===== 訂單 / 購物車 =====

    private static UserBook Listing(int price = 150)
    {
        var seller = User("seller");
        var book = new Book { Title = "Dune", Author = "Herbert", ISBN = "9780441013593" };
        var ub = new UserBook { AppUser = seller, Book = book, BookId = book.Id, Price = price, BookCondition = BookCondition.Fair, UserBookStatus = UserBookStatus.Reserved };
        ub.SellerPayMethods.Add(new UserBookPayMethod { PayMethod = PayMethod.Cash });
        ub.SellerPayMethods.Add(new UserBookPayMethod { PayMethod = PayMethod.BankTransfer });
        ub.SellerDeliveryMethods.Add(new UserBookDeliveryMethod { DeliveryMethod = DeliveryMethod.Mail });
        return ub;
    }

    [Fact]
    public void Order_item_snapshot_copies_book_price_condition_and_seller_at_that_moment()
    {
        var ub = Listing(150);
        var cartItem = new CartItem { UserBook = ub, UserBookId = ub.Id };

        var item = cartItem.ToOrderItemFromCartItem();
        ub.Price = 999;                                   // 事後改價不影響已經取得的快照
        ub.Book!.Title = "Renamed";

        Assert.Equal(150, item.Price);
        Assert.Equal("Dune", item.BookTitleSnapshot);
        Assert.Equal("9780441013593", item.BookIsbnSnapshot);
        Assert.Equal("Herbert", item.BookAuthorSnapshot);
        Assert.Equal(BookCondition.Fair, item.BookConditionSnapshot);
        Assert.Equal("seller", item.SellerAccountIdSnapshot);
        Assert.Equal(PayMethod.Undefined, item.BuyerPayMethodSnapshot);          // 由結帳時填入
        Assert.Equal(DeliveryMethod.Undefined, item.BuyerDeliveryMethodSnapshot);
    }

    [Fact]
    public void Cart_item_listing_exposes_the_methods_the_seller_accepts()
    {
        var ub = Listing();
        var dto = new CartItem { UserBook = ub, UserBookId = ub.Id, CartId = Guid.NewGuid() }.ToCartItemListingFromCartItem();

        Assert.Equal([PayMethod.Cash, PayMethod.BankTransfer], dto.SellerPayMethods);
        Assert.Equal([DeliveryMethod.Mail], dto.SellerDeliveryMethods);
        Assert.Equal("seller", dto.SellerAccountId);
        Assert.Equal(UserBookStatus.Reserved, dto.UserBookStatus);
    }

    [Fact]
    public void Order_dto_lists_every_item_with_its_snapshot()
    {
        var ub = Listing();
        var order = new Order();
        order.OrderItems.Add(new OrderItem
        {
            UserBook = ub, Price = 100, SellerAccountIdSnapshot = "seller", BookTitleSnapshot = "Snap", BookIsbnSnapshot = "123", BookAuthorSnapshot = "A",
            BookConditionSnapshot = BookCondition.Good, BuyerPayMethodSnapshot = PayMethod.Cash,
            BuyerDeliveryMethodSnapshot = DeliveryMethod.Mail, OrderItemStatus = OrderItemStatus.Accepted,
        });

        var dto = order.ToOrderDtoFromOrder();

        Assert.Equal(order.Id, dto.OrderId);
        var item = Assert.Single(dto.OrderItems);
        Assert.Equal("Snap", item.BookTitle);                 // 取快照，不是目前的書名
        Assert.Equal(100, item.Price);
        Assert.Equal("seller", item.SellerAccountId);
        Assert.Equal(OrderItemStatus.Accepted, item.OrderItemStatus);
    }

    // ===== 排隊 / 追蹤 =====

    [Fact]
    public void Waitlist_dto_shows_the_waiter()
    {
        var w = new Waitlist { UserBookId = Guid.NewGuid(), AppUser = User("waiter"), WaitlistStatus = WaitlistStatus.Waiting };
        var dto = w.ToWaitlistDto();
        Assert.Equal("waiter", dto.WaiterAccountId);
        Assert.Equal(WaitlistStatus.Waiting, dto.WaitlistStatus);
    }

    [Fact]
    public void Follow_dto_copies_both_sides()
    {
        var f = new UserFollow { FollowerId = Guid.NewGuid(), FollowedId = Guid.NewGuid(), Follower = User("a"), Followed = User("b") };
        var dto = f.ToUserFollowDto();
        Assert.Equal(("a", "b"), (dto.FollowerAccountId, dto.FollowedAccountId));
        Assert.Equal(f.FollowerId, dto.FollowerId);
    }
}
