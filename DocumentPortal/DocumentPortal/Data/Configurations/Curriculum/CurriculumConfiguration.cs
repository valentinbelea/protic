using System;
using System.Linq;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.Structure;
using DocumentPortal.Models.Subjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentPortal.Data.Configurations.Curriculum
{
    public static class CurriculumLimits
    {
        public const int StandardCode = 20;
        public const int StandardName = 150;
        public const int StandardShortName = 30;
        public const int Description = 500;
        public const int EntryCode = 20;
        public const int EntryName = 150;
        public const int TemplateCode = 30;
        public const int TemplateName = 200;
        public const int TemplateDescription = 1000;
        public const int DocumentName = 300;
        public const int DocumentNumber = 50;
        public const int Annex = 100;
        public const int Url = 500;
        public const int TemplateNotes = 4000;
        public const int GradeNotes = 500;
        public const int Label = 150;
        public const int ItemNotes = 1000;
        public const int PositionCode = 10;
        public const int TeacherGroupCode = 20;
        public const int SourceIssues = 2000;
        public const int CellNotes = 500;
        public const int MethodNotes = 1000;
        public const int MaxDisplayOrder = 9999;
        public const int MaxVersion = 999;
        public const decimal MaxWeeklyHours = 60m;
        public const short MaxAnnualHours = 2000;
        public const short MinYear = 1990;
        public const short MaxYear = 2100;
        public static readonly DateTime SeedDate = new(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc);
    }

    public class StandardNomenclatureItemConfiguration : IEntityTypeConfiguration<StandardNomenclatureItem>
    {
        public void Configure(EntityTypeBuilder<StandardNomenclatureItem> b)
        {
            b.ToTable("StandardNomenclatureItems", t =>
            {
                t.HasCheckConstraint("CK_StandardNomenclatureItems_Kind", "[Kind] BETWEEN 1 AND 8");
                t.HasCheckConstraint("CK_StandardNomenclatureItems_Grades",
                    "([Kind] = 1 AND [GradeFrom] IS NOT NULL AND [GradeTo] IS NOT NULL AND [GradeFrom] <= [GradeTo] AND [GradeTo] <= 14)"
                    + " OR ([Kind] <> 1 AND [GradeFrom] IS NULL AND [GradeTo] IS NULL)");
                t.HasCheckConstraint("CK_StandardNomenclatureItems_Parent",
                    "([Kind] IN (3, 4) AND [ParentId] IS NOT NULL) OR ([Kind] NOT IN (3, 4) AND [ParentId] IS NULL)");
                t.HasCheckConstraint("CK_StandardNomenclatureItems_DisplayOrder", $"[DisplayOrder] BETWEEN 0 AND {CurriculumLimits.MaxDisplayOrder}");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Kind).HasConversion<byte>();
            b.Property(x => x.Code).HasMaxLength(CurriculumLimits.StandardCode).IsRequired();
            b.Property(x => x.Name).HasMaxLength(CurriculumLimits.StandardName).IsRequired();
            b.Property(x => x.ShortName).HasMaxLength(CurriculumLimits.StandardShortName);
            b.Property(x => x.Description).HasMaxLength(CurriculumLimits.Description);
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasOne(x => x.Parent).WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.Kind, x.Code }).IsUnique();
            b.HasIndex(x => x.ParentId);

            b.HasData(CurriculumSeed.StandardItems.Select((s, i) => new
            {
                s.Id, s.Kind, s.Code, s.Name, s.ShortName, Description = (string?)null, s.ParentId, s.GradeFrom, s.GradeTo,
                DisplayOrder = (i + 1) * 10 % 10000, IsActive = true, CreatedAt = CurriculumLimits.SeedDate,
                CreatedByUserId = (int?)null, UpdatedAt = (DateTime?)null, UpdatedByUserId = (int?)null
            }));
        }
    }

    internal static class CatalogEntryMapping
    {
        public static void Configure<T>(EntityTypeBuilder<T> b, string table, System.Collections.Generic.IEnumerable<CurriculumSeed.Entry> seed)
            where T : CurriculumCatalogEntry
        {
            b.ToTable(table, t => t.HasCheckConstraint($"CK_{table}_DisplayOrder", $"[DisplayOrder] BETWEEN 0 AND {CurriculumLimits.MaxDisplayOrder}"));
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(CurriculumLimits.EntryCode).IsRequired();
            b.Property(x => x.Name).HasMaxLength(CurriculumLimits.EntryName).IsRequired();
            b.Property(x => x.Description).HasMaxLength(CurriculumLimits.Description);
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasIndex(x => x.Name).IsUnique();
            b.HasData(seed.Select(e => new
            {
                e.Id, e.Code, e.Name, e.Description, DisplayOrder = e.Id * 10, IsActive = true, CreatedAt = CurriculumLimits.SeedDate,
                CreatedByUserId = (int?)null, UpdatedAt = (DateTime?)null, UpdatedByUserId = (int?)null
            }));
        }
    }

    public class CurriculumComponentConfiguration : IEntityTypeConfiguration<CurriculumComponent>
    {
        public void Configure(EntityTypeBuilder<CurriculumComponent> b) =>
            CatalogEntryMapping.Configure(b, "CurriculumComponents", CurriculumSeed.Components);
    }

    public class CurriculumAreaConfiguration : IEntityTypeConfiguration<CurriculumArea>
    {
        public void Configure(EntityTypeBuilder<CurriculumArea> b) =>
            CatalogEntryMapping.Configure(b, "CurriculumAreas", CurriculumSeed.Areas);
    }

    public class CurriculumTemplateConfiguration : IEntityTypeConfiguration<CurriculumTemplate>
    {
        public void Configure(EntityTypeBuilder<CurriculumTemplate> b)
        {
            b.ToTable("CurriculumTemplates", t =>
            {
                t.HasCheckConstraint("CK_CurriculumTemplates_Status", "[Status] BETWEEN 1 AND 3");
                t.HasCheckConstraint("CK_CurriculumTemplates_Version", $"[VersionNumber] BETWEEN 1 AND {CurriculumLimits.MaxVersion}");
                t.HasCheckConstraint("CK_CurriculumTemplates_EntryGrade", "[EntryGradeNumber] BETWEEN 0 AND 14");
                t.HasCheckConstraint("CK_CurriculumTemplates_Cohorts",
                    "[ApplicableFromCohortYear] IS NULL OR [ApplicableToCohortYear] IS NULL OR [ApplicableFromCohortYear] <= [ApplicableToCohortYear]");
                t.HasCheckConstraint("CK_CurriculumTemplates_Effective",
                    "[EffectiveFromSchoolYear] IS NULL OR [EffectiveToSchoolYear] IS NULL OR [EffectiveFromSchoolYear] <= [EffectiveToSchoolYear]");
                t.HasCheckConstraint("CK_CurriculumTemplates_Years",
                    $"COALESCE([ApplicableFromCohortYear], {CurriculumLimits.MinYear}) BETWEEN {CurriculumLimits.MinYear} AND {CurriculumLimits.MaxYear}"
                    + $" AND COALESCE([ApplicableToCohortYear], {CurriculumLimits.MinYear}) BETWEEN {CurriculumLimits.MinYear} AND {CurriculumLimits.MaxYear}"
                    + $" AND COALESCE([EffectiveFromSchoolYear], {CurriculumLimits.MinYear}) BETWEEN {CurriculumLimits.MinYear} AND {CurriculumLimits.MaxYear}"
                    + $" AND COALESCE([EffectiveToSchoolYear], {CurriculumLimits.MinYear}) BETWEEN {CurriculumLimits.MinYear} AND {CurriculumLimits.MaxYear}");
                // Only global templates can be official; a global template has no own nomenclature of an institution.
                t.HasCheckConstraint("CK_CurriculumTemplates_Official", "[IsOfficial] = 0 OR [InstitutionId] IS NULL");
                t.HasCheckConstraint("CK_CurriculumTemplates_GlobalScope",
                    "[InstitutionId] IS NOT NULL OR ([EducationCycleId] IS NULL AND [EducationTrackId] IS NULL AND [ProfileId] IS NULL"
                    + " AND [SpecializationId] IS NULL AND [StudyRegimeId] IS NULL AND [EducationCycleCode] IS NOT NULL AND [IsModifiedFromSource] = 0)");
                t.HasCheckConstraint("CK_CurriculumTemplates_InstitutionCycle", "[InstitutionId] IS NULL OR [EducationCycleId] IS NOT NULL");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(CurriculumLimits.TemplateCode).IsRequired();
            b.Property(x => x.Name).HasMaxLength(CurriculumLimits.TemplateName).IsRequired();
            b.Property(x => x.Description).HasMaxLength(CurriculumLimits.TemplateDescription);
            b.Property(x => x.Status).HasConversion<byte>();
            b.Property(x => x.SourceContentHash).HasMaxLength(64).IsUnicode(false).IsFixedLength();
            b.Property(x => x.SourceIssues).HasMaxLength(CurriculumLimits.SourceIssues);
            foreach (var p in new[] { nameof(CurriculumTemplate.EducationCycleCode), nameof(CurriculumTemplate.EducationTrackCode),
                         nameof(CurriculumTemplate.ProfileCode), nameof(CurriculumTemplate.SpecializationCode),
                         nameof(CurriculumTemplate.StudyRegimeCode), nameof(CurriculumTemplate.TeachingLanguageCode) })
                b.Property(p).HasMaxLength(CurriculumLimits.StandardCode);
            b.Property(x => x.EducationFormCode).HasMaxLength(CurriculumLimits.StandardCode).IsRequired();
            b.Property(x => x.SourceDocumentName).HasMaxLength(CurriculumLimits.DocumentName);
            b.Property(x => x.SourceDocumentNumber).HasMaxLength(CurriculumLimits.DocumentNumber);
            b.Property(x => x.SourceDocumentDate).HasColumnType("date");
            b.Property(x => x.SourceAnnex).HasMaxLength(CurriculumLimits.Annex);
            b.Property(x => x.SourceUrl).HasMaxLength(CurriculumLimits.Url);
            b.Property(x => x.Notes).HasMaxLength(CurriculumLimits.TemplateNotes);
            b.Property(x => x.PublishedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.ArchivedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne<Institution>().WithMany().HasForeignKey(x => x.InstitutionId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.SourceTemplate).WithMany().HasForeignKey(x => x.SourceTemplateId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.PreviousVersion).WithMany().HasForeignKey(x => x.PreviousVersionId).OnDelete(DeleteBehavior.Restrict);
            // Own nomenclature: composite keys keep it in the institution of the template (not checked when InstitutionId is NULL,
            // but a global template has none of them: CK_CurriculumTemplates_GlobalScope).
            b.HasOne(x => x.EducationCycle).WithMany().HasForeignKey(x => new { x.EducationCycleId, x.InstitutionId })
                .HasPrincipalKey(c => new { c.Id, c.InstitutionId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.EducationTrack).WithMany().HasForeignKey(x => new { x.EducationTrackId, x.InstitutionId })
                .HasPrincipalKey(c => new { c.Id, c.InstitutionId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Profile).WithMany().HasForeignKey(x => new { x.ProfileId, x.InstitutionId })
                .HasPrincipalKey(c => new { c.Id, c.InstitutionId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Specialization).WithMany().HasForeignKey(x => new { x.SpecializationId, x.InstitutionId })
                .HasPrincipalKey(c => new { c.Id, c.InstitutionId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.StudyRegime).WithMany().HasForeignKey(x => new { x.StudyRegimeId, x.InstitutionId })
                .HasPrincipalKey(c => new { c.Id, c.InstitutionId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);

            // A family = (InstitutionId, Code); NULL InstitutionId (global) is one value for a unique index in SQL Server.
            b.HasIndex(x => new { x.InstitutionId, x.Code, x.VersionNumber }).IsUnique().HasFilter(null)
                .HasDatabaseName("UX_CurriculumTemplates_Family_Version");
            // Linear history: a version has at most one successor.
            b.HasIndex(x => x.PreviousVersionId).IsUnique().HasFilter("[PreviousVersionId] IS NOT NULL");
            // A global version is taken over at most once by an institution (no duplicates).
            b.HasIndex(x => new { x.InstitutionId, x.SourceTemplateId }).HasDatabaseName("IX_CurriculumTemplates_Source");
            b.HasIndex(x => new { x.Status, x.EducationCycleCode });
        }
    }

    public class CurriculumTemplateGradeConfiguration : IEntityTypeConfiguration<CurriculumTemplateGrade>
    {
        public void Configure(EntityTypeBuilder<CurriculumTemplateGrade> b)
        {
            b.ToTable("CurriculumTemplateGrades", t =>
            {
                t.HasCheckConstraint("CK_CurriculumTemplateGrades_GradeNumber", "[GradeNumber] BETWEEN 0 AND 14");
                t.HasCheckConstraint("CK_CurriculumTemplateGrades_DisplayOrder", $"[DisplayOrder] BETWEEN 0 AND {CurriculumLimits.MaxDisplayOrder}");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.Id, x.CurriculumTemplateId });
            b.Property(x => x.Notes).HasMaxLength(CurriculumLimits.GradeNotes);
            b.HasOne(x => x.Template).WithMany(t => t.Grades).HasForeignKey(x => x.CurriculumTemplateId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.CurriculumTemplateId, x.GradeNumber }).IsUnique();
        }
    }

    public class CurriculumTemplateItemConfiguration : IEntityTypeConfiguration<CurriculumTemplateItem>
    {
        public void Configure(EntityTypeBuilder<CurriculumTemplateItem> b)
        {
            b.ToTable("CurriculumTemplateItems", t =>
            {
                t.HasCheckConstraint("CK_CurriculumTemplateItems_Requirement", "[Requirement] BETWEEN 1 AND 2");
                t.HasCheckConstraint("CK_CurriculumTemplateItems_DisplayOrder", $"[DisplayOrder] BETWEEN 0 AND {CurriculumLimits.MaxDisplayOrder}");
                t.HasCheckConstraint("CK_CurriculumTemplateItems_Subject",
                    "[StandardSubjectId] IS NOT NULL OR [SubjectId] IS NOT NULL OR LEN([Label]) > 0");
                t.HasCheckConstraint("CK_CurriculumTemplateItems_GlobalSubject", "[InstitutionId] IS NOT NULL OR [SubjectId] IS NULL");
                t.HasCheckConstraint("CK_CurriculumTemplateItems_RowNumber", "[RowNumber] >= 0");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.Id, x.CurriculumTemplateId });
            b.Property(x => x.Requirement).HasConversion<byte>();
            b.Property(x => x.Label).HasMaxLength(CurriculumLimits.Label);
            b.Property(x => x.PositionCode).HasMaxLength(CurriculumLimits.PositionCode);
            b.Property(x => x.TeacherGroupCode).HasMaxLength(CurriculumLimits.TeacherGroupCode);
            b.Property(x => x.Notes).HasMaxLength(CurriculumLimits.ItemNotes);
            b.Property(x => x.CreatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)");
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasOne(x => x.Template).WithMany(t => t.Items).HasForeignKey(x => x.CurriculumTemplateId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Area).WithMany().HasForeignKey(x => x.CurriculumAreaId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Component).WithMany().HasForeignKey(x => x.CurriculumComponentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.StandardSubject).WithMany().HasForeignKey(x => x.StandardSubjectId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Subject).WithMany().HasForeignKey(x => new { x.SubjectId, x.InstitutionId })
                .HasPrincipalKey(s => new { s.Id, s.InstitutionId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            // System type, or own type of the same institution: checked by the service.
            b.HasOne(x => x.ActivityType).WithMany().HasForeignKey(x => x.ActivityTypeId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.CurriculumTemplateId, x.DisplayOrder });
            // One line per component in a row of the matrix (NULL component counts as one value).
            b.HasIndex(x => new { x.CurriculumTemplateId, x.RowNumber, x.CurriculumComponentId }).IsUnique().HasFilter(null)
                .HasDatabaseName("UX_CurriculumTemplateItems_Row_Component");
        }
    }

    public class CurriculumTemplateItemHoursConfiguration : IEntityTypeConfiguration<CurriculumTemplateItemHours>
    {
        public void Configure(EntityTypeBuilder<CurriculumTemplateItemHours> b)
        {
            var max = CurriculumLimits.MaxWeeklyHours.ToString(System.Globalization.CultureInfo.InvariantCulture);
            b.ToTable("CurriculumTemplateItemHours", t =>
            {
                t.HasCheckConstraint("CK_CurriculumTemplateItemHours_Values",
                    $"([WeeklyHours] IS NULL OR [WeeklyHours] BETWEEN 0 AND {max})"
                    + $" AND ([MinWeeklyHours] IS NULL OR [MinWeeklyHours] BETWEEN 0 AND {max})"
                    + $" AND ([MaxWeeklyHours] IS NULL OR [MaxWeeklyHours] BETWEEN 0 AND {max})"
                    + $" AND ([AnnualHours] IS NULL OR [AnnualHours] BETWEEN 0 AND {CurriculumLimits.MaxAnnualHours})");
                t.HasCheckConstraint("CK_CurriculumTemplateItemHours_Interval",
                    "([MinWeeklyHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [MinWeeklyHours] <= [MaxWeeklyHours])"
                    + " AND ([WeeklyHours] IS NULL OR [MinWeeklyHours] IS NULL OR [WeeklyHours] >= [MinWeeklyHours])"
                    + " AND ([WeeklyHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [WeeklyHours] <= [MaxWeeklyHours])");
                t.HasCheckConstraint("CK_CurriculumTemplateItemHours_Any",
                    "[IsNotApplicable] = 1 OR [WeeklyHours] IS NOT NULL OR [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL OR [AnnualHours] IS NOT NULL");
                t.HasCheckConstraint("CK_CurriculumTemplateItemHours_ValueKind", "[ValueKind] BETWEEN 1 AND 3");
                t.HasCheckConstraint("CK_CurriculumTemplateItemHours_Requirement", "[Requirement] IS NULL OR [Requirement] BETWEEN 1 AND 2");
                // A cell that does not apply has no hours.
                t.HasCheckConstraint("CK_CurriculumTemplateItemHours_NotApplicable",
                    "[IsNotApplicable] = 0 OR ([WeeklyHours] IS NULL AND [MinWeeklyHours] IS NULL AND [MaxWeeklyHours] IS NULL AND [AnnualHours] IS NULL)");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.WeeklyHours).HasPrecision(5, 2);
            b.Property(x => x.MinWeeklyHours).HasPrecision(5, 2);
            b.Property(x => x.MaxWeeklyHours).HasPrecision(5, 2);
            b.Property(x => x.ValueKind).HasConversion<byte>().HasDefaultValue(CurriculumValueKind.Fixed).HasSentinel((CurriculumValueKind)0);
            b.Property(x => x.Requirement).HasConversion<byte?>();
            b.Property(x => x.Notes).HasMaxLength(CurriculumLimits.CellNotes);
            b.Property(x => x.MethodNotes).HasMaxLength(CurriculumLimits.MethodNotes);
            b.HasAlternateKey(x => new { x.Id, x.CurriculumTemplateId });
            // Item and grade of the same template (composite keys).
            b.HasOne(x => x.Item).WithMany(i => i.Hours).HasForeignKey(x => new { x.CurriculumTemplateItemId, x.CurriculumTemplateId })
                .HasPrincipalKey(i => new { i.Id, i.CurriculumTemplateId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Grade).WithMany().HasForeignKey(x => new { x.CurriculumTemplateGradeId, x.CurriculumTemplateId })
                .HasPrincipalKey(g => new { g.Id, g.CurriculumTemplateId }).OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(x => new { x.CurriculumTemplateItemId, x.CurriculumTemplateGradeId }).IsUnique();
            b.HasIndex(x => new { x.CurriculumTemplateGradeId, x.CurriculumTemplateId });
        }
    }

    public class CurriculumTemplateAreaConfiguration : IEntityTypeConfiguration<CurriculumTemplateArea>
    {
        public void Configure(EntityTypeBuilder<CurriculumTemplateArea> b)
        {
            b.ToTable("CurriculumTemplateAreas", t =>
                t.HasCheckConstraint("CK_CurriculumTemplateAreas_DisplayOrder", $"[DisplayOrder] BETWEEN 0 AND {CurriculumLimits.MaxDisplayOrder}"));
            b.HasKey(x => x.Id);
            b.HasOne(x => x.Template).WithMany(t => t.Areas).HasForeignKey(x => x.CurriculumTemplateId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Area).WithMany().HasForeignKey(x => x.CurriculumAreaId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.CurriculumTemplateId, x.CurriculumAreaId }).IsUnique();
            b.HasIndex(x => x.CurriculumAreaId);
        }
    }

    public class CurriculumTemplateComponentConfiguration : IEntityTypeConfiguration<CurriculumTemplateComponent>
    {
        public void Configure(EntityTypeBuilder<CurriculumTemplateComponent> b)
        {
            b.ToTable("CurriculumTemplateComponents", t =>
                t.HasCheckConstraint("CK_CurriculumTemplateComponents_DisplayOrder", $"[DisplayOrder] BETWEEN 0 AND {CurriculumLimits.MaxDisplayOrder}"));
            b.HasKey(x => x.Id);
            b.HasOne(x => x.Template).WithMany(t => t.Components).HasForeignKey(x => x.CurriculumTemplateId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Component).WithMany().HasForeignKey(x => x.CurriculumComponentId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.CurriculumTemplateId, x.CurriculumComponentId }).IsUnique();
            b.HasIndex(x => x.CurriculumComponentId);
        }
    }

    public class CurriculumTemplateReferenceTotalConfiguration : IEntityTypeConfiguration<CurriculumTemplateReferenceTotal>
    {
        public void Configure(EntityTypeBuilder<CurriculumTemplateReferenceTotal> b)
        {
            var max = CurriculumLimits.MaxWeeklyHours.ToString(System.Globalization.CultureInfo.InvariantCulture);
            b.ToTable("CurriculumTemplateReferenceTotals", t =>
            {
                t.HasCheckConstraint("CK_CurriculumTemplateReferenceTotals_Values",
                    $"([WeeklyHours] IS NULL OR [WeeklyHours] BETWEEN 0 AND {max})"
                    + $" AND ([MinWeeklyHours] IS NULL OR [MinWeeklyHours] BETWEEN 0 AND {max})"
                    + $" AND ([MaxWeeklyHours] IS NULL OR [MaxWeeklyHours] BETWEEN 0 AND {max})"
                    + " AND ([MinWeeklyHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [MinWeeklyHours] <= [MaxWeeklyHours])"
                    + " AND ([WeeklyHours] IS NOT NULL OR [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL)");
                // A reference is the total of a grade, of a component, of an area or of a component of an area
                // (e.g. the TC and CS subtotals of an area in the source document).
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.WeeklyHours).HasPrecision(5, 2);
            b.Property(x => x.MinWeeklyHours).HasPrecision(5, 2);
            b.Property(x => x.MaxWeeklyHours).HasPrecision(5, 2);
            b.Property(x => x.Notes).HasMaxLength(CurriculumLimits.CellNotes);
            // Grade of the same template (composite key); deleted with the grade (and the template).
            b.HasOne(x => x.Grade).WithMany().HasForeignKey(x => new { x.CurriculumTemplateGradeId, x.CurriculumTemplateId })
                .HasPrincipalKey(g => new { g.Id, g.CurriculumTemplateId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<CurriculumTemplate>().WithMany(t => t.ReferenceTotals).HasForeignKey(x => x.CurriculumTemplateId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne(x => x.Component).WithMany().HasForeignKey(x => x.CurriculumComponentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Area).WithMany().HasForeignKey(x => x.CurriculumAreaId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.CurriculumTemplateGradeId, x.CurriculumComponentId, x.CurriculumAreaId }).IsUnique().HasFilter(null)
                .HasDatabaseName("UX_CurriculumTemplateReferenceTotals_Scope");
            b.HasIndex(x => x.CurriculumTemplateId);
        }
    }

    public class CurriculumTemplateActivityHoursConfiguration : IEntityTypeConfiguration<CurriculumTemplateActivityHours>
    {
        public void Configure(EntityTypeBuilder<CurriculumTemplateActivityHours> b)
        {
            var max = CurriculumLimits.MaxWeeklyHours.ToString(System.Globalization.CultureInfo.InvariantCulture);
            b.ToTable("CurriculumTemplateActivityHours", t =>
            {
                t.HasCheckConstraint("CK_CurriculumTemplateActivityHours_Values", $"[WeeklyHours] BETWEEN 0 AND {max}");
                // Distribution on activity types: institutional templates only.
                t.HasCheckConstraint("CK_CurriculumTemplateActivityHours_Institution", "[InstitutionId] IS NOT NULL");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.WeeklyHours).HasPrecision(5, 2);
            // Cell of the same template (composite key); deleted with the cell.
            b.HasOne(x => x.Hours).WithMany(h => h.Activities).HasForeignKey(x => new { x.CurriculumTemplateItemHoursId, x.CurriculumTemplateId })
                .HasPrincipalKey(h => new { h.Id, h.CurriculumTemplateId }).OnDelete(DeleteBehavior.Cascade);
            // System type, or own type of the same institution: checked by the service.
            b.HasOne(x => x.ActivityType).WithMany().HasForeignKey(x => x.ActivityTypeId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.CurriculumTemplateItemHoursId, x.ActivityTypeId }).IsUnique();
            b.HasIndex(x => x.ActivityTypeId);
        }
    }

    /// <summary>Association of the institutional nomenclatures with the standard elements (one local element per standard one).</summary>
    internal static class StandardMapping
    {
        public static void Map<T>(EntityTypeBuilder<T> b, string table) where T : class
        {
            b.HasOne<StandardNomenclatureItem>().WithMany().HasForeignKey("StandardItemId").OnDelete(DeleteBehavior.Restrict);
            b.HasIndex("InstitutionId", "StandardItemId").IsUnique().HasFilter("[StandardItemId] IS NOT NULL")
                .HasDatabaseName($"UX_{table}_StandardItem");
        }
    }

    public class StandardMappingCycles : IEntityTypeConfiguration<EducationCycle> { public void Configure(EntityTypeBuilder<EducationCycle> b) => StandardMapping.Map(b, "EducationCycles"); }
    public class StandardMappingTracks : IEntityTypeConfiguration<EducationTrack> { public void Configure(EntityTypeBuilder<EducationTrack> b) => StandardMapping.Map(b, "EducationTracks"); }
    public class StandardMappingProfiles : IEntityTypeConfiguration<Profile> { public void Configure(EntityTypeBuilder<Profile> b) => StandardMapping.Map(b, "Profiles"); }
    public class StandardMappingSpecializations : IEntityTypeConfiguration<Specialization> { public void Configure(EntityTypeBuilder<Specialization> b) => StandardMapping.Map(b, "Specializations"); }
    public class StandardMappingRegimes : IEntityTypeConfiguration<StudyRegime> { public void Configure(EntityTypeBuilder<StudyRegime> b) => StandardMapping.Map(b, "StudyRegimes"); }
    public class StandardMappingSubjects : IEntityTypeConfiguration<Subject> { public void Configure(EntityTypeBuilder<Subject> b) => StandardMapping.Map(b, "Subjects"); }
}
