using DocumentPortal.Models.Institutions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.Institutions
{
    public class InstitutionRequestConfiguration : IEntityTypeConfiguration<InstitutionRequest>
    {
        public void Configure(EntityTypeBuilder<InstitutionRequest> b)
        {
            b.ToTable("InstitutionRequests", t =>
            {
                t.HasCheckConstraint("CK_InstitutionRequests_Status", "[Status] IN (0, 1, 2, 3)");
                // An approved request always points to the institution it created.
                t.HasCheckConstraint("CK_InstitutionRequests_ApprovedHasInstitution",
                    "[Status] <> 1 OR [InstitutionId] IS NOT NULL");
                // A rejected request always carries the reason.
                t.HasCheckConstraint("CK_InstitutionRequests_RejectedHasNotes",
                    "[Status] <> 2 OR LEN(LTRIM(RTRIM([ReviewNotes]))) > 0");
            });
            b.HasKey(x => x.Id);

            InstitutionDataColumns.Configure(b);

            b.Property(x => x.Status).HasConversion<byte>();
            b.Property(x => x.ReviewNotes).HasMaxLength(1000);
            b.Property(x => x.RequestedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.ReviewedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            // Requests of a deleted user disappear with the user (keeps Admin > Users > Delete working).
            b.HasOne(x => x.RequestedBy).WithMany()
                .HasForeignKey(x => x.RequestedByUserId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.Institution).WithMany()
                .HasForeignKey(x => x.InstitutionId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(x => x.PreviousRequest).WithMany()
                .HasForeignKey(x => x.PreviousRequestId)
                .OnDelete(DeleteBehavior.Restrict);

            // ReviewedByUserId: audit stamp, no foreign key (see InstitutionConfiguration).

            b.HasIndex(x => new { x.Status, x.RequestedAt });
            b.HasIndex(x => x.RequestedByUserId);
            b.HasIndex(x => x.InstitutionId).IsUnique().HasFilter("[InstitutionId] IS NOT NULL");
        }
    }
}
