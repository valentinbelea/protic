using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using DocumentPortal.Data;
using DocumentPortal.Authorization;
using DocumentPortal.Services.Infrastructure;
using DocumentPortal.Services.Structure;
using DocumentPortal.Services.Subjects;
using DocumentPortal.Services.SchoolYears;
using DocumentPortal.Services.Institutions;
using DocumentPortal.Services.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
        options.ModelBinderProviders.Insert(0, new DocumentPortal.Infrastructure.InvariantDecimalModelBinderProvider()))
    .AddViewLocalization(Microsoft.AspNetCore.Mvc.Razor.LanguageViewLocationExpanderFormat.Suffix)
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (type, factory) => factory.Create(typeof(DocumentPortal.SharedResource)));

// Active institution (tenant) of the request; read by ApplicationDbContext for the global filters.
builder.Services.AddScoped<TenantState>();
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddHttpContextAccessor();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
    });

builder.Services.AddAuthorization(InstitutionPolicies.Register);
builder.Services.AddScoped<IAuthorizationHandler, InstitutionRoleHandler>();

// Educational core: institutions, registration requests, memberships
builder.Services.AddScoped<IInstitutionService, InstitutionService>();
builder.Services.AddScoped<IInstitutionRequestService, InstitutionRequestService>();
builder.Services.AddScoped<IInstitutionMembershipService, InstitutionMembershipService>();
builder.Services.AddScoped<IInstitutionSessionService, InstitutionSessionService>();
builder.Services.AddScoped<ISchoolYearService, SchoolYearService>();
builder.Services.AddScoped<ICalendarPeriodService, CalendarPeriodService>();
builder.Services.AddScoped<ISchoolCalendarService, SchoolCalendarService>();
builder.Services.AddScoped<ISchoolYearSelection, SchoolYearSelection>();
builder.Services.AddScoped<IBuildingService, BuildingService>();
builder.Services.AddScoped<IRoomTypeService, RoomTypeService>();
builder.Services.AddScoped<IRoomService, RoomService>();
builder.Services.AddScoped<IEducationCycleService, EducationCycleService>();
builder.Services.AddScoped<IEducationTrackService, EducationTrackService>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<ISpecializationService, SpecializationService>();
builder.Services.AddScoped<IStudyRegimeService, StudyRegimeService>();
builder.Services.AddScoped<IStructureQuickSetupService, StructureQuickSetupService>();
builder.Services.AddScoped<ISubjectService, SubjectService>();
builder.Services.AddScoped<IActivityTypeService, ActivityTypeService>();
builder.Services.AddScoped<ISubjectCompatibilityService, SubjectCompatibilityService>();
builder.Services.AddScoped<IRoomCompatibilityService, RoomCompatibilityService>();
builder.Services.AddScoped<ISubjectCatalogService, SubjectCatalogService>();
builder.Services.AddScoped<DocumentPortal.Services.Teachers.ITeacherService, DocumentPortal.Services.Teachers.TeacherService>();
builder.Services.AddScoped<DocumentPortal.Services.Teachers.ITeacherSubjectsService, DocumentPortal.Services.Teachers.TeacherSubjectsService>();
builder.Services.AddScoped<DocumentPortal.Services.Teachers.ITeacherNormService, DocumentPortal.Services.Teachers.TeacherNormService>();
builder.Services.AddSingleton<DocumentPortal.Services.Shifts.ITimeSlotGenerationService, DocumentPortal.Services.Shifts.TimeSlotGenerationService>();
builder.Services.AddSingleton<DocumentPortal.Services.Shifts.ITimeSlotValidationService, DocumentPortal.Services.Shifts.TimeSlotValidationService>();
builder.Services.AddScoped<DocumentPortal.Services.Shifts.IShiftService, DocumentPortal.Services.Shifts.ShiftService>();
builder.Services.AddScoped<DocumentPortal.Services.Shifts.IShiftCopyService, DocumentPortal.Services.Shifts.ShiftCopyService>();
builder.Services.AddScoped<DocumentPortal.Services.Classes.IStudentGroupConflictService, DocumentPortal.Services.Classes.StudentGroupConflictService>();
builder.Services.AddScoped<DocumentPortal.Services.Classes.IStudentClassService, DocumentPortal.Services.Classes.StudentClassService>();
builder.Services.AddScoped<DocumentPortal.Services.Classes.IStudentGroupService, DocumentPortal.Services.Classes.StudentGroupService>();
builder.Services.AddScoped<DocumentPortal.Services.Classes.IClassRoomService, DocumentPortal.Services.Classes.ClassRoomService>();
builder.Services.AddScoped<DocumentPortal.Services.Classes.IClassPromotionService, DocumentPortal.Services.Classes.ClassPromotionService>();
builder.Services.AddScoped<DocumentPortal.Services.Curriculum.ICurriculumTemplateService, DocumentPortal.Services.Curriculum.CurriculumTemplateService>();
builder.Services.AddScoped<DocumentPortal.Services.Curriculum.ICurriculumTemplateEligibilityService, DocumentPortal.Services.Curriculum.CurriculumTemplateEligibilityService>();
builder.Services.AddScoped<DocumentPortal.Services.Curriculum.ICurriculumTakeoverService, DocumentPortal.Services.Curriculum.CurriculumTakeoverService>();
builder.Services.AddScoped<DocumentPortal.Services.Curriculum.IStandardMappingService, DocumentPortal.Services.Curriculum.StandardMappingService>();
builder.Services.AddScoped<DocumentPortal.Services.Curriculum.IStandardNomenclatureService, DocumentPortal.Services.Curriculum.StandardNomenclatureService>();
builder.Services.AddScoped<DocumentPortal.Services.Curriculum.ICurriculumCatalogImporter, DocumentPortal.Services.Curriculum.CurriculumCatalogImporter>();
builder.Services.AddScoped<DocumentPortal.Services.Curriculum.ICurriculumEditorService, DocumentPortal.Services.Curriculum.CurriculumEditorService>();
builder.Services.AddScoped<DocumentPortal.Services.Curriculum.ICurriculumValidationService, DocumentPortal.Services.Curriculum.CurriculumValidationService>();
// Predefined framework plans (OMEC 4350/2025…): read from the files deployed with the application, imported only on request.
builder.Services.AddSingleton(new DocumentPortal.Services.Curriculum.CurriculumSeedOptions { Directory = Path.Combine(builder.Environment.ContentRootPath, "Data", "Seed", "Curriculum") });
builder.Services.AddScoped<DocumentPortal.Services.Curriculum.ICurriculumTemplateSeedService, DocumentPortal.Services.Curriculum.CurriculumTemplateSeedService>();

