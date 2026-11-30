using AetheriaPark.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AetheriaPark.Data.Persistence;

internal static class AuditableEntityConfiguration
{
    public static void ConfigureAuditableColumns<TEntity>(this EntityTypeBuilder<TEntity> builder)
        where TEntity : AuditableEntity
    {
        _ = builder.HasKey(entity => entity.Id);
        _ = builder.Property(entity => entity.Id).HasColumnName("id");
        _ = builder.Property(entity => entity.CreatedAt).HasColumnName("created_at");
        _ = builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at");
        _ = builder.Property(entity => entity.CreatedBy).HasColumnName("created_by");
        _ = builder.Property(entity => entity.UpdatedBy).HasColumnName("updated_by");
        _ = builder.Property(entity => entity.DeletedAt).HasColumnName("deleted_at");
        _ = builder.HasQueryFilter(entity => entity.DeletedAt == null);
        _ = builder.Property<uint>("xmin")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();
    }
}
