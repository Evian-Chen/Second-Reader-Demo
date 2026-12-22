CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;
CREATE TABLE "AppUser" (
    "Id" uuid NOT NULL,
    "ClerkUserId" character varying(100) NOT NULL,
    "AccountId" character varying(50) NOT NULL,
    "Email" character varying(320) NOT NULL,
    "IsSuspicious" boolean NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "InstagramAccount" text NOT NULL,
    "ThreadsAccount" text NOT NULL,
    CONSTRAINT "PK_AppUser" PRIMARY KEY ("Id")
);

CREATE TABLE "Book" (
    "Id" uuid NOT NULL,
    "Title" character varying(200) NOT NULL,
    "ISBN" character varying(20) NOT NULL,
    "Author" character varying(200) NOT NULL,
    "Description" text NOT NULL,
    "BookCategory" integer NOT NULL,
    CONSTRAINT "PK_Book" PRIMARY KEY ("Id")
);

CREATE TABLE "Notification" (
    "Id" uuid NOT NULL,
    "ReceiverAccountId" text NOT NULL,
    "ActorAccountId" text NOT NULL,
    "NotificationType" integer NOT NULL,
    "ParamsJson" jsonb NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "ReadAt" timestamp with time zone,
    "UnRead" boolean NOT NULL,
    CONSTRAINT "PK_Notification" PRIMARY KEY ("Id")
);

CREATE TABLE "Cart" (
    "Id" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "UserId" uuid NOT NULL,
    CONSTRAINT "PK_Cart" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Cart_AppUser_UserId" FOREIGN KEY ("UserId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE
);

