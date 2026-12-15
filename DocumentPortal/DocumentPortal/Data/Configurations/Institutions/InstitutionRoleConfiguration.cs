using DocumentPortal.Models.Institutions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.Institutions
{
    public class InstitutionRoleConfiguration : IEntityTypeConfiguration<InstitutionRole>
    {
        public void Configure(EntityTypeBuilder<InstitutionRole> b)
        {
            b.ToTable("InstitutionRoles");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Code).HasMaxLength(50).IsRequired();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();

            b.HasData(
                new InstitutionRole { Id = 1, Code = InstitutionRoleCodes.InstitutionAdmin, Name = "Institution administrator", SortOrder = 1 },
                new InstitutionRole { Id = 2, Code = InstitutionRoleCodes.TimetableManager, Name = "Timetable manager", SortOrder = 2 },
                new InstitutionRole { Id = 3, Code = InstitutionRoleCodes.Director, Name = "Director", SortOrder = 3 },
                new InstitutionRole { Id = 4, Code = InstitutionRoleCodes.Secretariat, Name = "Secretariat", SortOrder = 4 },
                new InstitutionRole { Id = 5, Code = InstitutionRoleCodes.Teacher, Name = "Teacher", SortOrder = 5 },
                new InstitutionRole { Id = 6, Code = InstitutionRoleCodes.Viewer, Name = "Viewer", SortOrder = 6 });
        }
    }
}
