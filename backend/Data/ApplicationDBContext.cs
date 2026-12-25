using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Model;
using Microsoft.EntityFrameworkCore;

namespace backend.Data
{
    public class ApplicationDBContext : DbContext
    {
        public ApplicationDBContext(DbContextOptions<ApplicationDBContext> dbContextOptions) : base(dbContextOptions)
        {

        }
        public DbSet<AppUser> AppUsers => Set<AppUser>();

        public DbSet<Book> Books { get; set; }
        public DbSet<UserBook> UserBooks { get; set; }
        public DbSet<UserProfile> UserProfiles { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<Cart> Carts { get; set; }
        public DbSet<CartItem> CartItems { get; set; }
        public DbSet<ReadingPost> ReadingPosts { get; set; }
        public DbSet<Waitlist> Waitlists { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<SavedBooks> SavedBooks { get; set; }
        public DbSet<SavedPosts> SavedPosts { get; set; }
        public DbSet<UserFollow> UserFollows { get; set; }
        public DbSet<Comment> Comments { get; set; }
        public DbSet<PostLike> PostLikes { get; set; }
        public DbSet<ContactGrant> ContactGrants { get; set; }
        public DbSet<Image> Images { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<AppUser>()
                .HasIndex(x => x.AccountId).IsUnique();

            builder.Entity<AppUser>()
                .HasIndex(x => x.Email).IsUnique();


            builder.Entity<UserBookPayMethod>()
                .HasKey(x => new { x.UserBookId, x.PayMethod });

            builder.Entity<UserBookDeliveryMethod>()
                .HasKey(x => new { x.UserBookId, x.DeliveryMethod });

            builder.Entity<Order>()
                .HasOne(o => o.Buyer)                   // 只有一個 buyer
                .WithMany()                             // buyer 可以有很多 order
                .HasForeignKey(o => o.BuyerId)          // FK 
                .OnDelete(DeleteBehavior.Restrict);     // 刪掉 buyer 的時候不能連帶刪掉 order

            // 配置 AppUser 和 UserProfile 之間的一對一關係，刪一個一起刪
            builder.Entity<AppUser>()
                .HasOne(a => a.UserProfile)
                .WithOne(u => u.AppUser)
                .HasForeignKey<UserProfile>(u => u.UserId)
                .HasPrincipalKey<AppUser>(a => a.Id)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<CartItem>()
                .HasOne(ci => ci.Cart)
                .WithMany(c => c.CartItems)
                .HasForeignKey(ci => ci.CartId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<CartItem>()
                .HasOne(ci => ci.UserBook)
                .WithMany()
                .HasForeignKey(ci => ci.UserBookId)
                .OnDelete(DeleteBehavior.NoAction);  // userbook 被刪掉時擁有該書的 cartItem 不會一起刪

            builder.Entity<UserBook>()
                .HasOne(ub => ub.Book)
                .WithMany()
                .HasForeignKey(ub => ub.BookId)
                .OnDelete(DeleteBehavior.NoAction);



            //  waitlist 會對應到一個 AppUser 作為 FK
            builder.Entity<Waitlist>()
                .HasOne(w => w.AppUser)
                .WithMany()
                .HasForeignKey(w => w.WaiterId);

            builder.Entity<SavedBooks>()  // 複合主鍵
                .HasKey(s => new { s.UserId, s.UserBookId });
            builder.Entity<SavedBooks>()
                .HasOne(s => s.User)
                .WithMany()
                .HasForeignKey(s => s.UserId);
            builder.Entity<SavedBooks>()
                .HasOne(s => s.UserBook)
                .WithMany()
                .HasForeignKey(s => s.UserBookId);

            builder.Entity<SavedPosts>()  // 複合主鍵
                .HasKey(s => new { s.UserId, s.PostId });
            builder.Entity<SavedPosts>()
                .HasOne(s => s.User)
                .WithMany()
                .HasForeignKey(s => s.UserId);
            builder.Entity<SavedPosts>()
                .HasOne(s => s.ReadingPost)
                .WithMany()
                .HasForeignKey(s => s.PostId);

            builder.Entity<UserFollow>()
                .HasKey(uf => new { uf.FollowerId, uf.FollowedId });

            // ===== 唯一性與索引 =====
            builder.Entity<AppUser>()
                .HasIndex(x => x.ClerkUserId).IsUnique();  // 同一個 Clerk 帳號只對應一位本地使用者（並發首次登入時由資料庫擋重複）

            builder.Entity<Book>()
                .HasIndex(b => b.ISBN).IsUnique();         // 書目以 ISBN 去重

            // 同一本書同時只能存在於一個購物車（取代原本 (CartId, UserBookId) 的唯一索引；
            // 這同時是購物車並發加入的最後防線）
            builder.Entity<CartItem>()
                .HasIndex(ci => ci.UserBookId).IsUnique();
            builder.Entity<CartItem>()
                .HasIndex(ci => ci.ExpiredAt);              // 過期清理 worker 使用

            builder.Entity<Cart>()
                .HasOne(c => c.AppUser)
                .WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<Cart>()
                .HasIndex(c => c.UserId).IsUnique();        // 每位使用者只有一個購物車

            builder.Entity<Waitlist>()
                .HasIndex(w => new { w.UserBookId, w.WaiterId }).IsUnique();
            builder.Entity<Waitlist>()
                .HasIndex(w => new { w.UserBookId, w.WaitlistStatus, w.CreatedAt });

            builder.Entity<UserBook>()
                .HasIndex(ub => new { ub.UserBookStatus, ub.CreatedAt });  // 市集列表：上架中、新的在前

            builder.Entity<Notification>()
                .HasIndex(n => new { n.ReceiverId, n.UnRead });
            builder.Entity<Notification>()
                .HasOne(n => n.Receiver).WithMany().HasForeignKey(n => n.ReceiverId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<Notification>()
                .HasOne(n => n.Actor).WithMany().HasForeignKey(n => n.ActorId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<OrderItem>()
                .HasOne(oi => oi.Seller).WithMany().HasForeignKey(oi => oi.SellerId)
                .OnDelete(DeleteBehavior.Restrict);         // 有訂單紀錄的賣家不能直接刪

            // ===== 並發權杖：UserBook.Version 對應 Postgres 的 xmin 系統欄位 =====
            builder.Entity<UserBook>()
                .Property(ub => ub.Version)
                .IsRowVersion();  // Npgsql 會對應到 xmin 系統欄位，migration 不會建立實體欄位

            // ===== 貼文 =====
            builder.Entity<ReadingPost>()
                .HasOne(p => p.AppUser)
                .WithMany()
                .HasForeignKey(p => p.AuthorId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<ReadingPost>()
                .HasOne(p => p.Book)
                .WithMany()
                .HasForeignKey(p => p.BookId)
                .OnDelete(DeleteBehavior.SetNull);          // 書目被刪不影響貼文
            builder.Entity<ReadingPost>()
                .HasIndex(p => p.CreatedAt);
            builder.Entity<ReadingPost>()
                .HasIndex(p => p.BookId);

            // ===== 關鍵字搜尋（ILIKE '%…%'）用的三字母索引；一般索引對前後都有 % 的比對沒有幫助 =====
            builder.HasPostgresExtension("pg_trgm");
            builder.Entity<ReadingPost>().HasIndex(p => new { p.Title, p.Content }, "IX_ReadingPost_Search_Trgm")
                .HasMethod("gin").HasOperators("gin_trgm_ops", "gin_trgm_ops");
            builder.Entity<Book>().HasIndex(b => new { b.Title, b.Author, b.Description }, "IX_Book_Search_Trgm")
                .HasMethod("gin").HasOperators("gin_trgm_ops", "gin_trgm_ops", "gin_trgm_ops");
            builder.Entity<AppUser>().HasIndex(u => u.AccountId, "IX_AppUser_AccountId_Trgm")
                .HasMethod("gin").HasOperators("gin_trgm_ops");
            builder.Entity<UserProfile>().HasIndex(p => p.DisplayName, "IX_UserProfile_DisplayName_Trgm")
                .HasMethod("gin").HasOperators("gin_trgm_ops");

            builder.Entity<PostLike>()
                .HasKey(l => new { l.UserId, l.PostId });
            builder.Entity<PostLike>()
                .HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<PostLike>()
                .HasOne(l => l.ReadingPost).WithMany().HasForeignKey(l => l.PostId)
                .OnDelete(DeleteBehavior.Cascade);

            // ===== 留言 =====
            builder.Entity<Comment>()
                .HasOne<ReadingPost>()
                .WithMany()
                .HasForeignKey(c => c.PostId)
                .OnDelete(DeleteBehavior.Cascade);           // 刪貼文連帶刪留言
            builder.Entity<Comment>()
                .HasOne(c => c.Author)
                .WithMany()
                .HasForeignKey(c => c.AuthorId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<Comment>()
                .HasIndex(c => new { c.PostId, c.RootId });

            // ===== 聯絡方式授權（買賣成立後永久互相公開）=====
            builder.Entity<ContactGrant>()
                .HasKey(g => new { g.UserAId, g.UserBId });
            builder.Entity<ContactGrant>()
                .HasOne<AppUser>().WithMany().HasForeignKey(g => g.UserAId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<ContactGrant>()
                .HasOne<AppUser>().WithMany().HasForeignKey(g => g.UserBId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<ContactGrant>()
                .ToTable(t => t.HasCheckConstraint("CK_ContactGrant_Ordered", "\"UserAId\" < \"UserBId\""));

            // ===== 圖片：使用者或書被刪除時一起刪 =====
            builder.Entity<Image>()
                .HasOne<AppUser>().WithMany().HasForeignKey(i => i.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<UserBook>()
                .HasMany(ub => ub.Photos).WithOne().HasForeignKey(i => i.UserBookId)
                .OnDelete(DeleteBehavior.Cascade);

            // ===== 追蹤 =====
            builder.Entity<UserFollow>()
                .HasOne(uf => uf.Follower).WithMany().HasForeignKey(uf => uf.FollowerId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<UserFollow>()
                .HasOne(uf => uf.Followed).WithMany().HasForeignKey(uf => uf.FollowedId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}