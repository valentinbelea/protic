using DocumentPortal.Data.Configurations.Subjects;
using DocumentPortal.Models;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Models.Teachers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.Teachers
{
    public static class TeacherLimits
    {
        public const int Name = 100;
        public const int Title = 30;
        public const int Email = 200;
        public const int Phone = 30;
        public const int ShortCode = 10;
        public const int DisplayName = 50;
        public const int Notes = 1000;
        /// <summary>Upper bound of the weekly hours (norm and maximum); values are multiples of 0.5.</summary>
        public const int MaxWeeklyHours = 80;
        public const int MaxDailyHours = 16;
        public const int MaxGapsPerDay = 10;
        public const int MaxGapsPerWeek = 50;
        public const int MaxFreeDays = 6;
    }

    public class TeacherConfiguration : IEntityTypeConfiguration<Teacher>
    {
        public void Configure(EntityTypeBuilder<Teacher> b)
        {
            b.ToTable("Teachers");
            b.HasKey(x => x.Id);
            b.Property(x => x.FirstName).HasMaxLength(TeacherLimits.Name).IsRequired();
            b.Property(x => x.LastName).HasMaxLength(TeacherLimits.Name).IsRequired();
            b.Property(x => x.Title).HasMaxLength(TeacherLimits.Title);
            b.Property(x => x.Email).HasMaxLength(TeacherLimits.Email);
            b.Property(x => x.Phone).HasMaxLength(TeacherLimits.Phone);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();
            b.Ignore(x => x.FullName);

            // A user account has at most one teacher identity.
            b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
            b.HasIndex(x => x.UserId).IsUnique().HasFilter("[UserId] IS NOT NULL").HasDatabaseName("UX_Teachers_UserId");
            b.HasIndex(x => new { x.LastName, x.FirstName });
        }
    }

    public class TeacherInstitutionConfiguration : IEntityTypeConfiguration<TeacherInstitution>
    {
        public void Configure(EntityTypeBuilder<TeacherInstitution> b)
        {
            b.ToTable("TeacherInstitutions", t => t.HasCheckConstraint("CK_TeacherInstitutions_Color", "[Color] " + SubjectLimits.ColorCheck));
            b.HasKey(x => x.Id);
            // Target of the composite foreign keys that keep subjects and yearly settings in the same institution.
            b.HasAlternateKey(x => new { x.Id, x.InstitutionId });
            b.Property(x => x.ShortCode).HasMaxLength(TeacherLimits.ShortCode).IsRequired();
            b.Property(x => x.DisplayName).HasMaxLength(TeacherLimits.DisplayName).IsRequired();
            b.Property(x => x.Color).HasMaxLength(7).IsUnicode(false).IsFixedLength().IsRequired();
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.Notes).HasMaxLength(TeacherLimits.Notes);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne(x => x.Teacher).WithMany(t => t.Institutions).HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Institution>().WithMany().HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.TeacherId, x.InstitutionId }).IsUnique();
            b.HasIndex(x => new { x.InstitutionId, x.ShortCode }).IsUnique();
        }
    }

    public class TeacherSubjectConfiguration : IEntityTypeConfiguration<TeacherSubject>
    {
        public void Configure(EntityTypeBuilder<TeacherSubject> b)
        {
            b.ToTable("TeacherSubjects", t => t.HasCheckConstraint("CK_TeacherSubjects_PrimaryActive", "[IsPrimary] = 0 OR [IsActive] = 1"));
            b.HasKey(x => new { x.TeacherInstitutionId, x.SubjectId });
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");

            // Teacher and subject of the same institution (composite keys).
            b.HasOne(x => x.TeacherInstitution).WithMany(t => t.Subjects)
                .HasForeignKey(x => new { x.TeacherInstitutionId, x.InstitutionId })
                .HasPrincipalKey(t => new { t.Id, t.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Subject).WithMany()
                .HasForeignKey(x => new { x.SubjectId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId })
                .OnDelete(DeleteBehavior.Restrict);

            // At most one active primary subject per teacher in an institution.
            b.HasIndex(x => x.TeacherInstitutionId).IsUnique().HasFilter("[IsPrimary] = 1 AND [IsActive] = 1")
                .HasDatabaseName("UX_TeacherSubjects_Primary");
            b.HasIndex(x => new { x.SubjectId, x.InstitutionId });
        }
    }

    public class TeacherYearSettingConfiguration : IEntityTypeConfiguration<TeacherYearSetting>
    {
        public void Configure(EntityTypeBuilder<TeacherYearSetting> b)
        {
            const int w = TeacherLimits.MaxWeeklyHours, d = TeacherLimits.MaxDailyHours;
            b.ToTable("TeacherYearSettings", t =>
            {
                t.HasCheckConstraint("CK_TeacherYearSettings_EmploymentType", "[EmploymentType] IS NULL OR [EmploymentType] BETWEEN 1 AND 5");
                t.HasCheckConstraint("CK_TeacherYearSettings_Norm",
                    $"[TeachingNormHours] IS NULL OR ([TeachingNormHours] BETWEEN 0 AND {w} AND [TeachingNormHours] * 2 = FLOOR([TeachingNormHours] * 2))");
                t.HasCheckConstraint("CK_TeacherYearSettings_MaxWeekly",
                    $"[MaxWeeklyHours] IS NULL OR ([MaxWeeklyHours] > 0 AND [MaxWeeklyHours] <= {w} AND [MaxWeeklyHours] * 2 = FLOOR([MaxWeeklyHours] * 2))");
                t.HasCheckConstraint("CK_TeacherYearSettings_NormMax",
                    "[TeachingNormHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [MaxWeeklyHours] >= [TeachingNormHours]");
                t.HasCheckConstraint("CK_TeacherYearSettings_Daily",
                    $"([MinDailyHours] IS NULL OR [MinDailyHours] BETWEEN 1 AND {d}) AND ([MaxDailyHours] IS NULL OR [MaxDailyHours] BETWEEN 1 AND {d})"
                    + " AND ([MinDailyHours] IS NULL OR [MaxDailyHours] IS NULL OR [MinDailyHours] <= [MaxDailyHours])");
                t.HasCheckConstraint("CK_TeacherYearSettings_Gaps",
                    $"([MaxGapsPerDay] IS NULL OR [MaxGapsPerDay] <= {TeacherLimits.MaxGapsPerDay}) AND ([MaxGapsPerWeek] IS NULL OR [MaxGapsPerWeek] <= {TeacherLimits.MaxGapsPerWeek})"
                    + " AND ([MaxGapsPerDay] IS NULL OR [MaxGapsPerWeek] IS NULL OR [MaxGapsPerDay] <= [MaxGapsPerWeek])");
                t.HasCheckConstraint("CK_TeacherYearSettings_FreeDays", $"[DesiredFreeDays] IS NULL OR [DesiredFreeDays] <= {TeacherLimits.MaxFreeDays}");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.EmploymentType).HasConversion<byte?>();
            b.Property(x => x.TeachingNormHours).HasPrecision(4, 1);
            b.Property(x => x.MaxWeeklyHours).HasPrecision(4, 1);
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.Notes).HasMaxLength(TeacherLimits.Notes);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne(x => x.TeacherInstitution).WithMany(t => t.YearSettings)
                .HasForeignKey(x => new { x.TeacherInstitutionId, x.InstitutionId })
                .HasPrincipalKey(t => new { t.Id, t.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            // A school year with teacher settings is not deleted (SchoolYearService refuses it).
            b.HasOne(x => x.SchoolYear).WithMany()
                .HasForeignKey(x => new { x.SchoolYearId, x.InstitutionId })
                .HasPrincipalKey(y => new { y.Id, y.InstitutionId })
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.TeacherInstitutionId, x.SchoolYearId }).IsUnique();
            b.HasIndex(x => new { x.SchoolYearId, x.InstitutionId });
        }
    }
}
