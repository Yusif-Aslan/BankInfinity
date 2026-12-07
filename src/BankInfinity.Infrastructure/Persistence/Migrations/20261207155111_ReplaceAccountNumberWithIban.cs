using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BankInfinity.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceAccountNumberWithIban : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Blocks concurrent writes (reads stay open) so no account can be opened without an
            // IBAN between the backfill and the NOT NULL constraint. Released when the migration
            // transaction ends.
            migrationBuilder.Sql("""LOCK TABLE "Accounts" IN SHARE ROW EXCLUSIVE MODE;""");

            migrationBuilder.AddColumn<string>(
                name: "Iban",
                table: "Accounts",
                type: "character varying(28)",
                maxLength: 28,
                nullable: true);

            // Every existing account gets a fresh IBAN under sort code 47100011 (BankIdentity.SortCode).
            // The 16-digit account part comes from the 60 random bits of a v4 UUID (gen_random_uuid()
            // draws on a cryptographic source), skipping the fixed version nibble. Check digits are
            // ISO 7064 mod 97-10 over BBAN + "2521" ("PL") + "00", which numeric computes exactly.
            // A collision on the random part fails the unique index below and rolls everything back.
            migrationBuilder.Sql(
                """
                UPDATE "Accounts" AS account
                SET "Iban" = 'PL'
                    || lpad((98 - mod((generated.bban || '252100')::numeric, 97))::text, 2, '0')
                    || generated.bban
                FROM (
                    SELECT source."Id",
                           '47100011' || lpad(
                               ((('x' || substr(source.random_hex, 1, 12) || substr(source.random_hex, 14, 3))::bit(60)::bigint)
                                   % 10000000000000000)::text,
                               16,
                               '0') AS bban
                    FROM (
                        SELECT "Id", replace(gen_random_uuid()::text, '-', '') AS random_hex
                        FROM "Accounts"
                    ) AS source
                ) AS generated
                WHERE account."Id" = generated."Id";
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Iban",
                table: "Accounts",
                type: "character varying(28)",
                maxLength: 28,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(28)",
                oldMaxLength: 28,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_Iban",
                table: "Accounts",
                column: "Iban",
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_Accounts_AccountNumber",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "AccountNumber",
                table: "Accounts");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""LOCK TABLE "Accounts" IN SHARE ROW EXCLUSIVE MODE;""");

            migrationBuilder.AddColumn<string>(
                name: "AccountNumber",
                table: "Accounts",
                type: "character varying(11)",
                maxLength: 11,
                nullable: true);

            // The numbers dropped by Up are gone, so every account gets a new "BI" + 8 random digits
            // + Luhn check digit number; the rightmost payload digit is doubled first.
            migrationBuilder.Sql(
                """
                UPDATE "Accounts" AS account
                SET "AccountNumber" = 'BI'
                    || generated.digits
                    || ((10 - (
                           SELECT sum(CASE WHEN digit.place % 2 = 0
                                           THEN digit.value * 2 - CASE WHEN digit.value * 2 > 9 THEN 9 ELSE 0 END
                                           ELSE digit.value
                                      END)
                           FROM (
                               SELECT place, substr(generated.digits, place, 1)::int AS value
                               FROM generate_series(1, 8) AS place
                           ) AS digit
                       ) % 10) % 10)::text
                FROM (
                    SELECT source."Id",
                           lpad(((('x' || substr(source.random_hex, 1, 12))::bit(48)::bigint) % 100000000)::text, 8, '0') AS digits
                    FROM (
                        SELECT "Id", replace(gen_random_uuid()::text, '-', '') AS random_hex
                        FROM "Accounts"
                    ) AS source
                ) AS generated
                WHERE account."Id" = generated."Id";
                """);

            migrationBuilder.AlterColumn<string>(
                name: "AccountNumber",
                table: "Accounts",
                type: "character varying(11)",
                maxLength: 11,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(11)",
                oldMaxLength: 11,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_AccountNumber",
                table: "Accounts",
                column: "AccountNumber",
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_Accounts_Iban",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "Iban",
                table: "Accounts");
        }
    }
}
