using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace CatalogService.Infrastructure.Postgres.Configurations;

internal static class ImmutableEntityMaterialization
{
    public static void Configure<TEntity>(EntityTypeBuilder<TEntity> builder) where TEntity : class
    {
        // EF Core 10 cannot bind the complex properties to an entity constructor.
        // EF populates the mapped properties through their backing fields.
        Func<TEntity> factory = AllocateEntity<TEntity>;

#pragma warning disable EF1001
        ((EntityType)builder.Metadata).ConstructorBinding = new FactoryMethodBinding(factory.Method, [], typeof(TEntity));
#pragma warning restore EF1001
    }

    private static TEntity AllocateEntity<TEntity>() where TEntity : class =>
        (TEntity)RuntimeHelpers.GetUninitializedObject(typeof(TEntity));
}
