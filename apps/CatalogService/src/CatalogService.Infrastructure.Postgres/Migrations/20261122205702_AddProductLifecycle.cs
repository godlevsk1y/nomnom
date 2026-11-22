using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AddProductLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "author_id",
                table: "products",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deletion_observed_at",
                table: "products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "last_editor_id",
                table: "products",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "last_modified_at",
                table: "products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "product_account_cleanup",
                columns: table => new { account_id = table.Column<Guid>(type: "uuid", nullable: false) },
                constraints: table => table.PrimaryKey("PK_product_account_cleanup", row => row.account_id));

            migrationBuilder.CreateIndex(
                name: "IX_products_deleted_at",
                table: "products",
                column: "deleted_at",
                filter: "deleted_at IS NOT NULL");

            migrationBuilder.Sql("""
                DROP INDEX uq_products_name;
                CREATE UNIQUE INDEX uq_products_name
                ON products (catalog_product_name_key(name) COLLATE "C")
                WHERE deleted_at IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "product_account_cleanup");
            migrationBuilder.DropColumn(name: "deletion_observed_at", table: "products");

            migrationBuilder.DropIndex(
                name: "IX_products_deleted_at",
                table: "products");

            migrationBuilder.Sql("""
                DROP INDEX uq_products_name;
                CREATE UNIQUE INDEX uq_products_name
                ON products (catalog_product_name_key(name) COLLATE "C");
                """);

            migrationBuilder.DropColumn(
                name: "author_id",
                table: "products");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "products");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "products");

            migrationBuilder.DropColumn(
                name: "last_editor_id",
                table: "products");

            migrationBuilder.DropColumn(
                name: "last_modified_at",
                table: "products");
        }
    }
}
