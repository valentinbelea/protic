using DocumentPortal.Models.SchoolYears;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.SchoolYears
{
    public class SchoolYearConfiguration : IEntityTypeConfiguration<SchoolYear>
    {
        public const int NameMaxLength = 20;

        public void Configure(EntityTypeBuilder<SchoolYear> b)
        {
            b.ToTable("SchoolYears", t =>
            {
                t.HasCheckConstraint("CK_SchoolYears_Dates", "[EndDate] > [StartDate]");
                t.HasCheckConstraint("CK_SchoolYears_WorkingDays", "[WorkingDaysMask] BETWEEN 1 AND 127");
                t.HasCheckConstraint("CK_SchoolYears_WeekMode",
                    "[WeekMode] = 0 OR ([WeekMode] = 1 AND [WeekAReferenceDate] IS NOT NULL)");
                t.HasCheckConstraint("CK_SchoolYears_Status", "[Status] IN (0, 1, 2)");
                t.HasCheckConstraint("CK_SchoolYears_ClosedNotCurrent", "NOT ([IsCurrent] = 1 AND [Status] = 2)");
                t.HasCheckConstraint("CK_SchoolYears_CopiedFrom", "[CopiedFromSchoolYearId] IS NULL OR [CopiedFromSchoolYearId] <> [Id]");
            });
            b.HasKey(x => x.Id);
            // Target of the composite foreign key of CalendarPeriods (keeps periods in the year's institution).
            b.HasAlternateKey(x => new { x.Id, x.InstitutionId });

            b.Property(x => x.Name).HasMaxLength(NameMaxLength).IsRequired();
            b.Property(x => x.WorkingDaysMask).HasDefaultValue(SchoolYear.DefaultWorkingDays);
            b.Property(x => x.WeekMode).HasConversion<byte>().HasDefaultValue(WeekMode.Single);
            b.Property(x => x.Status).HasConversion<byte>().HasDefaultValue(SchoolYearStatus.Draft);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne(x => x.Institution).WithMany()
                .HasForeignKey(x => x.InstitutionId)
                .OnDelete(DeleteBehavior.Restrict);
            // Same institution is checked by the service (copying is not implemented yet).
            b.HasOne(x => x.CopiedFromSchoolYear).WithMany()
                .HasForeignKey(x => x.CopiedFromSchoolYearId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.InstitutionId, x.Name }).IsUnique();
            b.HasIndex(x => new { x.InstitutionId, x.StartDate });
            // One current year per institution.
            b.HasIndex(x => x.InstitutionId).IsUnique().HasFilter("[IsCurrent] = 1")
                .HasDatabaseName("UX_SchoolYears_InstitutionId_Current");
            b.HasIndex(x => x.CopiedFromSchoolYearId);
        }
    }

    public class CalendarPeriodConfiguration : IEntityTypeConfiguration<CalendarPeriod>
    {
        public const int NameMaxLength = 150;
        public const int NotesMaxLength = 1000;

        public void Configure(EntityTypeBuilder<CalendarPeriod> b)
        {
            b.ToTable("CalendarPeriods", t =>
            {
                t.HasCheckConstraint("CK_CalendarPeriods_Dates", "[EndDate] >= [StartDate]");
                t.HasCheckConstraint("CK_CalendarPeriods_Type", "[Type] BETWEEN 1 AND 10");
                // Recovery days follow the timetable of another weekday; other periods never do.
                t.HasCheckConstraint("CK_CalendarPeriods_Recovery",
                    "([Type] = 8 AND [ActsAsDayOfWeek] BETWEEN 1 AND 7 AND [HasRegularClasses] = 1 AND [StartDate] = [EndDate])"
                    + " OR ([Type] <> 8 AND [ActsAsDayOfWeek] IS NULL)");
                // Vacations, public holidays and class suspensions never have regular classes.
                t.HasCheckConstraint("CK_CalendarPeriods_NoClasses", "[Type] NOT IN (2, 3, 10) OR [HasRegularClasses] = 0");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Type).HasConversion<byte>();
            b.Property(x => x.Name).HasMaxLength(NameMaxLength).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(NotesMaxLength);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            // Composite key: a period always belongs to a year of the same institution.
            b.HasOne(x => x.SchoolYear).WithMany(y => y.Periods)
                .HasForeignKey(x => new { x.SchoolYearId, x.InstitutionId })
                .HasPrincipalKey(y => new { y.Id, y.InstitutionId })
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.SchoolYearId, x.StartDate });
        }
    }
}
