using DocumentPortal.Data.Configurations.Subjects;
using DocumentPortal.Models.Classes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.Classes
{
    public static class ClassLimits
    {
        public const int Suffix = 10;
        public const int DisplayName = 30;
        public const int Language = 50;
        public const int Notes = 500;
        public const int MaxStudents = 999;
        public const int SetName = 50;
        public const int SetDescription = 500;
        public const int GroupCode = 10;
        public const int GroupName = 50;
        public const int MaxGroups = 26;
        public const int MaxDisplayOrder = 9999;
    }

    public class StudentClassConfiguration : IEntityTypeConfiguration<StudentClass>
    {
        public void Configure(EntityTypeBuilder<StudentClass> b)
        {
            b.ToTable("StudentClasses", t =>
            {
                t.HasCheckConstraint("CK_StudentClasses_StudentCount", $"[StudentCount] BETWEEN 0 AND {ClassLimits.MaxStudents}");
                t.HasCheckConstraint("CK_StudentClasses_Color", "[Color] " + SubjectLimits.ColorCheck);
                t.HasCheckConstraint("CK_StudentClasses_Suffix", "LEN([Suffix]) > 0");
            });
            b.HasKey(x => x.Id);
            // Targets of the composite foreign keys of the sets and of the promotion link.
            b.HasAlternateKey(x => new { x.Id, x.InstitutionId });
            b.Property(x => x.Suffix).HasMaxLength(ClassLimits.Suffix).IsRequired();
            b.Property(x => x.DisplayName).HasMaxLength(ClassLimits.DisplayName).IsRequired();
            b.Property(x => x.TeachingLanguage).HasMaxLength(ClassLimits.Language);
            b.Property(x => x.Color).HasMaxLength(7).IsUnicode(false).IsFixedLength().IsRequired();
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.IsShiftInherited).HasDefaultValue(true);
            b.Property(x => x.Notes).HasMaxLength(ClassLimits.Notes);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            // Every reference is a composite key with the institution, so a class never points to another institution.
            b.HasOne(x => x.SchoolYear).WithMany()
                .HasForeignKey(x => new { x.SchoolYearId, x.InstitutionId })
                .HasPrincipalKey(y => new { y.Id, y.InstitutionId })
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.GradeLevel).WithMany()
                .HasForeignKey(x => new { x.GradeLevelId, x.InstitutionId })
                .HasPrincipalKey(l => new { l.Id, l.InstitutionId })
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Specialization).WithMany()
                .HasForeignKey(x => new { x.SpecializationId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.StudyRegime).WithMany()
                .HasForeignKey(x => new { x.StudyRegimeId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.IntensiveSubject).WithMany()
                .HasForeignKey(x => new { x.IntensiveSubjectId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            // The shift belongs to the class's school year (key with the year).
            b.HasOne(x => x.Shift).WithMany()
                .HasForeignKey(x => new { x.ShiftId, x.SchoolYearId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.SchoolYearId, s.InstitutionId })
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.HomeRoom).WithMany()
                .HasForeignKey(x => new { x.HomeRoomId, x.InstitutionId })
                .HasPrincipalKey(r => new { r.Id, r.InstitutionId })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.FormTeacher).WithMany()
                .HasForeignKey(x => new { x.FormTeacherInstitutionId, x.InstitutionId })
                .HasPrincipalKey(t => new { t.Id, t.InstitutionId })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.PreviousYearClass).WithMany()
                .HasForeignKey(x => new { x.PreviousYearClassId, x.InstitutionId })
                .HasPrincipalKey(c => new { c.Id, c.InstitutionId })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.SchoolYearId, x.GradeLevelId, x.Suffix }).IsUnique();
            // A class of the previous year is promoted at most once (running the promotion again creates no duplicates).
            b.HasIndex(x => x.PreviousYearClassId).IsUnique().HasFilter("[PreviousYearClassId] IS NOT NULL")
                .HasDatabaseName("UX_StudentClasses_PreviousYearClass");
            b.HasIndex(x => new { x.SchoolYearId, x.InstitutionId });
        }
    }

    public class StudentGroupSetConfiguration : IEntityTypeConfiguration<StudentGroupSet>
    {
        public void Configure(EntityTypeBuilder<StudentGroupSet> b)
        {
            b.ToTable("StudentGroupSets");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.Id, x.InstitutionId });
            // Target of the groups' key: a group stays in the class of its set.
            b.HasAlternateKey(x => new { x.Id, x.StudentClassId, x.InstitutionId });
            b.Property(x => x.Name).HasMaxLength(ClassLimits.SetName).IsRequired();
            b.Property(x => x.Description).HasMaxLength(ClassLimits.SetDescription);
            b.Property(x => x.CoversWholeClass).HasDefaultValue(true);
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasOne(x => x.StudentClass).WithMany(c => c.GroupSets)
                .HasForeignKey(x => new { x.StudentClassId, x.InstitutionId })
                .HasPrincipalKey(c => new { c.Id, c.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.StudentClassId, x.Name }).IsUnique();
        }
    }

    public class StudentGroupConfiguration : IEntityTypeConfiguration<StudentGroup>
    {
        public void Configure(EntityTypeBuilder<StudentGroup> b)
        {
            b.ToTable("StudentGroups", t =>
            {
                t.HasCheckConstraint("CK_StudentGroups_StudentCount", $"[StudentCount] BETWEEN 0 AND {ClassLimits.MaxStudents}");
                t.HasCheckConstraint("CK_StudentGroups_Color", "[Color] " + SubjectLimits.ColorCheck);
                t.HasCheckConstraint("CK_StudentGroups_DisplayOrder", $"[DisplayOrder] BETWEEN 0 AND {ClassLimits.MaxDisplayOrder}");
            });
            b.HasKey(x => x.Id);
            // Key used later by the timetable entries of a group (the group and its class together).
            b.HasAlternateKey(x => new { x.Id, x.StudentClassId });
            b.Property(x => x.Code).HasMaxLength(ClassLimits.GroupCode).IsRequired();
            b.Property(x => x.Name).HasMaxLength(ClassLimits.GroupName).IsRequired();
            b.Property(x => x.Color).HasMaxLength(7).IsUnicode(false).IsFixedLength().IsRequired();
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasOne(x => x.GroupSet).WithMany(s => s.Groups)
                .HasForeignKey(x => new { x.StudentGroupSetId, x.StudentClassId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.StudentClassId, s.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Subject).WithMany()
                .HasForeignKey(x => new { x.SubjectId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.StudentGroupSetId, x.Code }).IsUnique();
        }
    }

    public class StudentGroupSetSubjectConfiguration : IEntityTypeConfiguration<StudentGroupSetSubject>
    {
        public void Configure(EntityTypeBuilder<StudentGroupSetSubject> b)
        {
            b.ToTable("StudentGroupSetSubjects");
            b.HasKey(x => x.Id);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.HasOne(x => x.GroupSet).WithMany(s => s.Subjects)
                .HasForeignKey(x => new { x.StudentGroupSetId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Subject).WithMany()
                .HasForeignKey(x => new { x.SubjectId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId })
                .OnDelete(DeleteBehavior.Restrict);
            // The activity, when given, is one of the subject's activities; removing it from the subject drops the link.
            b.HasOne<Models.Subjects.SubjectActivityType>().WithMany()
                .HasForeignKey(x => new { x.SubjectId, x.ActivityTypeId })
                .HasPrincipalKey(a => new { a.SubjectId, a.ActivityTypeId })
                .IsRequired(false).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.ActivityType).WithMany()
                .HasForeignKey(x => x.ActivityTypeId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            // NULLs are equal in a unique index: one "every activity" row per subject.
            b.HasIndex(x => new { x.StudentGroupSetId, x.SubjectId, x.ActivityTypeId }).IsUnique().HasFilter(null)
                .HasDatabaseName("UX_StudentGroupSetSubjects_Set_Subject_Activity");
        }
    }
}
