using DocumentPortal.Models.Institutions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.Institutions
{
    public class UserInstitutionConfiguration : IEntityTypeConfiguration<UserInstitution>
    {
        public void Configure(EntityTypeBuilder<UserInstitution> b)
        {
            b.ToTable("UserInstitutions");
            b.HasKey(x => x.Id);
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");

            // Memberships go away with the user (existing user deletion keeps working);
            // institutions are never deleted while they have members.
            b.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Institution).WithMany(i => i.Members)
                .HasForeignKey(x => x.InstitutionId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.UserId, x.InstitutionId }).IsUnique();
            b.HasIndex(x => x.InstitutionId);
            // One default institution per user.
            b.HasIndex(x => x.UserId).IsUnique().HasFilter("[IsDefault] = 1")
                .HasDatabaseName("UX_UserInstitutions_UserId_Default");
        }
    }

    public class UserInstitutionRoleConfiguration : IEntityTypeConfiguration<UserInstitutionRole>
    {
        public void Configure(EntityTypeBuilder<UserInstitutionRole> b)
        {
            b.ToTable("UserInstitutionRoles");
            b.HasKey(x => new { x.UserInstitutionId, x.InstitutionRoleId });
            b.Property(x => x.AssignedAt).HasColumnType("datetime2(0)");

            b.HasOne(x => x.UserInstitution).WithMany(m => m.Roles)
                .HasForeignKey(x => x.UserInstitutionId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.InstitutionRole).WithMany()
                .HasForeignKey(x => x.InstitutionRoleId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => x.InstitutionRoleId);
        }
    }
}
