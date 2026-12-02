using backend.Enums;
using backend.Model;
using Microsoft.EntityFrameworkCore;

namespace backend.Data
{
    /// <summary>
    /// 開發用種子資料：資料庫沒有任何使用者時，建立 3 位測試使用者與少量書籍 / 貼文 / 留言。
    /// 只在 Development 且 <c>Seed:Enabled=true</c> 時執行。
    /// 搭配 <c>Auth:UseDevFakeAuth</c>，可用 <c>Authorization: Bearer user_dev_001</c>（002、003）直接登入測試。
    /// </summary>
    public static class DevDataSeeder
    {
        public static async Task SeedAsync(ApplicationDBContext db, ILogger logger)
        {
            if (await db.AppUsers.AnyAsync())
            {
                logger.LogInformation("Seed skipped: database already has users.");
                return;
            }

            AppUser MakeUser(string clerkId, string account, string display, string bio) => new()
            {
                ClerkUserId = clerkId,
                AccountId = account,
                Email = $"{account}@example.com",
                UserProfile = new UserProfile { DisplayName = display, Bio = bio },
            };

            var alice = MakeUser("user_dev_001", "alice", "Alice", "喜歡推理小說與日本文學。");
            var bob = MakeUser("user_dev_002", "bob", "Bob", "漫畫與輕小說收藏者。");
            var carol = MakeUser("user_dev_003", "carol", "Carol", "歷史、哲學愛好者。");
            db.AppUsers.AddRange(alice, bob, carol);

            Book MakeBook(string isbn, string title, string author, string desc, BookCategory cat) =>
                new() { ISBN = isbn, Title = title, Author = author, Description = desc, BookCategory = cat };

            var books = new[]
            {
                MakeBook("9789573317248", "挪威的森林", "村上春樹", "青春、愛與失落的經典長篇。", BookCategory.World),
                MakeBook("9789861371375", "白夜行", "東野圭吾", "橫跨十九年的推理長篇。", BookCategory.GenreFic),
                MakeBook("9789869442640", "人類大歷史", "哈拉瑞", "從認知革命談到科技未來。", BookCategory.History),
                MakeBook("9789571367590", "蘇菲的世界", "喬斯坦·賈德", "以小說講述西方哲學史。", BookCategory.Philosophy),
                MakeBook("9789863429579", "鏈鋸人 1", "藤本樹", "惡魔獵人與鏈鋸惡魔的故事。", BookCategory.Manga),
                MakeBook("9789862357057", "刀劍神域 1", "川原礫", "進入虛擬世界的輕小說。", BookCategory.LightNovel),
            };
            db.Books.AddRange(books);

            UserBook List(AppUser seller, Book book, BookCondition cond, int price) => new()
            {
                AppUser = seller,
                Book = book,
                BookCondition = cond,
                Price = price,
                UserBookStatus = UserBookStatus.Listed,
                SellerPayMethods = [new UserBookPayMethod { PayMethod = PayMethod.Cash }, new UserBookPayMethod { PayMethod = PayMethod.BankTransfer }],
                SellerDeliveryMethods = [new UserBookDeliveryMethod { DeliveryMethod = DeliveryMethod.FaceToFace }, new UserBookDeliveryMethod { DeliveryMethod = DeliveryMethod.Mail }],
            };

            db.UserBooks.AddRange(
                List(alice, books[0], BookCondition.Good, 180),
                List(alice, books[1], BookCondition.LikelyNew, 220),
                List(bob, books[4], BookCondition.Good, 120),
                List(bob, books[5], BookCondition.Fair, 90),
                List(carol, books[2], BookCondition.Good, 300),
                List(carol, books[3], BookCondition.Fair, 150));

            var post1 = new ReadingPost
            {
                AppUser = alice, AuthorId = alice.Id, Book = books[1],
                Title = "《白夜行》讀後感", Content = "全書沒有一句「愛」，卻處處是愛。節奏很慢但後勁很強。", Rating = 5,
            };
            var post2 = new ReadingPost
            {
                AppUser = carol, AuthorId = carol.Id, Book = books[2],
                Title = "人類大歷史：想法比結論有趣", Content = "最喜歡「虛構故事」那一章，讓我重新思考國家與金錢。", Rating = 4,
            };
            var post3 = new ReadingPost
            {
                AppUser = bob, AuthorId = bob.Id,
                Title = "最近的閱讀心得", Content = "漫畫看多了，想換換口味，有沒有推薦的短篇小說？", Rating = 3,
            };
            db.ReadingPosts.AddRange(post1, post2, post3);

            var rootId = Guid.NewGuid();
            db.Comments.AddRange(
                new Comment
                {
                    Id = rootId, RootId = rootId, PostId = post1.Id, Content = "我也超愛這本！",
                    Author = bob, AuthorId = bob.Id, AuthorAccountId = bob.AccountId, ChildCommentCount = 1,
                },
                new Comment
                {
                    Id = Guid.NewGuid(), RootId = rootId, ParentId = rootId, Depth = 1, PostId = post1.Id,
                    Content = "推薦你也看《嫌疑犯X的獻身》。", Author = alice, AuthorId = alice.Id, AuthorAccountId = alice.AccountId,
                });
            post1.CommentCount = 2;

            await db.SaveChangesAsync();
            logger.LogInformation("Seeded dev data: 3 users, {Books} books, 3 posts.", books.Length);
        }
    }
}
