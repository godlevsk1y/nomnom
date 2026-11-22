using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CatalogService.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AddDishLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "author_id",
                table: "dishes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "creation_order",
                table: "dishes",
                type: "bigint",
                nullable: false,
                defaultValue: 0L)
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "dishes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "last_editor_id",
                table: "dishes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "dishes",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "author_id",
                table: "dishes");

            migrationBuilder.DropColumn(
                name: "creation_order",
                table: "dishes");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "dishes");

            migrationBuilder.DropColumn(
                name: "last_editor_id",
                table: "dishes");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "dishes");
        }
    }
}
