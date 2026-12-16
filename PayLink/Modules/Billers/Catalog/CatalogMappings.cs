using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PayLink.Modules.Billers.Catalog;

internal sealed class BillerMapping : IEntityTypeConfiguration<Biller>
{
    public void Configure(EntityTypeBuilder<Biller> b)
    {
        b.ToTable("billers", t => t.HasCheckConstraint("CK_billers_timeout", "[timeout_seconds] > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(50);
        b.HasIndex(x => x.Code).IsUnique();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(150);
        b.Property(x => x.Protocol).HasColumnName("protocol").HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.TimeoutSeconds).HasColumnName("timeout_seconds").HasDefaultValue(10);
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.HasMany(x => x.Services).WithOne().HasForeignKey(x => x.BillerId).OnDelete(DeleteBehavior.Restrict);
        b.HasData(CatalogSeed.Billers);
    }
}

internal sealed class BillerServiceMapping : IEntityTypeConfiguration<BillerService>
{
    public void Configure(EntityTypeBuilder<BillerService> b)
    {
        b.ToTable("biller_services", t => t.HasCheckConstraint("CK_biller_services_limits",
            "[min_amount] > 0 AND [max_amount] >= [min_amount]"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.BillerId).HasColumnName("biller_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(50);
        // The shared admin and fee routes identify a service by its code alone.
        b.HasIndex(x => x.Code).IsUnique();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(150);
        b.Property(x => x.MinAmount).HasColumnName("min_amount").HasPrecision(18, 2).HasDefaultValue(5m);
        b.Property(x => x.MaxAmount).HasColumnName("max_amount").HasPrecision(18, 2).HasDefaultValue(10000m);
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.HasMany(x => x.Fields).WithOne().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasData(CatalogSeed.Services);
    }
}

internal sealed class ServiceInputFieldMapping : IEntityTypeConfiguration<ServiceInputField>
{
    public void Configure(EntityTypeBuilder<ServiceInputField> b)
    {
        b.ToTable("service_input_fields");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.ServiceId).HasColumnName("service_id");
        b.Property(x => x.FieldName).HasColumnName("field_name").HasMaxLength(50);
        b.Property(x => x.FieldLabel).HasColumnName("field_label").HasMaxLength(100);
        b.Property(x => x.FieldType).HasColumnName("field_type").HasMaxLength(30);
        b.Property(x => x.IsRequired).HasColumnName("is_required").HasDefaultValue(true);
        b.Property(x => x.ValidationRegex).HasColumnName("validation_regex").HasMaxLength(255);
        b.HasIndex(x => new { x.ServiceId, x.FieldName }).IsUnique();
        b.HasData(CatalogSeed.Fields);
    }
}
