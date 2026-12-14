using DocumentPortal.Models.Institutions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.Institutions
{
    public class InstitutionConfiguration : IEntityTypeConfiguration<Institution>
    {
        public void Configure(EntityTypeBuilder<Institution> b)
        {
            b.ToTable("Institutions");
            b.HasKey(x => x.Id);

            InstitutionDataColumns.Configure(b);

            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");

            b.HasIndex(x => x.Code).IsUnique();
            b.HasIndex(x => x.Name);

            // CreatedByUserId / UpdatedByUserId are audit stamps without a foreign key on purpose:
            // deleting a user (existing Admin > Users feature) must not be blocked by audit history.
        }
    }

    /// <summary>Column definitions shared by Institutions and InstitutionRequests.</summary>
    internal static class InstitutionDataColumns
    {
        public const int NameMax = 200, ShortNameMax = 50, CodeMax = 30, FiscalCodeMax = 20,
            AddressMax = 250, CityMax = 100, CountyMax = 100, EmailMax = 150, PhoneMax = 30, WebsiteMax = 200;

        public static void Configure<T>(EntityTypeBuilder<T> b) where T : class
        {
            b.Property<string>("Name").HasMaxLength(NameMax).IsRequired();
            b.Property<string?>("ShortName").HasMaxLength(ShortNameMax);
            b.Property<string>("Code").HasMaxLength(CodeMax).IsRequired();
            b.Property<string?>("FiscalCode").HasMaxLength(FiscalCodeMax);
            b.Property<string>("Address").HasMaxLength(AddressMax).IsRequired();
            b.Property<string>("City").HasMaxLength(CityMax).IsRequired();
            b.Property<string>("County").HasMaxLength(CountyMax).IsRequired();
            b.Property<string?>("Email").HasMaxLength(EmailMax);
            b.Property<string?>("Phone").HasMaxLength(PhoneMax);
            b.Property<string?>("Website").HasMaxLength(WebsiteMax);
        }
    }
}
