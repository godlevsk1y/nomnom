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
            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "products",
                type: "timestamp with time zone",
                nullable: true);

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
            migrationBuilder.Sql("""
                DROP INDEX uq_products_name;
                CREATE UNIQUE INDEX uq_products_name
                ON products (catalog_product_name_key(name) COLLATE "C");
                """);

            migrationBuilder.DropColumn(name: "deleted_at", table: "products");
        }
    }
}
