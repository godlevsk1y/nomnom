using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuthService.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class UseCanonicalLogin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "uq_accounts_normalized_login",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "normalized_login",
                table: "accounts");

            migrationBuilder.Sql("""UPDATE accounts SET login = lower(login COLLATE "C");""");

            migrationBuilder.CreateIndex(
                name: "uq_accounts_login",
                table: "accounts",
                column: "login",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_accounts_login_lowercase",
                table: "accounts",
                sql: "login = lower(login COLLATE \"C\")");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "uq_accounts_login",
                table: "accounts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_accounts_login_lowercase",
                table: "accounts");

            migrationBuilder.AddColumn<string>(
                name: "normalized_login",
                table: "accounts",
                type: "text",
                nullable: false,
                computedColumnSql: "upper(login COLLATE \"C\")",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "uq_accounts_normalized_login",
                table: "accounts",
                column: "normalized_login",
                unique: true);
        }
    }
}