var app = builder.Build();

// Catalog population (infrastructure, run by an operator): dotnet DocumentPortal.dll --import-curriculum <file.json>
// imports the global templates of the file idempotently and exits. Test datasets are refused in Production.
var importIndex = Array.IndexOf(args, "--import-curriculum");
if (importIndex >= 0)
{
    if (importIndex + 1 >= args.Length)
    {
        Console.Error.WriteLine("Usage: --import-curriculum <file.json>");
        return 2;
    }
    var definition = await DocumentPortal.Services.Curriculum.CatalogDefinition.LoadAsync(args[importIndex + 1]);
    await using var importScope = app.Services.CreateAsyncScope();
    var importer = importScope.ServiceProvider.GetRequiredService<DocumentPortal.Services.Curriculum.ICurriculumCatalogImporter>();
    var results = await importer.ImportAsync(definition, allowTestData: !app.Environment.IsProduction());
    foreach (var r in results)
    {
        Console.WriteLine($"{r.Code} v{r.Version}: {r.Outcome}{(r.Messages.Count > 0 ? " - " + string.Join(" ", r.Messages) : "")}");
    }
    return results.Any(r => r.Outcome is DocumentPortal.Services.Curriculum.ImportOutcome.Conflict or DocumentPortal.Services.Curriculum.ImportOutcome.Invalid) ? 1 : 0;
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthorization();

// Romanian by default; the language selector (culture cookie) or ?culture= still switch to English.
// The browser's Accept-Language header is deliberately not used, so the default stays Romanian.
var supportedCultures = new[] { "ro", "en" };
var localizationOptions = new RequestLocalizationOptions()
    .SetDefaultCulture("ro")
    .AddSupportedCultures(supportedCultures)
    .AddSupportedUICultures(supportedCultures);
localizationOptions.RequestCultureProviders = new List<IRequestCultureProvider>
{
    new QueryStringRequestCultureProvider(),
    new CookieRequestCultureProvider()
};

app.UseRequestLocalization(localizationOptions);

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
return 0;

// Exposed for integration tests (WebApplicationFactory).
public partial class Program { }
