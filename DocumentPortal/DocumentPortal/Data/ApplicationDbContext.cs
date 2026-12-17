using System;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using DocumentPortal.Models;
using DocumentPortal.Models.Infrastructure;
using DocumentPortal.Models.Structure;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Models.Teachers;
using DocumentPortal.Models.Shifts;
using DocumentPortal.Models.Classes;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Services.Tenancy;

namespace DocumentPortal.Data
{
    public class ApplicationDbContext : DbContext
    {
        private readonly TenantState _tenantState;

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, TenantState? tenantState = null)
            : base(options)
        {
            _tenantState = tenantState ?? new TenantState();
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Menu> Menus { get; set; }
        public DbSet<Section> Sections { get; set; }
        public DbSet<Document> Documents { get; set; }
        public DbSet<Quiz> Quizzes { get; set; }
        public DbSet<Question> Questions { get; set; }
        public DbSet<AnswerOption> AnswerOptions { get; set; }
        public DbSet<QuizSubmission> QuizSubmissions { get; set; }
        public DbSet<QuizSubmissionAnswer> QuizSubmissionAnswers { get; set; }

        // --- Educational core: institutions and memberships ---
        public DbSet<Institution> Institutions { get; set; }
        public DbSet<InstitutionRequest> InstitutionRequests { get; set; }
        public DbSet<InstitutionRole> InstitutionRoles { get; set; }
        public DbSet<UserInstitution> UserInstitutions { get; set; }
        public DbSet<UserInstitutionRole> UserInstitutionRoles { get; set; }

        // --- Timetable: school years and school calendar ---
        public DbSet<SchoolYear> SchoolYears { get; set; }
        public DbSet<CalendarPeriod> CalendarPeriods { get; set; }

        // --- Timetable: buildings and rooms (independent of the school year) ---
        public DbSet<Building> Buildings { get; set; }
        public DbSet<BuildingDistance> BuildingDistances { get; set; }
        public DbSet<RoomType> RoomTypes { get; set; }
        public DbSet<Room> Rooms { get; set; }

        // Timetable – education structure (stage 2.3)
        public DbSet<EducationCycle> EducationCycles { get; set; }
        public DbSet<GradeLevel> GradeLevels { get; set; }
        public DbSet<EducationTrack> EducationTracks { get; set; }
        public DbSet<EducationTrackCycle> EducationTrackCycles { get; set; }
        public DbSet<Profile> Profiles { get; set; }
        public DbSet<Specialization> Specializations { get; set; }
        public DbSet<StudyRegime> StudyRegimes { get; set; }

        // Timetable – subjects and activity types (stage 2.4)
        public DbSet<Subject> Subjects { get; set; }
        public DbSet<ActivityType> ActivityTypes { get; set; }
        public DbSet<SubjectActivityType> SubjectActivityTypes { get; set; }
        public DbSet<SubjectRoomRequirement> SubjectRoomRequirements { get; set; }

        // Timetable – teachers (stage 2.5). Teachers are identities shared by institutions; the rest is institution scoped.
        public DbSet<Teacher> Teachers { get; set; }
        public DbSet<TeacherInstitution> TeacherInstitutions { get; set; }
        public DbSet<TeacherSubject> TeacherSubjects { get; set; }
        public DbSet<TeacherYearSetting> TeacherYearSettings { get; set; }

        // Timetable – shifts and time slots (stage 3.1)
        public DbSet<Shift> Shifts { get; set; }
        public DbSet<ShiftBreak> ShiftBreaks { get; set; }
        public DbSet<TimeSlot> TimeSlots { get; set; }
        public DbSet<ShiftGradeLevel> ShiftGradeLevels { get; set; }
        public DbSet<StudentClass> StudentClasses { get; set; }
        public DbSet<StudentGroupSet> StudentGroupSets { get; set; }
        public DbSet<StudentGroup> StudentGroups { get; set; }
        public DbSet<StudentGroupSetSubject> StudentGroupSetSubjects { get; set; }
        public DbSet<StandardNomenclatureItem> StandardNomenclatureItems { get; set; }
        public DbSet<CurriculumComponent> CurriculumComponents { get; set; }
        public DbSet<CurriculumArea> CurriculumAreas { get; set; }
        public DbSet<CurriculumTemplate> CurriculumTemplates { get; set; }
        public DbSet<CurriculumTemplateGrade> CurriculumTemplateGrades { get; set; }
        public DbSet<CurriculumTemplateItem> CurriculumTemplateItems { get; set; }
        public DbSet<CurriculumTemplateItemHours> CurriculumTemplateItemHours { get; set; }
        public DbSet<CurriculumTemplateArea> CurriculumTemplateAreas { get; set; }
        public DbSet<CurriculumTemplateComponent> CurriculumTemplateComponents { get; set; }
        public DbSet<CurriculumTemplateReferenceTotal> CurriculumTemplateReferenceTotals { get; set; }
        public DbSet<CurriculumTemplateActivityHours> CurriculumTemplateActivityHours { get; set; }

        /// <summary>Active institution of the request; used by the global query filters.</summary>
        public int? CurrentInstitutionId => _tenantState.InstitutionId;

        /// <summary>
        /// Allows writes outside the active institution. Callers must have verified platform-level rights.
        /// </summary>
        public IDisposable BeginPlatformScope() => _tenantState.BeginPlatformScope();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>().HasData(new User
            {
                Id = 1,
                Username = "admin",
                Password = "admin", // Clear text as requested
                Role = "Admin"
            });

            modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

            // Institution isolation: every IInstitutionScoped entity only shows rows of the active institution.
            // Documents, menus and quizzes are not institution scoped and keep their current behavior.
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                if (typeof(IInstitutionScoped).IsAssignableFrom(entityType.ClrType) && entityType.BaseType == null)
                {
                    GetType().GetMethod(nameof(ApplyInstitutionFilter), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                        .MakeGenericMethod(entityType.ClrType)
                        .Invoke(this, new object[] { modelBuilder });
                }
            }

            // Shared nomenclatures (room types, activity types): the system rows plus the rows of the active institution.
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                if (typeof(ISharedNomenclature).IsAssignableFrom(entityType.ClrType) && entityType.BaseType == null)
                {
                    GetType().GetMethod(nameof(ApplySharedFilter), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                        .MakeGenericMethod(entityType.ClrType)
                        .Invoke(this, new object[] { modelBuilder });
                }
            }

            // Teacher identities: visible only through a membership in the active institution (never across institutions).
            modelBuilder.Entity<Teacher>()
                .HasQueryFilter(t => t.Institutions.Any(i => i.InstitutionId == CurrentInstitutionId));

            // Roles are reached through their membership, so they follow the same filter.
            modelBuilder.Entity<UserInstitutionRole>()
                .HasQueryFilter(r => r.UserInstitution!.InstitutionId == CurrentInstitutionId);
        }

