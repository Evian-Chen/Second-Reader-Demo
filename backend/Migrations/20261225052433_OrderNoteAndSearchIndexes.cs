using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class OrderNoteAndSearchIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserBook_UserBookStatus",
                table: "UserBook");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "Order",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_UserProfile_DisplayName_Trgm",
                table: "UserProfile",
                column: "DisplayName")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_UserBook_UserBookStatus_CreatedAt",
                table: "UserBook",
                columns: new[] { "UserBookStatus", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReadingPost_Search_Trgm",
                table: "ReadingPost",
                columns: new[] { "Title", "Content" })
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops", "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_Book_Search_Trgm",
                table: "Book",
                columns: new[] { "Title", "Author", "Description" })
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops", "gin_trgm_ops", "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_AppUser_AccountId_Trgm",
                table: "AppUser",
                column: "AccountId")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserProfile_DisplayName_Trgm",
                table: "UserProfile");

            migrationBuilder.DropIndex(
                name: "IX_UserBook_UserBookStatus_CreatedAt",
                table: "UserBook");

            migrationBuilder.DropIndex(
                name: "IX_ReadingPost_Search_Trgm",
                table: "ReadingPost");

            migrationBuilder.DropIndex(
                name: "IX_Book_Search_Trgm",
                table: "Book");

            migrationBuilder.DropIndex(
                name: "IX_AppUser_AccountId_Trgm",
                table: "AppUser");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "Order");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateIndex(
                name: "IX_UserBook_UserBookStatus",
                table: "UserBook",
                column: "UserBookStatus");
        }
    }
}
