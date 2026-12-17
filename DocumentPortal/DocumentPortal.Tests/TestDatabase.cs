using System.Security.Claims;
using DocumentPortal.Data;
using DocumentPortal.Models;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Infrastructure;
using DocumentPortal.Services.Structure;
using DocumentPortal.Services.Subjects;
using DocumentPortal.Services.Teachers;
using DocumentPortal.Services.Classes;
using DocumentPortal.Services.Curriculum;
using DocumentPortal.Services.Shifts;
using DocumentPortal.Services.Institutions;
using DocumentPortal.Services.SchoolYears;
using DocumentPortal.Services.Tenancy;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DocumentPortal.Tests
{
    /// <summary>
    /// A throw-away SQL Server database, created with the real migrations and dropped at the end.
    /// The server comes from the environment variable PROTIC_TEST_SQL (connection string without
    /// a database name), e.g. "Server=localhost,14333;User Id=sa;Password=...;TrustServerCertificate=True".
    /// Tests never use the connection string from appsettings.json.
    /// </summary>
    public sealed class TestDatabase : IAsyncLifetime
    {
        public string ConnectionString { get; }
        private readonly string _name = "protic_test_" + Guid.NewGuid().ToString("N")[..12];
        private readonly string _server;

        public TestDatabase()
        {
            _server = Environment.GetEnvironmentVariable("PROTIC_TEST_SQL")
                      ?? throw new InvalidOperationException(
                          "Set PROTIC_TEST_SQL to a SQL Server connection string (without Database) used only for tests.");
            var builder = new SqlConnectionStringBuilder(_server) { InitialCatalog = _name };
            ConnectionString = builder.ConnectionString;
        }

        public async Task InitializeAsync()
        {
            await using var db = CreateContext();
            await db.Database.MigrateAsync();
        }

        public async Task DisposeAsync()
        {
            SqlConnection.ClearAllPools();
            await using var connection = new SqlConnection(new SqlConnectionStringBuilder(_server) { InitialCatalog = "master" }.ConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"ALTER DATABASE [{_name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_name}];";
            await command.ExecuteNonQueryAsync();
        }

        public ApplicationDbContext CreateContext(TenantState? state = null) =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(ConnectionString).Options, state);

        /// <summary>Service provider wired like Program.cs (services under test, no MVC).</summary>
        public ServiceProvider BuildServices()
        {
            var services = new ServiceCollection();
            services.AddScoped<TenantState>();
            services.AddScoped<ITenantContext, TenantContext>();
            services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(ConnectionString));
            services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
            services.AddScoped<IInstitutionService, InstitutionService>();
            services.AddScoped<IInstitutionRequestService, InstitutionRequestService>();
            services.AddScoped<IInstitutionMembershipService, InstitutionMembershipService>();
            services.AddScoped<IInstitutionSessionService, InstitutionSessionService>();
            services.AddScoped<ISchoolYearService, SchoolYearService>();
            services.AddScoped<ICalendarPeriodService, CalendarPeriodService>();
            services.AddScoped<ISchoolCalendarService, SchoolCalendarService>();
            services.AddScoped<ISchoolYearSelection, SchoolYearSelection>();
            services.AddScoped<IBuildingService, BuildingService>();
            services.AddScoped<IRoomTypeService, RoomTypeService>();
            services.AddScoped<IRoomService, RoomService>();
            services.AddScoped<IEducationCycleService, EducationCycleService>();
            services.AddScoped<IEducationTrackService, EducationTrackService>();
            services.AddScoped<IProfileService, ProfileService>();
            services.AddScoped<ISpecializationService, SpecializationService>();
            services.AddScoped<IStudyRegimeService, StudyRegimeService>();
            services.AddScoped<IStructureQuickSetupService, StructureQuickSetupService>();
            services.AddScoped<ISubjectService, SubjectService>();
            services.AddScoped<IActivityTypeService, ActivityTypeService>();
            services.AddScoped<ISubjectCompatibilityService, SubjectCompatibilityService>();
            services.AddScoped<IRoomCompatibilityService, RoomCompatibilityService>();
            services.AddScoped<ISubjectCatalogService, SubjectCatalogService>();
            services.AddScoped<ITeacherService, TeacherService>();
            services.AddScoped<ITeacherSubjectsService, TeacherSubjectsService>();
            services.AddScoped<ITeacherNormService, TeacherNormService>();
            services.AddSingleton<ITimeSlotGenerationService, TimeSlotGenerationService>();
            services.AddSingleton<ITimeSlotValidationService, TimeSlotValidationService>();
            services.AddScoped<IShiftService, ShiftService>();
            services.AddScoped<IShiftCopyService, ShiftCopyService>();
            services.AddScoped<IStudentGroupConflictService, StudentGroupConflictService>();
            services.AddScoped<IStudentClassService, StudentClassService>();
            services.AddScoped<IStudentGroupService, StudentGroupService>();
            services.AddScoped<IClassRoomService, ClassRoomService>();
            services.AddScoped<IClassPromotionService, ClassPromotionService>();
            services.AddScoped<ICurriculumTemplateService, CurriculumTemplateService>();
            services.AddScoped<ICurriculumTemplateEligibilityService, CurriculumTemplateEligibilityService>();
            services.AddScoped<ICurriculumTakeoverService, CurriculumTakeoverService>();
            services.AddScoped<IStandardMappingService, StandardMappingService>();
            services.AddScoped<IStandardNomenclatureService, StandardNomenclatureService>();
            services.AddScoped<ICurriculumCatalogImporter, CurriculumCatalogImporter>();
            services.AddScoped<ICurriculumEditorService, CurriculumEditorService>();
            services.AddScoped<ICurriculumValidationService, CurriculumValidationService>();
            return services.BuildServiceProvider();
        }

        public async Task<User> CreateUserAsync(string username, string role = "User")
        {
            await using var db = CreateContext();
            var user = new User { Username = username, Password = "pass", Role = role };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        }
    }

    /// <summary>One request scope acting as a given user, with the tenant context initialized.</summary>
    public sealed class UserScope : IAsyncDisposable
    {
        private readonly AsyncServiceScope _scope;

        private UserScope(AsyncServiceScope scope) => _scope = scope;

        public IServiceProvider Services => _scope.ServiceProvider;
        public ITenantContext Tenant => Services.GetRequiredService<ITenantContext>();
        public ApplicationDbContext Db => Services.GetRequiredService<ApplicationDbContext>();
        public IInstitutionService Institutions => Services.GetRequiredService<IInstitutionService>();
        public IInstitutionRequestService Requests => Services.GetRequiredService<IInstitutionRequestService>();
        public IInstitutionMembershipService Members => Services.GetRequiredService<IInstitutionMembershipService>();
        public IInstitutionSessionService Session => Services.GetRequiredService<IInstitutionSessionService>();
        public ISchoolYearService Years => Services.GetRequiredService<ISchoolYearService>();
        public ICalendarPeriodService Periods => Services.GetRequiredService<ICalendarPeriodService>();
        public ISchoolCalendarService Calendar => Services.GetRequiredService<ISchoolCalendarService>();
        public IBuildingService Buildings => Services.GetRequiredService<IBuildingService>();
        public IRoomTypeService RoomTypes => Services.GetRequiredService<IRoomTypeService>();
        public IRoomService Rooms => Services.GetRequiredService<IRoomService>();
        public IEducationCycleService Cycles => Services.GetRequiredService<IEducationCycleService>();
        public IEducationTrackService Tracks => Services.GetRequiredService<IEducationTrackService>();
        public IProfileService Profiles => Services.GetRequiredService<IProfileService>();
        public ISpecializationService Specializations => Services.GetRequiredService<ISpecializationService>();
        public IStudyRegimeService Regimes => Services.GetRequiredService<IStudyRegimeService>();
        public IStructureQuickSetupService QuickSetup => Services.GetRequiredService<IStructureQuickSetupService>();
        public ISubjectService Subjects => Services.GetRequiredService<ISubjectService>();
        public IActivityTypeService ActivityTypes => Services.GetRequiredService<IActivityTypeService>();
        public ISubjectCompatibilityService Compatibility => Services.GetRequiredService<ISubjectCompatibilityService>();
        public IRoomCompatibilityService RoomCheck => Services.GetRequiredService<IRoomCompatibilityService>();
        public ISubjectCatalogService SubjectCatalog => Services.GetRequiredService<ISubjectCatalogService>();
        public ITeacherService Teachers => Services.GetRequiredService<ITeacherService>();
        public ITeacherSubjectsService TeacherSubjects => Services.GetRequiredService<ITeacherSubjectsService>();
        public ITeacherNormService TeacherNorms => Services.GetRequiredService<ITeacherNormService>();
        public IShiftService Shifts => Services.GetRequiredService<IShiftService>();
        public IShiftCopyService ShiftCopy => Services.GetRequiredService<IShiftCopyService>();
        public IStudentGroupConflictService GroupConflicts => Services.GetRequiredService<IStudentGroupConflictService>();
        public IStudentClassService Classes => Services.GetRequiredService<IStudentClassService>();
        public IStudentGroupService Groups => Services.GetRequiredService<IStudentGroupService>();
        public IClassRoomService ClassRooms => Services.GetRequiredService<IClassRoomService>();
        public IClassPromotionService Promotion => Services.GetRequiredService<IClassPromotionService>();
        public ICurriculumTemplateService Templates => Services.GetRequiredService<ICurriculumTemplateService>();
        public ICurriculumTemplateEligibilityService Eligibility => Services.GetRequiredService<ICurriculumTemplateEligibilityService>();
        public ICurriculumTakeoverService Takeover => Services.GetRequiredService<ICurriculumTakeoverService>();
        public IStandardMappingService Mappings => Services.GetRequiredService<IStandardMappingService>();
        public IStandardNomenclatureService Standards => Services.GetRequiredService<IStandardNomenclatureService>();
        public ICurriculumCatalogImporter Importer => Services.GetRequiredService<ICurriculumCatalogImporter>();
        public ICurriculumEditorService Editor => Services.GetRequiredService<ICurriculumEditorService>();
        public ICurriculumValidationService Validation => Services.GetRequiredService<ICurriculumValidationService>();

        public static async Task<UserScope> CreateAsync(ServiceProvider provider, User user, int? activeInstitutionId = null)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Name, user.Username),
                new(ClaimTypes.Role, user.Role)
            };
            if (activeInstitutionId != null)
            {
                claims.Add(new Claim(TenantClaimTypes.ActiveInstitutionId, activeInstitutionId.Value.ToString()));
            }
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));

            var scope = new UserScope(provider.CreateAsyncScope());
            await scope.Tenant.InitializeAsync(principal);
            return scope;
        }

        public ValueTask DisposeAsync() => _scope.DisposeAsync();
    }

    public static class TestData
    {
        private static int _counter;

        public static DocumentPortal.ViewModels.Institutions.InstitutionInput Institution(string? code = null) => new()
        {
            Name = "Colegiul National " + Interlocked.Increment(ref _counter),
            ShortName = "CN",
            Code = code ?? "C" + Guid.NewGuid().ToString("N")[..10],
            Address = "Str. Scolii 1",
            City = "Iasi",
            County = "Iasi",
            Email = "secretariat@example.org"
        };

        public static string Unique(string prefix) => prefix + Guid.NewGuid().ToString("N")[..8];
    }
}
