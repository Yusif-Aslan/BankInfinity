using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BankInfinity.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdminUserSearchIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateIndex(
                name: "IX_Users_CreatedAtUtc_Id",
                table: "Users",
                columns: new[] { "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email_Trgm",
                table: "Users",
                column: "Email")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_FullName_Trgm",
                table: "Users",
                column: "FullName")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_CreatedAtUtc_Id",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_Email_Trgm",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_FullName_Trgm",
                table: "Users");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");
        }
    }
}
