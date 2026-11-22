using FileService.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FileService.Infrastructure.Postgres.Configurations;

public sealed class PhotoConfiguration : IEntityTypeConfiguration<Photo>
{
    public void Configure(EntityTypeBuilder<Photo> builder)
    {
        builder.ToTable("photos");

        builder.HasKey(photo => photo.Id);

        builder.Property(photo => photo.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(photo => photo.MediaType)
            .HasColumnName("media_type")
            .IsRequired();

        builder.Property(photo => photo.Content)
            .HasColumnName("content")
            .HasColumnType("bytea")
            .IsRequired();
    }
}
