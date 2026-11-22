using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class CreateCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "bases",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bases", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "categories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_categories", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "products",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_editor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    last_modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    carbohydrates = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    fat = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    protein = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_products", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "dishes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    base_id = table.Column<Guid>(type: "uuid", nullable: false),
                    photo_id = table.Column<Guid>(type: "uuid", nullable: true),
                    author_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_editor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    last_modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    yield_grams = table.Column<decimal>(type: "numeric", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dishes", x => x.id);
                    table.ForeignKey(
                        name: "FK_dishes_bases_base_id",
                        column: x => x.base_id,
                        principalTable: "bases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_dishes_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ingredients",
                columns: table => new
                {
                    dish_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    weight_grams = table.Column<decimal>(type: "numeric", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ingredients", x => new { x.dish_id, x.product_id });
                    table.ForeignKey(
                        name: "FK_ingredients_dishes_dish_id",
                        column: x => x.dish_id,
                        principalTable: "dishes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ingredients_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "recipes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    dish_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_editor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    last_modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    preparation_text = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recipes", x => x.id);
                    table.ForeignKey(
                        name: "FK_recipes_dishes_dish_id",
                        column: x => x.dish_id,
                        principalTable: "dishes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_dishes_base_id",
                table: "dishes",
                column: "base_id");

            migrationBuilder.CreateIndex(
                name: "IX_dishes_category_id",
                table: "dishes",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "uq_dishes_photo_id",
                table: "dishes",
                column: "photo_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ingredients_product_id",
                table: "ingredients",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "IX_recipes_dish_id",
                table: "recipes",
                column: "dish_id");

            // .NET invariant uppercase preserves dotless i. Keep it between the uppercased parts.
            migrationBuilder.Sql("""
                CREATE FUNCTION catalog_product_name_key(display_name text) RETURNS text
                LANGUAGE sql IMMUTABLE STRICT PARALLEL SAFE
                RETURN (
                    SELECT coalesce(string_agg(upper(part COLLATE pg_c_utf8), 'ı' ORDER BY position), '')
                    FROM string_to_table(
                        btrim(regexp_replace(display_name COLLATE pg_c_utf8, '^[[:space:]]+|[[:space:]]+$| {2,}', ' ', 'g')),
                        'ı'
                    ) WITH ORDINALITY AS parts(part, position)
                );

                CREATE UNIQUE INDEX uq_products_active_name
                ON products (catalog_product_name_key(name) COLLATE "C")
                WHERE deleted_at IS NULL;
                """);

            migrationBuilder.InsertData(
                table: "categories",
                columns: ["id", "name"],
                values: new object[,]
                {
                    { new Guid("cc91a100-90c3-4f23-8e01-000000000001"), "Супы" },
                    { new Guid("cc91a100-90c3-4f23-8e01-000000000002"), "Салаты" },
                    { new Guid("cc91a100-90c3-4f23-8e01-000000000003"), "Закуски" },
                    { new Guid("cc91a100-90c3-4f23-8e01-000000000004"), "Основные блюда и гарниры" },
                    { new Guid("cc91a100-90c3-4f23-8e01-000000000005"), "Выпечка" },
                    { new Guid("cc91a100-90c3-4f23-8e01-000000000006"), "Десерты" },
                    { new Guid("cc91a100-90c3-4f23-8e01-000000000007"), "Соусы и заправки" },
                    { new Guid("cc91a100-90c3-4f23-8e01-000000000008"), "Напитки" },
                    { new Guid("cc91a100-90c3-4f23-8e01-000000000009"), "Заготовки" },
                    { new Guid("cc91a100-90c3-4f23-8e01-00000000000a"), "Другое" },
                });

            migrationBuilder.InsertData(
                table: "bases",
                columns: ["id", "name"],
                values: new object[,]
                {
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000001"), "Мясо" },
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000002"), "Птица" },
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000003"), "Рыба и морепродукты" },
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000004"), "Овощи" },
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000005"), "Грибы" },
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000006"), "Бобовые" },
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000007"), "Крупы" },
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000008"), "Макаронные изделия" },
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000009"), "Мука и тесто" },
                    { new Guid("cc91a100-90c3-4f23-8e02-00000000000a"), "Молочные продукты" },
                    { new Guid("cc91a100-90c3-4f23-8e02-00000000000b"), "Яйца" },
                    { new Guid("cc91a100-90c3-4f23-8e02-00000000000c"), "Фрукты и ягоды" },
                    { new Guid("cc91a100-90c3-4f23-8e02-00000000000d"), "Орехи и семена" },
                    { new Guid("cc91a100-90c3-4f23-8e02-00000000000e"), "Масла и жиры" },
                    { new Guid("cc91a100-90c3-4f23-8e02-00000000000f"), "Чай" },
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000010"), "Кофе" },
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000011"), "Какао и шоколад" },
                    { new Guid("cc91a100-90c3-4f23-8e02-000000000012"), "Другое" },
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ingredients");

            migrationBuilder.DropTable(
                name: "recipes");

            migrationBuilder.DropTable(
                name: "products");

            migrationBuilder.Sql("DROP FUNCTION catalog_product_name_key(text);");

            migrationBuilder.DropTable(
                name: "dishes");

            migrationBuilder.DropTable(
                name: "bases");

            migrationBuilder.DropTable(
                name: "categories");
        }
    }
}
