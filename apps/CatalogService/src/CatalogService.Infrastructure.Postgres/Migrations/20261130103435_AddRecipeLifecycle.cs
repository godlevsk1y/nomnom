using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AddRecipeLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "recipes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "recipes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE recipes r
                SET deleted_at = d.deleted_at
                FROM dishes d
                WHERE r.dish_id = d.id AND d.deleted_at IS NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_recipes_deleted_at",
                table: "recipes",
                column: "deleted_at",
                filter: "deleted_at IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_recipes_deleted_at",
                table: "recipes");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "recipes");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "recipes");
        }
    }
}
