using DocumentPortal.Models;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services;
using DocumentPortal.Services.Curriculum;
using DocumentPortal.ViewModels.Curriculum;
using DocumentPortal.ViewModels.Structure;
using DocumentPortal.ViewModels.Subjects;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    /// <summary>
    /// Stage 4.1.1: global and institutional catalog of curriculum templates. Only fictitious test data (TEST- codes),
    /// never values of official framework plans.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class CurriculumTests
    {
        private readonly TestDatabase _db;
        public CurriculumTests(TestDatabase db) => _db = db;

        private const int Theory = 1;

        private sealed record School(int InstitutionId, Dictionary<string, User> Users)
        {
            public User Admin => Users[InstitutionRoleCodes.InstitutionAdmin];
            public User Manager => Users[InstitutionRoleCodes.TimetableManager];
            public User Secretariat => Users[InstitutionRoleCodes.Secretariat];
            public User Director => Users[InstitutionRoleCodes.Director];
            public User Viewer => Users[InstitutionRoleCodes.Viewer];
        }

        private async Task<User> PlatformAdminAsync() => await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");

        private async Task<School> SchoolAsync(ServiceProvider sp)
        {
            var platformAdmin = await PlatformAdminAsync();
            var users = new Dictionary<string, User>();
            foreach (var role in new[]
                     {
                         InstitutionRoleCodes.InstitutionAdmin, InstitutionRoleCodes.TimetableManager, InstitutionRoleCodes.Secretariat,
                         InstitutionRoleCodes.Director, InstitutionRoleCodes.Viewer
                     })
                users[role] = await _db.CreateUserAsync(TestData.Unique(role.ToLowerInvariant()[..4]));
            await using var scope = await UserScope.CreateAsync(sp, platformAdmin);
            var created = await scope.Institutions.CreateAsync(TestData.Institution());
            Assert.True(created.Succeeded, created.MessageKey);
            foreach (var (role, user) in users)
                await Ok(scope.Members.AddMemberAsync(created.Value, user.Username, new[] { role }));
            return new School(created.Value, users);
        }

        private static Task<UserScope> As(ServiceProvider sp, School school, User user) => UserScope.CreateAsync(sp, user, school.InstitutionId);

        private static async Task<T> Ok<T>(Task<ServiceResult<T>> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + result.Field + " " + string.Join("; ", result.Details.Select(d => d.Key + " " + string.Join(",", d.Args))));
            return result.Value!;
        }

        private static async Task Ok(Task<ServiceResult> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + result.Field + " " + string.Join("; ", result.Details.Select(d => d.Key + " " + string.Join(",", d.Args))));
        }

        private static List<string> Problems(ServiceResult result) => result.Details.Select(d => d.Key).Prepend(result.MessageKey!).ToList();

        private static string Code() => ("TEST-" + Guid.NewGuid().ToString("N")[..8]).ToUpperInvariant();

        private static async Task<int> StdAsync(UserScope scope, StandardKind kind, string code) =>
            await scope.Db.StandardNomenclatureItems.Where(s => s.Kind == kind && s.Code == code).Select(s => s.Id).SingleAsync();

        private static TemplateInput GlobalHeader(string code, short? fromCohort = null, short? toCohort = null, params byte[] grades) => new()
        {
            Code = code, Name = "Plan de test " + code, CycleCode = "LIC", TrackCode = "TEO", ProfileCode = "REAL", SpecializationCode = "MI",
            StudyRegimeCode = "NORMAL", EducationFormCode = "ZI", EntryGradeNumber = 9,
            Grades = grades.Length > 0 ? grades.ToList() : new List<byte> { 9, 10 },
            ApplicableFromCohortYear = fromCohort, ApplicableToCohortYear = toCohort
        };

        private static ItemInput Line(int? standardSubjectId, string? label, params (byte Grade, string Weekly)[] hours) => new()
        {
            StandardSubjectId = standardSubjectId, Label = label, ComponentId = 1,
            Hours = hours.Select(h => new ItemHoursInput { GradeNumber = h.Grade, Weekly = h.Weekly }).ToList()
        };

        /// <summary>A published global template (fictitious) with Informatică, Matematică and a line without subject.</summary>
        private async Task<int> PublishedGlobalAsync(ServiceProvider sp, string code, short? fromCohort = null, short? toCohort = null)
        {
            await using var scope = await UserScope.CreateAsync(sp, await PlatformAdminAsync());
            var id = await Ok(scope.Templates.CreateAsync(true, GlobalHeader(code, fromCohort, toCohort)));
            await Ok(scope.Templates.SaveItemAsync(id, null, Line(await StdAsync(scope, StandardKind.Subject, "INFO"), null, (9, "1"), (10, "1,5"))));
            await Ok(scope.Templates.SaveItemAsync(id, null, Line(await StdAsync(scope, StandardKind.Subject, "MATE"), null, (9, "4"), (10, "4"))));
            await Ok(scope.Templates.SaveItemAsync(id, null, Line(null, "Limba modernă 1 (test)", (9, "2"), (10, "0.5"))));
            await Ok(scope.Templates.PublishAsync(id));
            return id;
        }

        [Fact]
        public void Cohort_applicability_is_progressive_and_independent_of_the_calendar()
        {
            var service = new CurriculumTemplateEligibilityService(null!);
            EligibilityTemplate Plan(short? from, short? to, short? effectiveFrom = null, short? effectiveTo = null) => new(
                CurriculumTemplateStatus.Published, "LIC", "TEO", "REAL", "MI", "NORMAL", "ZI", null, 9, new byte[] { 9, 10, 11, 12 },
                from, to, effectiveFrom, effectiveTo);
            // Fictitious generations: the old plan up to the generation entering in 2025, the new one from 2026.
            var oldPlan = Plan(null, 2025);
            var newPlan = Plan(2026, null);
            EligibilityQuery Q(int year, byte grade, int? cohort = null) => new()
            {
                SchoolYearStartYear = year, GradeNumber = grade, CohortYear = cohort, CycleCode = "LIC", TrackCode = "TEO", ProfileCode = "REAL",
                SpecializationCode = "MI", StudyRegimeCode = "NORMAL", EducationFormCode = "ZI"
            };

            Assert.Equal(2026, service.CohortOf(Q(2026, 9), 9));
            Assert.Equal(2024, service.CohortOf(Q(2026, 11), 9));
            // 2026-2027: only grade IX follows the new plan; X–XII still follow the old one.
            Assert.True(service.Evaluate(newPlan, Q(2026, 9)).IsEligible);
            Assert.False(service.Evaluate(oldPlan, Q(2026, 9)).IsEligible);
            foreach (byte grade in new byte[] { 10, 11, 12 })
            {
                Assert.True(service.Evaluate(oldPlan, Q(2026, grade)).IsEligible);
                Assert.Contains(EligibilityReasons.CohortOutside, service.Evaluate(newPlan, Q(2026, grade)).Reasons);
            }
            // 2027-2028: IX and X new, XI–XII old; 2029-2030: all grades new.
            Assert.True(service.Evaluate(newPlan, Q(2027, 10)).IsEligible);
            Assert.True(service.Evaluate(oldPlan, Q(2027, 11)).IsEligible);
            foreach (byte grade in new byte[] { 9, 10, 11, 12 })
            {
                Assert.True(service.Evaluate(newPlan, Q(2029, grade)).IsEligible);
                Assert.False(service.Evaluate(oldPlan, Q(2029, grade)).IsEligible);
            }
            // Explicit generation (e.g. a class that repeats a year) wins over the estimate.
            var repeating = service.Evaluate(oldPlan, Q(2026, 9, 2025));
            Assert.True(repeating.IsEligible);
            Assert.Equal(2025, repeating.CohortYear);
            // Calendar validity is separate from the generation.
            Assert.Contains(EligibilityReasons.SchoolYearOutside, service.Evaluate(Plan(2026, null, 2027), Q(2026, 9)).Reasons);
            Assert.Contains(EligibilityReasons.SchoolYearOutside, service.Evaluate(Plan(null, null, null, 2027), Q(2028, 10)).Reasons);
            // Characteristics: a different specialization or a grade outside the template; an empty characteristic means any.
            Assert.Contains(EligibilityReasons.SpecializationMismatch, service.Evaluate(newPlan, Q(2026, 9) with { SpecializationCode = "SN" }).Reasons);
            Assert.Contains(EligibilityReasons.GradeNotIncluded, service.Evaluate(newPlan, Q(2026, 8)).Reasons);
            var anyLanguage = service.Evaluate(newPlan, Q(2026, 9) with { TeachingLanguageCode = "HU" });
            Assert.True(anyLanguage.IsEligible);
            Assert.Contains(EligibilityReasons.NotPublished, service.Evaluate(newPlan with { Status = CurriculumTemplateStatus.Draft }, Q(2026, 9)).Reasons);
        }

        [Fact]
        public async Task Global_templates_are_versioned_and_published_content_is_immutable()
        {
            await using var sp = _db.BuildServices();
            await using var scope = await UserScope.CreateAsync(sp, await PlatformAdminAsync());
            var code = Code();
            var id = await Ok(scope.Templates.CreateAsync(true, GlobalHeader(code)));
            // Duplicate family code and an empty template are refused.
            Assert.Equal(nameof(TemplateInput.Code), (await scope.Templates.CreateAsync(true, GlobalHeader(code))).Field);
            var empty = await scope.Templates.PublishAsync(id);
            Assert.False(empty.Succeeded);
            Assert.Contains(CurriculumMessages.NoItems, Problems(empty));

            var info = await StdAsync(scope, StandardKind.Subject, "INFO");
            var line = await Ok(scope.Templates.SaveItemAsync(id, null, Line(info, null, (9, "0,5"))));
            var incomplete = await scope.Templates.PublishAsync(id);
            Assert.Contains(CurriculumMessages.GradeWithoutHours, Problems(incomplete));
            await Ok(scope.Templates.SaveItemAsync(id, line, Line(info, null, (9, "0,5"), (10, "1.5"))));
            Assert.False((await scope.Templates.SaveItemAsync(id, null, Line(info, null, (9, "61")))).Succeeded);
            var hours = await scope.Db.CurriculumTemplateItemHours.Where(h => h.CurriculumTemplateItemId == line).Select(h => h.WeeklyHours).ToListAsync();
            Assert.Contains(0.5m, hours);
            Assert.Contains(1.5m, hours);
            await Ok(scope.Templates.PublishAsync(id));

            // Published: header and lines are read-only.
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Templates.UpdateAsync(id, GlobalHeader(code))).ErrorKind);
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Templates.SaveItemAsync(id, line, Line(info, null, (9, "2"), (10, "2")))).ErrorKind);
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Templates.DeleteItemAsync(line)).ErrorKind);
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Templates.DeleteAsync(id)).ErrorKind);

            // A change goes into a new version (Draft), linked to the previous one; only one draft at a time.
            var v2 = await Ok(scope.Templates.NewVersionAsync(id));
            Assert.False((await scope.Templates.NewVersionAsync(id)).Succeeded);
            var second = await scope.Db.CurriculumTemplates.AsNoTracking().SingleAsync(t => t.Id == v2);
            Assert.Equal(2, second.VersionNumber);
            Assert.Equal(id, second.PreviousVersionId);
            Assert.Equal(CurriculumTemplateStatus.Draft, second.Status);
            var v2Line = await scope.Db.CurriculumTemplateItems.Where(i => i.CurriculumTemplateId == v2).Select(i => i.Id).SingleAsync();
            await Ok(scope.Templates.SaveItemAsync(v2, v2Line, Line(info, null, (9, "1"), (10, "1"))));
            await Ok(scope.Templates.PublishAsync(v2));
            // Both versions published side by side; the first keeps its hours.
            Assert.Equal(2, await scope.Db.CurriculumTemplates.CountAsync(t => t.InstitutionId == null && t.Code == code && t.Status == CurriculumTemplateStatus.Published));
            Assert.Contains(0.5m, await scope.Db.CurriculumTemplateItemHours.Where(h => h.CurriculumTemplateItemId == line).Select(h => h.WeeklyHours).ToListAsync());
            // No new version from an older one; the applicability can only be narrowed.
            Assert.False((await scope.Templates.NewVersionAsync(id)).Succeeded);
            await Ok(scope.Templates.CloseApplicabilityAsync(id, new CloseApplicabilityInput { ApplicableToCohortYear = 2025 }));
            Assert.False((await scope.Templates.CloseApplicabilityAsync(id, new CloseApplicabilityInput { ApplicableToCohortYear = 2030 })).Succeeded);

            // Official only with a verified source document.
            Assert.Equal(CurriculumMessages.OfficialNeedsSource, (await scope.Templates.SetOfficialAsync(v2, true)).MessageKey);
            var withSource = await Ok(scope.Templates.NewVersionAsync(v2));
            var header = GlobalHeader(code);
            header.SourceDocumentName = "Document fictiv de test";
            header.SourceDocumentNumber = "0/TEST";
            await Ok(scope.Templates.UpdateAsync(withSource, header));
            await Ok(scope.Templates.PublishAsync(withSource));
            await Ok(scope.Templates.SetOfficialAsync(withSource, true));
            await Ok(scope.Templates.ArchiveAsync(id));
            Assert.Equal(CurriculumTemplateStatus.Published, (await scope.Db.CurriculumTemplates.AsNoTracking().SingleAsync(t => t.Id == v2)).Status);
        }

        [Fact]
        public async Task Institutions_see_only_published_globals_and_cannot_modify_them()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var published = await PublishedGlobalAsync(sp, Code());
            int draft;
            await using (var admin = await UserScope.CreateAsync(sp, await PlatformAdminAsync()))
                draft = await Ok(admin.Templates.CreateAsync(true, GlobalHeader(Code())));

            await using var scope = await As(sp, school, school.Admin);
            var catalog = await scope.Templates.ListAsync(TemplateScope.NationalCatalog, new TemplateFilter());
            Assert.Contains(catalog.Items, c => c.Id == published);
            Assert.DoesNotContain(catalog.Items, c => c.Id == draft);
            Assert.False((await scope.Templates.GetAsync(draft)).Succeeded);
            var detail = await Ok(scope.Templates.GetAsync(published));
            Assert.False(detail.CanEdit);
            Assert.True(detail.CanTakeOver);

            Assert.False((await scope.Templates.CreateAsync(true, GlobalHeader(Code()))).Succeeded);
            Assert.False((await scope.Templates.UpdateAsync(draft, GlobalHeader(Code()))).Succeeded);
            Assert.False((await scope.Templates.NewVersionAsync(published)).Succeeded);
            Assert.False((await scope.Templates.ArchiveAsync(published)).Succeeded);
            Assert.False((await scope.Templates.SetOfficialAsync(published, true)).Succeeded);
            Assert.False((await scope.Templates.DeleteAsync(draft)).Succeeded);
            var line = await scope.Db.CurriculumTemplateItems.Where(i => i.CurriculumTemplateId == published).Select(i => i.Id).FirstAsync();
            Assert.False((await scope.Templates.DeleteItemAsync(line)).Succeeded);
            Assert.False((await scope.Standards.SetActiveAsync(await StdAsync(scope, StandardKind.Subject, "INFO"), false)).Succeeded);

            // Writing a global row outside the platform scope is refused by the context itself.
            var tracked = await scope.Db.CurriculumTemplates.SingleAsync(t => t.Id == published);
            tracked.Name = "Modificat";
            await Assert.ThrowsAnyAsync<Exception>(() => scope.Db.SaveChangesAsync());
        }

        [Fact]
        public async Task Takeover_maps_by_standard_code_not_by_subject_id_and_creates_an_independent_copy()
        {
            await using var sp = _db.BuildServices();
            var code = Code();
            var global = await PublishedGlobalAsync(sp, code, 2026);
            var schoolA = await SchoolAsync(sp);
            var schoolB = await SchoolAsync(sp);
            int infoA, infoB;
            await using (var a = await As(sp, schoolA, schoolA.Admin))
                infoA = await Ok(a.Subjects.CreateAsync(new SubjectInput { Code = "INFO", Name = "Informatică", Abbreviation = "Info", ActivityTypeIds = { Theory } }));
            await using (var b = await As(sp, schoolB, schoolB.Admin))
            {
                // Different code, same name: only suggested, never associated automatically.
                await Ok(b.Subjects.CreateAsync(new SubjectInput { Code = "PAD", Name = "Padding", Abbreviation = "Pad", ActivityTypeIds = { Theory } }));
                infoB = await Ok(b.Subjects.CreateAsync(new SubjectInput { Code = "INF", Name = "Informatica", Abbreviation = "Inf", ActivityTypeIds = { Theory } }));
            }
            Assert.NotEqual(infoA, infoB);
            var infoStd = 0;

            // School A: INFO found by its code; the rest is missing and created on request.
            int copyA;
            await using (var a = await As(sp, schoolA, schoolA.Manager))
            {
                infoStd = await StdAsync(a, StandardKind.Subject, "INFO");
                var preview = await Ok(a.Takeover.PreviewAsync(new TakeoverInput { TemplateId = global }));
                var info = preview.Rows.Single(r => r.StandardId == infoStd);
                Assert.Equal(MappingStatus.AutoByCode, info.Status);
                Assert.Equal(infoA, info.SelectedId);
                Assert.Equal(MappingStatus.Missing, preview.Rows.Single(r => r.Kind == StandardKind.Cycle).Status);
                Assert.True(preview.Unresolved > 0);

                var refused = await a.Takeover.ConfirmAsync(new TakeoverInput { TemplateId = global, Code = code, Name = "Plan A" });
                Assert.Equal(CurriculumMessages.UnresolvedMappings, refused.MessageKey);

            }
            await using (var viewer = await As(sp, schoolA, schoolA.Viewer))
                Assert.Equal(ServiceErrorKind.Forbidden, (await viewer.Takeover.PreviewAsync(new TakeoverInput { TemplateId = global })).ErrorKind);
            await using (var a = await As(sp, schoolA, schoolA.Manager))
            {
                var preview = await Ok(a.Takeover.PreviewAsync(new TakeoverInput { TemplateId = global }));
                var input = new TakeoverInput
                {
                    TemplateId = global, Code = code, Name = "Plan A",
                    Rows = preview.Rows.Where(r => r.SelectedId == null).Select(r => new TakeoverRowInput { Kind = r.Kind, StandardId = r.StandardId, Create = true }).ToList()
                };
                // Profiles and specializations can be created because their parents are created in the same takeover.
                preview = await Ok(a.Takeover.PreviewAsync(input));
                Assert.Equal(preview.Rows.Count(r => r.SelectedId == null), preview.Creations.Count);
                Assert.Equal(0, preview.Unresolved);
                copyA = await Ok(a.Takeover.ConfirmAsync(input));
                Assert.Equal(CurriculumMessages.AlreadyTakenOver, (await a.Takeover.ConfirmAsync(input)).MessageKey);

                var copy = await a.Db.CurriculumTemplates.AsNoTracking().Include(t => t.Items).SingleAsync(t => t.Id == copyA);
                Assert.Equal(schoolA.InstitutionId, copy.InstitutionId);
                Assert.Equal(global, copy.SourceTemplateId);
                Assert.Equal(CurriculumTemplateStatus.Draft, copy.Status);
                Assert.False(copy.IsOfficial);
                Assert.Contains(copy.Items, i => i.SubjectId == infoA);
                Assert.Equal("LIC", copy.EducationCycleCode);
                // The association is remembered: the next preview finds it.
                var again = await Ok(a.Takeover.PreviewAsync(new TakeoverInput { TemplateId = global }));
                Assert.Equal(MappingStatus.PreviouslyMapped, again.Rows.Single(r => r.StandardId == infoStd).Status);
                Assert.Equal(code + " v1", again.TakenOverAs);
            }

            // School B: "INF" / "Informatica" is not taken by approximation; the user associates it explicitly.
            await using (var b = await As(sp, schoolB, schoolB.Admin))
            {
                var preview = await Ok(b.Takeover.PreviewAsync(new TakeoverInput { TemplateId = global }));
                var info = preview.Rows.Single(r => r.StandardId == infoStd);
                Assert.Equal(MappingStatus.NeedsManual, info.Status);
                Assert.Null(info.SelectedId);
                Assert.Equal(infoB, info.SuggestedId);
                var rows = preview.Rows.Where(r => r.SelectedId == null)
                    .Select(r => r.StandardId == infoStd
                        ? new TakeoverRowInput { Kind = r.Kind, StandardId = r.StandardId, LocalId = infoB }
                        : new TakeoverRowInput { Kind = r.Kind, StandardId = r.StandardId, Create = true }).ToList();
                var input = new TakeoverInput { TemplateId = global, Code = code, Name = "Plan B", Rows = rows };
                preview = await Ok(b.Takeover.PreviewAsync(input));
                Assert.Equal(0, preview.Unresolved);
                Assert.Contains(preview.NewAssociations, r => r.StandardId == infoStd);
                var copyB = await Ok(b.Takeover.ConfirmAsync(input));
                var copy = await b.Db.CurriculumTemplates.AsNoTracking().Include(t => t.Items).SingleAsync(t => t.Id == copyB);
                Assert.Contains(copy.Items, i => i.SubjectId == infoB);
                Assert.Equal(infoStd, await b.Db.Subjects.Where(s => s.Id == infoB).Select(s => s.StandardItemId).SingleAsync());
                // Same standard subject, different local ids: the copies stay in their institutions.
                Assert.DoesNotContain(copy.Items, i => i.SubjectId == infoA);
                Assert.False((await b.Templates.GetAsync(copyA)).Succeeded);
            }

            // Copy independence: editing the copy changes neither the global template nor the other copy.
            await using (var a = await As(sp, schoolA, schoolA.Admin))
            {
                var line = await a.Db.CurriculumTemplateItems.Where(i => i.CurriculumTemplateId == copyA && i.SubjectId == infoA).Select(i => i.Id).SingleAsync();
                await Ok(a.Templates.SaveItemAsync(copyA, line, new ItemInput { SubjectId = infoA, ComponentId = 1, Hours = { new ItemHoursInput { GradeNumber = 9, Weekly = "3" }, new ItemHoursInput { GradeNumber = 10, Weekly = "3" } } }));
                var copy = await a.Db.CurriculumTemplates.AsNoTracking().SingleAsync(t => t.Id == copyA);
                Assert.True(copy.IsModifiedFromSource);
                Assert.Equal(global, copy.SourceTemplateId);
                var detail = await Ok(a.Templates.GetAsync(copyA));
                Assert.True(detail.CanEdit);
                await Ok(a.Templates.PublishAsync(copyA));
            }
            await using (var admin = await UserScope.CreateAsync(sp, await PlatformAdminAsync()))
            {
                var globalHours = await admin.Db.CurriculumTemplateItemHours.Where(h => h.CurriculumTemplateId == global).Select(h => h.WeeklyHours).ToListAsync();
                Assert.DoesNotContain(3m, globalHours);
                // Archiving the global version does not touch the copies.
                await Ok(admin.Templates.ArchiveAsync(global));
            }
            await using (var a = await As(sp, schoolA, schoolA.Director))
                Assert.Equal(CurriculumTemplateStatus.Published, (await Ok(a.Templates.GetAsync(copyA))).Template.Status);
        }

        [Fact]
        public async Task Institutional_templates_follow_the_roles_and_prevent_duplicates()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            int cycle, regime, subject;
            await using (var admin = await As(sp, school, school.Admin))
            {
                cycle = await Ok(admin.Cycles.CreateAsync(new EducationCycleInput { Code = "GIM", Name = "Gimnaziu", GradeFrom = 5, GradeTo = 8, Color = "#DCE8FB" }));
                regime = await Ok(admin.Regimes.CreateAsync(new StudyRegimeInput { Code = "NORMAL", Name = "Normal" }));
                subject = await Ok(admin.Subjects.CreateAsync(new SubjectInput { Code = "MATE", Name = "Matematică", Abbreviation = "Mat", ActivityTypeIds = { Theory } }));
            }
            TemplateInput Header(string code) => new()
            {
                Code = code, Name = "Plan propriu " + code, CycleId = cycle, StudyRegimeId = regime, EducationFormCode = "ZI",
                EntryGradeNumber = 5, Grades = { 5, 6 }
            };

            foreach (var user in new[] { school.Secretariat, school.Viewer, school.Director })
            {
                await using var scope = await As(sp, school, user);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Templates.CreateAsync(false, Header("P1"))).ErrorKind);
                Assert.True(scope.Templates.Permissions.CanView);
            }

            int id;
            await using (var manager = await As(sp, school, school.Manager))
            {
                id = await Ok(manager.Templates.CreateAsync(false, Header("P1")));
                Assert.Equal(nameof(TemplateInput.Code), (await manager.Templates.CreateAsync(false, Header("p1"))).Field);
                var grades = Header("P2");
                grades.Grades = new List<byte> { 9 };
                Assert.Equal(CurriculumMessages.GradeOutsideCycle, (await manager.Templates.CreateAsync(false, grades)).MessageKey);
                // A global-only field is refused here: the institution uses its own subjects, not standard ones.
                Assert.False((await manager.Templates.SaveItemAsync(id, null, new ItemInput { StandardSubjectId = 102, Hours = { new ItemHoursInput { GradeNumber = 5, Weekly = "4" } } })).Succeeded);
                await Ok(manager.Templates.SaveItemAsync(id, null, new ItemInput { SubjectId = subject, Hours = { new ItemHoursInput { GradeNumber = 5, Weekly = "4" }, new ItemHoursInput { GradeNumber = 6, Weekly = "4" } } }));
                var dup = await Ok(manager.Templates.DuplicateAsync(id, new DuplicateInput { Code = "P1-COPIE", Name = "Copie" }));
                Assert.Equal(nameof(DuplicateInput.Code), (await manager.Templates.DuplicateAsync(id, new DuplicateInput { Code = "P1-COPIE", Name = "Copie" })).Field);
                Assert.Equal(id, (await manager.Db.CurriculumTemplates.AsNoTracking().SingleAsync(t => t.Id == dup)).SourceTemplateId);
                // The duplicate depends on the original: the original cannot be deleted; the duplicate can.
                Assert.Equal(CurriculumMessages.HasDependents, (await manager.Templates.DeleteAsync(id)).MessageKey);
                await Ok(manager.Templates.DeleteAsync(dup));
            }
            await using (var director = await As(sp, school, school.Director))
            {
                Assert.False((await director.Templates.SaveItemAsync(id, null, new ItemInput { Label = "x", Hours = { new ItemHoursInput { GradeNumber = 5, Weekly = "1" } } })).Succeeded);
                await Ok(director.Templates.PublishAsync(id));
            }
            await using (var viewer = await As(sp, school, school.Viewer))
            {
                Assert.False((await viewer.Templates.ArchiveAsync(id)).Succeeded);
                Assert.Contains((await viewer.Templates.ListAsync(TemplateScope.Institution, new TemplateFilter())).Items, c => c.Id == id);
            }
            // Another institution sees nothing of it.
            var other = await SchoolAsync(sp);
            await using (var scope = await As(sp, other, other.Admin))
            {
                Assert.False((await scope.Templates.GetAsync(id)).Succeeded);
                Assert.DoesNotContain((await scope.Templates.ListAsync(TemplateScope.Institution, new TemplateFilter())).Items, c => c.Id == id);
            }
        }

        [Fact]
        public async Task Standard_mappings_are_one_to_one_per_institution()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await using var scope = await As(sp, school, school.Admin);
            var a = await Ok(scope.Subjects.CreateAsync(new SubjectInput { Code = "INF", Name = "Informatică A", Abbreviation = "IA", ActivityTypeIds = { Theory } }));
            var b = await Ok(scope.Subjects.CreateAsync(new SubjectInput { Code = "TIC2", Name = "Informatică B", Abbreviation = "IB", ActivityTypeIds = { Theory } }));
            var info = await StdAsync(scope, StandardKind.Subject, "INFO");
            var refused = await scope.Mappings.SaveAsync(new MappingsInput
            {
                Kind = StandardKind.Subject, Rows = { new MappingRowInput { LocalId = a, StandardId = info }, new MappingRowInput { LocalId = b, StandardId = info } }
            });
            Assert.False(refused.Succeeded);
            await Ok(scope.Mappings.SaveAsync(new MappingsInput { Kind = StandardKind.Subject, Rows = { new MappingRowInput { LocalId = a, StandardId = info } } }));
            // Moving the association to another subject in the same save (two passes, no unique-index clash).
            await Ok(scope.Mappings.SaveAsync(new MappingsInput
            {
                Kind = StandardKind.Subject, Rows = { new MappingRowInput { LocalId = a, StandardId = null }, new MappingRowInput { LocalId = b, StandardId = info } }
            }));
            Assert.Equal(info, await scope.Db.Subjects.Where(s => s.Id == b).Select(s => s.StandardItemId).SingleAsync());
            Assert.Null(await scope.Db.Subjects.Where(s => s.Id == a).Select(s => s.StandardItemId).SingleAsync());
            // The code and the name of the subject are not touched by the association.
            Assert.Equal("TIC2", await scope.Db.Subjects.Where(s => s.Id == b).Select(s => s.Code).SingleAsync());

            await using var viewer = await As(sp, school, school.Viewer);
            Assert.False((await viewer.Mappings.SaveAsync(new MappingsInput { Kind = StandardKind.Subject, Rows = { new MappingRowInput { LocalId = a, StandardId = info } } })).Succeeded);
        }

        [Fact]
        public async Task Catalog_import_is_idempotent_and_keeps_test_data_apart()
        {
            await using var sp = _db.BuildServices();
            await using var scope = await UserScope.CreateAsync(sp, await PlatformAdminAsync());
            var path = Path.Combine(AppContext.BaseDirectory, "TestData", "curriculum-test-catalog.json");
            var json = (await File.ReadAllTextAsync(path)).Replace("TEST-DEMO", Code());
            var definition = CatalogDefinition.Parse(json);
            Assert.True(definition.IsTest);
            Assert.All(definition.Templates, t => Assert.StartsWith(CurriculumCatalogImporter.TestPrefix, t.Code));

            Assert.All(await scope.Importer.ImportAsync(definition, allowTestData: false), r => Assert.Equal(ImportOutcome.Invalid, r.Outcome));
            var first = await scope.Importer.ImportAsync(definition, allowTestData: true);
            Assert.All(first, r => Assert.Equal(ImportOutcome.Created, r.Outcome));
            var second = await scope.Importer.ImportAsync(CatalogDefinition.Parse(json), allowTestData: true);
            Assert.All(second, r => Assert.Equal(ImportOutcome.Unchanged, r.Outcome));

            var code = definition.Templates[0].Code;
            var stored = await scope.Db.CurriculumTemplates.AsNoTracking().Where(t => t.InstitutionId == null && t.Code == code).OrderBy(t => t.VersionNumber).ToListAsync();
            Assert.Equal(definition.Templates.Count(t => t.Code == code), stored.Count);
            Assert.All(stored, t => Assert.False(t.IsOfficial));
            if (stored.Count > 1) Assert.Equal(stored[0].Id, stored[1].PreviousVersionId);

            // A published version never changes: a different definition is a conflict.
            var changed = CatalogDefinition.Parse(json);
            changed.Templates[0].Items[0].Hours.First().Value.Weekly = 7;
            Assert.Equal(ImportOutcome.Conflict, (await scope.Importer.ImportAsync(changed, allowTestData: true))[0].Outcome);
            // Test data cannot pose as official, nor use codes outside TEST-.
            var official = CatalogDefinition.Parse(json);
            official.Templates[0].IsOfficial = true;
            Assert.Equal(ImportOutcome.Invalid, (await scope.Importer.ImportAsync(official, true))[0].Outcome);
            var wrongCode = CatalogDefinition.Parse(json);
            wrongCode.Templates[0].Code = "OMEC-X";
            Assert.Equal(ImportOutcome.Invalid, (await scope.Importer.ImportAsync(wrongCode, true)).First(r => r.Code == "OMEC-X").Outcome);
            // A draft (publish: false) is replaced by the definition.
            var draft = CatalogDefinition.Parse(json.Replace(code, code + "D"));
            foreach (var t in draft.Templates) t.Publish = false;
            await scope.Importer.ImportAsync(draft, true);
            draft.Templates[0].Name = "Nume schimbat";
            Assert.Equal(ImportOutcome.Updated, (await scope.Importer.ImportAsync(draft, true))[0].Outcome);
        }
    }
}