CREATE TABLE "ContactGrant" (
    "UserAId" uuid NOT NULL,
    "UserBId" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_ContactGrant" PRIMARY KEY ("UserAId", "UserBId"),
    CONSTRAINT "CK_ContactGrant_Ordered" CHECK ("UserAId" < "UserBId"),
    CONSTRAINT "FK_ContactGrant_AppUser_UserAId" FOREIGN KEY ("UserAId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ContactGrant_AppUser_UserBId" FOREIGN KEY ("UserBId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE
);

CREATE TABLE "Order" (
    "Id" uuid NOT NULL,
    "OrderStatus" integer NOT NULL,
    "TotalAmount" integer NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "BuyerId" uuid NOT NULL,
    CONSTRAINT "PK_Order" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Order_AppUser_BuyerId" FOREIGN KEY ("BuyerId") REFERENCES "AppUser" ("Id") ON DELETE RESTRICT
);

CREATE TABLE "UserFollows" (
    "FollowerId" uuid NOT NULL,
    "FollowedId" uuid NOT NULL,
    "FollowerAccountId" text NOT NULL,
    "FollowedAccountId" text NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserFollows" PRIMARY KEY ("FollowerId", "FollowedId"),
    CONSTRAINT "FK_UserFollows_AppUser_FollowedId" FOREIGN KEY ("FollowedId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_UserFollows_AppUser_FollowerId" FOREIGN KEY ("FollowerId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE
);

CREATE TABLE "UserProfile" (
    "Id" uuid NOT NULL,
    "Bio" text NOT NULL,
    "DisplayName" text NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "FollowerCount" integer NOT NULL,
    "FollowingCount" integer NOT NULL,
    "UserId" uuid NOT NULL,
    CONSTRAINT "PK_UserProfile" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_UserProfile_AppUser_UserId" FOREIGN KEY ("UserId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE
);

CREATE TABLE "Waitlists" (
    "Id" uuid NOT NULL,
    "UserBookId" uuid NOT NULL,
    "WaiterId" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "WaitlistStatus" integer NOT NULL,
    CONSTRAINT "PK_Waitlists" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Waitlists_AppUser_WaiterId" FOREIGN KEY ("WaiterId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE
);

CREATE TABLE "ReadingPost" (
    "Id" uuid NOT NULL,
    "Title" character varying(200) NOT NULL,
    "Content" text NOT NULL,
    "Rating" integer NOT NULL,
    "Likes" integer NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "CommentCount" integer NOT NULL,
    "AuthorId" uuid NOT NULL,
    "BookId" uuid,
    CONSTRAINT "PK_ReadingPost" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_ReadingPost_AppUser_AuthorId" FOREIGN KEY ("AuthorId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ReadingPost_Book_BookId" FOREIGN KEY ("BookId") REFERENCES "Book" ("Id") ON DELETE SET NULL
);

CREATE TABLE "UserBook" (
    "Id" uuid NOT NULL,
    "BookCondition" integer NOT NULL,
    "Price" integer NOT NULL,
    "UserBookStatus" integer NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone NOT NULL,
    "AppUserId" uuid,
    "BookId" uuid NOT NULL,
    "OrderId" uuid,
    CONSTRAINT "PK_UserBook" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_UserBook_AppUser_AppUserId" FOREIGN KEY ("AppUserId") REFERENCES "AppUser" ("Id"),
    CONSTRAINT "FK_UserBook_Book_BookId" FOREIGN KEY ("BookId") REFERENCES "Book" ("Id"),
    CONSTRAINT "FK_UserBook_Order_OrderId" FOREIGN KEY ("OrderId") REFERENCES "Order" ("Id")
);

CREATE TABLE "Comment" (
    "Id" uuid NOT NULL,
    "Content" character varying(2000) NOT NULL,
    "IsDeleted" boolean NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "PostId" uuid NOT NULL,
    "ParentId" uuid,
    "RootId" uuid NOT NULL,
    "Depth" integer NOT NULL,
    "ChildCommentCount" integer NOT NULL,
    "AuthorId" uuid NOT NULL,
    "AuthorAccountId" text NOT NULL,
    CONSTRAINT "PK_Comment" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Comment_AppUser_AuthorId" FOREIGN KEY ("AuthorId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_Comment_ReadingPost_PostId" FOREIGN KEY ("PostId") REFERENCES "ReadingPost" ("Id") ON DELETE CASCADE
);

CREATE TABLE "PostLike" (
    "UserId" uuid NOT NULL,
    "PostId" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_PostLike" PRIMARY KEY ("UserId", "PostId"),
    CONSTRAINT "FK_PostLike_AppUser_UserId" FOREIGN KEY ("UserId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_PostLike_ReadingPost_PostId" FOREIGN KEY ("PostId") REFERENCES "ReadingPost" ("Id") ON DELETE CASCADE
);

CREATE TABLE "SavedPosts" (
    "UserId" uuid NOT NULL,
    "PostId" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_SavedPosts" PRIMARY KEY ("UserId", "PostId"),
    CONSTRAINT "FK_SavedPosts_AppUser_UserId" FOREIGN KEY ("UserId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_SavedPosts_ReadingPost_PostId" FOREIGN KEY ("PostId") REFERENCES "ReadingPost" ("Id") ON DELETE CASCADE
);

CREATE TABLE "CartItem" (
    "Id" uuid NOT NULL,
    "CartId" uuid NOT NULL,
    "UserBookId" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "ExpiredAt" timestamp with time zone NOT NULL,
    "LockedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_CartItem" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_CartItem_Cart_CartId" FOREIGN KEY ("CartId") REFERENCES "Cart" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_CartItem_UserBook_UserBookId" FOREIGN KEY ("UserBookId") REFERENCES "UserBook" ("Id")
);

CREATE TABLE "OrderItem" (
    "Id" uuid NOT NULL,
    "Price" integer NOT NULL,
    "OrderItemStatus" integer NOT NULL,
    "OrderId" uuid NOT NULL,
    "UserBookId" uuid NOT NULL,
    "BookTitleSnapshot" text NOT NULL,
    "BookIsbnSnapshot" text NOT NULL,
    "BookAuthorSnapshot" text NOT NULL,
    "BookConditionSnapshot" integer NOT NULL,
    "BuyerPayMethodSnapshot" integer NOT NULL,
    "BuyerDeliveryMethodSnapshot" integer NOT NULL,
    "SellerAccountIdSnapshot" text NOT NULL,
    CONSTRAINT "PK_OrderItem" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_OrderItem_Order_OrderId" FOREIGN KEY ("OrderId") REFERENCES "Order" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_OrderItem_UserBook_UserBookId" FOREIGN KEY ("UserBookId") REFERENCES "UserBook" ("Id") ON DELETE CASCADE
);

CREATE TABLE "SavedBooks" (
    "UserId" uuid NOT NULL,
    "UserBookId" uuid NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_SavedBooks" PRIMARY KEY ("UserId", "UserBookId"),
    CONSTRAINT "FK_SavedBooks_AppUser_UserId" FOREIGN KEY ("UserId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_SavedBooks_UserBook_UserBookId" FOREIGN KEY ("UserBookId") REFERENCES "UserBook" ("Id") ON DELETE CASCADE
);

CREATE TABLE "UserBookDeliveryMethod" (
    "UserBookId" uuid NOT NULL,
    "DeliveryMethod" integer NOT NULL,
    CONSTRAINT "PK_UserBookDeliveryMethod" PRIMARY KEY ("UserBookId", "DeliveryMethod"),
    CONSTRAINT "FK_UserBookDeliveryMethod_UserBook_UserBookId" FOREIGN KEY ("UserBookId") REFERENCES "UserBook" ("Id") ON DELETE CASCADE
);

CREATE TABLE "UserBookPayMethod" (
    "UserBookId" uuid NOT NULL,
    "PayMethod" integer NOT NULL,
    CONSTRAINT "PK_UserBookPayMethod" PRIMARY KEY ("UserBookId", "PayMethod"),
    CONSTRAINT "FK_UserBookPayMethod_UserBook_UserBookId" FOREIGN KEY ("UserBookId") REFERENCES "UserBook" ("Id") ON DELETE CASCADE
);

CREATE UNIQUE INDEX "IX_AppUser_AccountId" ON "AppUser" ("AccountId");

CREATE UNIQUE INDEX "IX_AppUser_ClerkUserId" ON "AppUser" ("ClerkUserId");

CREATE UNIQUE INDEX "IX_AppUser_Email" ON "AppUser" ("Email");

CREATE UNIQUE INDEX "IX_Book_ISBN" ON "Book" ("ISBN");

CREATE UNIQUE INDEX "IX_Cart_UserId" ON "Cart" ("UserId");

CREATE INDEX "IX_CartItem_CartId" ON "CartItem" ("CartId");

CREATE INDEX "IX_CartItem_ExpiredAt" ON "CartItem" ("ExpiredAt");

CREATE UNIQUE INDEX "IX_CartItem_UserBookId" ON "CartItem" ("UserBookId");

CREATE INDEX "IX_Comment_AuthorId" ON "Comment" ("AuthorId");

CREATE INDEX "IX_Comment_PostId_RootId" ON "Comment" ("PostId", "RootId");

CREATE INDEX "IX_ContactGrant_UserBId" ON "ContactGrant" ("UserBId");

CREATE INDEX "IX_Notification_ReceiverAccountId_UnRead" ON "Notification" ("ReceiverAccountId", "UnRead");

CREATE INDEX "IX_Order_BuyerId" ON "Order" ("BuyerId");

CREATE INDEX "IX_OrderItem_OrderId" ON "OrderItem" ("OrderId");

CREATE INDEX "IX_OrderItem_UserBookId" ON "OrderItem" ("UserBookId");

CREATE INDEX "IX_PostLike_PostId" ON "PostLike" ("PostId");

CREATE INDEX "IX_ReadingPost_AuthorId" ON "ReadingPost" ("AuthorId");

CREATE INDEX "IX_ReadingPost_BookId" ON "ReadingPost" ("BookId");

CREATE INDEX "IX_ReadingPost_CreatedAt" ON "ReadingPost" ("CreatedAt");

CREATE INDEX "IX_SavedBooks_UserBookId" ON "SavedBooks" ("UserBookId");

CREATE INDEX "IX_SavedPosts_PostId" ON "SavedPosts" ("PostId");

CREATE INDEX "IX_UserBook_AppUserId" ON "UserBook" ("AppUserId");

CREATE INDEX "IX_UserBook_BookId" ON "UserBook" ("BookId");

CREATE INDEX "IX_UserBook_OrderId" ON "UserBook" ("OrderId");

CREATE INDEX "IX_UserBook_UserBookStatus" ON "UserBook" ("UserBookStatus");

CREATE INDEX "IX_UserFollows_FollowedId" ON "UserFollows" ("FollowedId");

CREATE UNIQUE INDEX "IX_UserProfile_UserId" ON "UserProfile" ("UserId");

CREATE UNIQUE INDEX "IX_Waitlists_UserBookId_WaiterId" ON "Waitlists" ("UserBookId", "WaiterId");

CREATE INDEX "IX_Waitlists_UserBookId_WaitlistStatus_CreatedAt" ON "Waitlists" ("UserBookId", "WaitlistStatus", "CreatedAt");

CREATE INDEX "IX_Waitlists_WaiterId" ON "Waitlists" ("WaiterId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261215120218_InitialCreate', '10.0.1');

COMMIT;

START TRANSACTION;
ALTER TABLE "OrderItem" ADD "SellerId" uuid;

ALTER TABLE "Notification" ADD "ActorId" uuid;

ALTER TABLE "Notification" ADD "ReceiverId" uuid;

UPDATE "OrderItem" oi SET "SellerId" = ub."AppUserId"
FROM "UserBook" ub WHERE ub."Id" = oi."UserBookId";

UPDATE "Notification" n SET "ReceiverId" = u."Id" FROM "AppUser" u WHERE u."AccountId" = n."ReceiverAccountId";
UPDATE "Notification" n SET "ActorId" = u."Id" FROM "AppUser" u WHERE u."AccountId" = n."ActorAccountId";
DELETE FROM "Notification" WHERE "ReceiverId" IS NULL;  -- 收件人已不存在，本來就沒有人看得到

UPDATE "UserProfile" p SET
    "FollowerCount" = (SELECT COUNT(*) FROM "UserFollows" f WHERE f."FollowedId" = p."UserId"),
    "FollowingCount" = (SELECT COUNT(*) FROM "UserFollows" f WHERE f."FollowerId" = p."UserId");

ALTER TABLE "OrderItem" ALTER COLUMN "SellerId" SET NOT NULL;

ALTER TABLE "Notification" ALTER COLUMN "ReceiverId" SET NOT NULL;

DROP INDEX "IX_Notification_ReceiverAccountId_UnRead";

ALTER TABLE "UserFollows" DROP COLUMN "FollowedAccountId";

ALTER TABLE "UserFollows" DROP COLUMN "FollowerAccountId";

ALTER TABLE "Notification" DROP COLUMN "ActorAccountId";

ALTER TABLE "Notification" DROP COLUMN "ReceiverAccountId";

ALTER TABLE "Comment" DROP COLUMN "AuthorAccountId";

CREATE INDEX "IX_OrderItem_SellerId" ON "OrderItem" ("SellerId");

CREATE INDEX "IX_Notification_ActorId" ON "Notification" ("ActorId");

CREATE INDEX "IX_Notification_ReceiverId_UnRead" ON "Notification" ("ReceiverId", "UnRead");

ALTER TABLE "Notification" ADD CONSTRAINT "FK_Notification_AppUser_ActorId" FOREIGN KEY ("ActorId") REFERENCES "AppUser" ("Id") ON DELETE SET NULL;

ALTER TABLE "Notification" ADD CONSTRAINT "FK_Notification_AppUser_ReceiverId" FOREIGN KEY ("ReceiverId") REFERENCES "AppUser" ("Id") ON DELETE CASCADE;

ALTER TABLE "OrderItem" ADD CONSTRAINT "FK_OrderItem_AppUser_SellerId" FOREIGN KEY ("SellerId") REFERENCES "AppUser" ("Id") ON DELETE RESTRICT;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261222034154_ForeignKeysByUserId', '10.0.1');

COMMIT;