        private void ApplyInstitutionFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : class, IInstitutionScoped
        {
            Expression<Func<TEntity, bool>> filter = e => e.InstitutionId == CurrentInstitutionId;
            modelBuilder.Entity<TEntity>().HasQueryFilter(filter);
        }

        private void ApplySharedFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : class, ISharedNomenclature
        {
            Expression<Func<TEntity, bool>> filter = e => e.InstitutionId == null || e.InstitutionId == CurrentInstitutionId;
            modelBuilder.Entity<TEntity>().HasQueryFilter(filter);
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            GuardInstitutionWrites();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            GuardInstitutionWrites();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        /// <summary>
        /// Server-side write guard: outside a platform scope, institution-scoped rows can only be
        /// written for the active institution, whatever InstitutionId a form may have posted.
        /// </summary>
        private void GuardInstitutionWrites()
        {
            if (_tenantState.IsPlatformScope) return;

            var offending = ChangeTracker.Entries<IInstitutionScoped>()
                .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Where(e => e.Entity.InstitutionId != _tenantState.InstitutionId
                            || (e.State == EntityState.Modified
                                && e.Property(nameof(IInstitutionScoped.InstitutionId)).IsModified
                                && !Equals(e.Property(nameof(IInstitutionScoped.InstitutionId)).OriginalValue, _tenantState.InstitutionId)))
                .Select(e => e.Entity.GetType().Name)
                .FirstOrDefault();

            // Room types, activity types: system rows (no institution) only in a platform scope, own rows only for the active institution.
            offending ??= ChangeTracker.Entries<ISharedNomenclature>()
                .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Where(e => e.Entity.InstitutionId == null
                            || e.Entity.InstitutionId != _tenantState.InstitutionId
                            || !Equals(e.Property(nameof(ISharedNomenclature.InstitutionId)).OriginalValue, e.Entity.InstitutionId)
                               && e.State == EntityState.Modified)
                .Select(e => e.Entity.GetType().Name)
                .FirstOrDefault();

            if (offending != null)
            {
                throw new InstitutionAccessException(
                    $"Write to {offending} outside the active institution was blocked.");
            }
        }
    }

    public class InstitutionAccessException : InvalidOperationException
    {
        public InstitutionAccessException(string message) : base(message) { }
    }
}
