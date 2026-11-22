using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Infrastructure.Postgres.Configurations;

internal static class CatalogRecordProperties
{
    public static void Configure(EntityTypeBuilder builder)
    {
        builder.Property<Guid?>("AuthorId").HasColumnName("author_id");
        builder.Property<Guid?>("LastEditorId").HasColumnName("last_editor_id");
        builder.Property<DateTime>("CreatedAt").HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property<DateTime>("LastModifiedAt").HasColumnName("last_modified_at").HasDefaultValueSql("now()");
        builder.Property<DateTime?>("DeletedAt").HasColumnName("deleted_at");
    }
}
