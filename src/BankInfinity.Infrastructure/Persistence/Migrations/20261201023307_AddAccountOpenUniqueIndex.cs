using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BankInfinity.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountOpenUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Blocks concurrent writes (reads stay open) so no new duplicate can appear between the
            // cleanup below and the index build. Released when the migration transaction ends.
            migrationBuilder.Sql("""LOCK TABLE "Accounts" IN SHARE ROW EXCLUSIVE MODE;""");

            // Per (UserId, Type, Currency) the oldest open account survives. Younger duplicates are
            // closed only when empty; a funded duplicate aborts the whole migration, because money
            // must be moved by a person, never by a schema change.
            migrationBuilder.Sql(
                """
                DO $$
                DECLARE
                    funded_duplicate_ids text;
                BEGIN
                    SELECT string_agg(ranked."Id"::text, ', ' ORDER BY ranked."Id")
                    INTO funded_duplicate_ids
                    FROM (
                        SELECT "Id",
                               "Balance",
                               row_number() OVER (
                                   PARTITION BY "UserId", "Type", "Currency"
                                   ORDER BY "CreatedAtUtc", "Id") AS position
                        FROM "Accounts"
                        WHERE "Status" <> 'Closed'
                    ) AS ranked
                    WHERE ranked.position > 1 AND ranked."Balance" <> 0;

                    IF funded_duplicate_ids IS NOT NULL THEN
                        RAISE EXCEPTION 'Duplicate open accounts with a non-zero balance must be resolved before IX_Accounts_UserId_Type_Currency_Open can be created: %', funded_duplicate_ids;
                    END IF;

                    UPDATE "Accounts" AS account
                    SET "Status" = 'Closed',
                        "UpdatedAtUtc" = now()
                    FROM (
                        SELECT "Id",
                               row_number() OVER (
                                   PARTITION BY "UserId", "Type", "Currency"
                                   ORDER BY "CreatedAtUtc", "Id") AS position
                        FROM "Accounts"
                        WHERE "Status" <> 'Closed'
                    ) AS ranked
                    WHERE account."Id" = ranked."Id" AND ranked.position > 1;
                END $$;
                """);

            // Raw SQL: Currency lives in the Balance complex property, which EF Core cannot index.
            migrationBuilder.Sql(
                """
                CREATE UNIQUE INDEX "IX_Accounts_UserId_Type_Currency_Open"
                    ON "Accounts" ("UserId", "Type", "Currency")
                    WHERE "Status" <> 'Closed';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Accounts closed by Up stay closed: reopening them could recreate duplicates.
            migrationBuilder.Sql("""DROP INDEX IF EXISTS "IX_Accounts_UserId_Type_Currency_Open";""");
        }
    }
}
