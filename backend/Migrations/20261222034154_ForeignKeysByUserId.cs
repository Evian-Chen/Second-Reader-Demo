using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class ForeignKeysByUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 順序：先加可為空的新欄位 → 用既有資料回填 → 改成必填 → 最後才刪舊欄位。整個 migration 在同一個交易內。
            migrationBuilder.AddColumn<Guid>(name: "SellerId", table: "OrderItem", type: "uuid", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "ActorId", table: "Notification", type: "uuid", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "ReceiverId", table: "Notification", type: "uuid", nullable: true);

            // 訂單項目的賣家 = 該上架書籍的擁有者
            migrationBuilder.Sql("""
                UPDATE "OrderItem" oi SET "SellerId" = ub."AppUserId"
                FROM "UserBook" ub WHERE ub."Id" = oi."UserBookId";
                """);

            // ActorAccountId = 'System'（或找不到的帳號）→ ActorId 維持 null（系統通知）
            migrationBuilder.Sql("""
                UPDATE "Notification" n SET "ReceiverId" = u."Id" FROM "AppUser" u WHERE u."AccountId" = n."ReceiverAccountId";
                UPDATE "Notification" n SET "ActorId" = u."Id" FROM "AppUser" u WHERE u."AccountId" = n."ActorAccountId";
                DELETE FROM "Notification" WHERE "ReceiverId" IS NULL;  -- 收件人已不存在，本來就沒有人看得到
                """);

            // 追蹤數改由資料庫端原子增減；這裡依實際的追蹤關係校正一次舊資料
            migrationBuilder.Sql("""
                UPDATE "UserProfile" p SET
                    "FollowerCount" = (SELECT COUNT(*) FROM "UserFollows" f WHERE f."FollowedId" = p."UserId"),
                    "FollowingCount" = (SELECT COUNT(*) FROM "UserFollows" f WHERE f."FollowerId" = p."UserId");
                """);

            migrationBuilder.AlterColumn<Guid>(name: "SellerId", table: "OrderItem", type: "uuid", nullable: false,
                oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);
            migrationBuilder.AlterColumn<Guid>(name: "ReceiverId", table: "Notification", type: "uuid", nullable: false,
                oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);

            migrationBuilder.DropIndex(name: "IX_Notification_ReceiverAccountId_UnRead", table: "Notification");
            migrationBuilder.DropColumn(name: "FollowedAccountId", table: "UserFollows");
            migrationBuilder.DropColumn(name: "FollowerAccountId", table: "UserFollows");
            migrationBuilder.DropColumn(name: "ActorAccountId", table: "Notification");
            migrationBuilder.DropColumn(name: "ReceiverAccountId", table: "Notification");
            migrationBuilder.DropColumn(name: "AuthorAccountId", table: "Comment");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItem_SellerId",
                table: "OrderItem",
                column: "SellerId");

            migrationBuilder.CreateIndex(
                name: "IX_Notification_ActorId",
                table: "Notification",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_Notification_ReceiverId_UnRead",
                table: "Notification",
                columns: new[] { "ReceiverId", "UnRead" });

            migrationBuilder.AddForeignKey(
                name: "FK_Notification_AppUser_ActorId",
                table: "Notification",
                column: "ActorId",
                principalTable: "AppUser",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Notification_AppUser_ReceiverId",
                table: "Notification",
                column: "ReceiverId",
                principalTable: "AppUser",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItem_AppUser_SellerId",
                table: "OrderItem",
                column: "SellerId",
                principalTable: "AppUser",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FollowedAccountId",
                table: "UserFollows",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "FollowerAccountId",
                table: "UserFollows",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ActorAccountId",
                table: "Notification",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ReceiverAccountId",
                table: "Notification",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "AuthorAccountId",
                table: "Comment",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                UPDATE "Notification" n SET "ReceiverAccountId" = u."AccountId" FROM "AppUser" u WHERE u."Id" = n."ReceiverId";
                UPDATE "Notification" n SET "ActorAccountId" = COALESCE((SELECT u."AccountId" FROM "AppUser" u WHERE u."Id" = n."ActorId"), 'System');
                UPDATE "Comment" c SET "AuthorAccountId" = u."AccountId" FROM "AppUser" u WHERE u."Id" = c."AuthorId";
                UPDATE "UserFollows" f SET "FollowerAccountId" = a."AccountId", "FollowedAccountId" = b."AccountId"
                FROM "AppUser" a, "AppUser" b WHERE a."Id" = f."FollowerId" AND b."Id" = f."FollowedId";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Notification_AppUser_ActorId",
                table: "Notification");

            migrationBuilder.DropForeignKey(
                name: "FK_Notification_AppUser_ReceiverId",
                table: "Notification");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderItem_AppUser_SellerId",
                table: "OrderItem");

            migrationBuilder.DropIndex(
                name: "IX_OrderItem_SellerId",
                table: "OrderItem");

            migrationBuilder.DropIndex(
                name: "IX_Notification_ActorId",
                table: "Notification");

            migrationBuilder.DropIndex(
                name: "IX_Notification_ReceiverId_UnRead",
                table: "Notification");

            migrationBuilder.DropColumn(
                name: "SellerId",
                table: "OrderItem");

            migrationBuilder.DropColumn(
                name: "ActorId",
                table: "Notification");

            migrationBuilder.DropColumn(
                name: "ReceiverId",
                table: "Notification");

            migrationBuilder.CreateIndex(
                name: "IX_Notification_ReceiverAccountId_UnRead",
                table: "Notification",
                columns: new[] { "ReceiverAccountId", "UnRead" });
        }
    }
}
