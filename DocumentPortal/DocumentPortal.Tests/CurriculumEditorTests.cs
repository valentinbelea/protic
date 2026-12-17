using DocumentPortal.Models;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services;
using DocumentPortal.Services.Curriculum;
using DocumentPortal.ViewModels.Curriculum;
using DocumentPortal.ViewModels.Structure;
using DocumentPortal.ViewModels.Subjects;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    /// <summary>
    /// Stage 4.1.2: matrix editor of the curriculum templates (totals, check, saving, concurrency). Only fictitious
    /// test data (TEST- codes), never values of official framework plans.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class CurriculumEditorTests
    {
        private readonly TestDatabase _db;
        public CurriculumEditorTests(TestDatabase db) => _db = db;

        private const int Theory = 1;
        private const int Lab = 2;
        private const int TC = 1;
        private const int CS = 5;
        private const int CDEOS = 6;
        private const int AreaLC = 1;
        private const int AreaMSN = 2;

        private static async Task<T> Ok<T>(Task<ServiceResult<T>> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + string.Join(",", result.Args) + " " + string.Join("; ", result.Details.Select(d => d.Key)));
            return result.Value!;
        }

        private static async Task Ok(Task<ServiceResult> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + string.Join(",", result.Args) + " " + string.Join("; ", result.Details.Select(d => d.Key)));
        }

        private static string Code() => ("TEST-" + Guid.NewGuid().ToString("N")[..8]).ToUpperInvariant();

        private static EditorCell Fixed(int component, byte grade, decimal hours, params (int Type, decimal Hours)[] activities) => new()
        {
            ComponentId = component, Grade = grade, Kind = CurriculumValueKind.Fixed, Weekly = hours,
            Activities = activities.Select(a => new EditorActivity { ActivityTypeId = a.Type, Weekly = a.Hours }).ToList()
        };

        private static EditorCell Range(int component, byte grade, decimal? min, decimal? max) =>
            new() { ComponentId = component, Grade = grade, Kind = CurriculumValueKind.Range, Min = min, Max = max };

        private static EditorCell Annual(int component, byte grade, short hours) =>
            new() { ComponentId = component, Grade = grade, Kind = CurriculumValueKind.Annual, Annual = hours };

        private static EditorCell NotApplicable(int component, byte grade) =>
            new() { ComponentId = component, Grade = grade, NotApplicable = true };

        private static EditorRow Row(int key, int? area, string label, params EditorCell[] cells) =>
            new() { Key = key, AreaId = area, Label = label, Order = Math.Abs(key) * 10, Cells = cells.ToList() };

        /// <summary>Fictitious plan with two grades and three components.</summary>
        private static EditorDocument Plan() => new()
        {
            Grades = { 9, 10 }, Components = { TC, CS, CDEOS }, Areas = { AreaLC, AreaMSN },
            Rows =
            {
                Row(1, AreaMSN, "Disciplina A", Fixed(TC, 9, 4), Fixed(TC, 10, 3.5m), Fixed(CS, 9, 0.5m)),
                Row(2, AreaMSN, "Disciplina B", Fixed(TC, 9, 1, (Theory, 1)), Fixed(CS, 9, 2, (Theory, 0.5m), (Lab, 1)), NotApplicable(TC, 10)),
                Row(3, AreaLC, "Disciplina C", Range(CDEOS, 9, 1, 3), Annual(TC, 10, 36)),
                Row(4, AreaLC, "Disciplina D", Fixed(TC, 9, 0), Fixed(TC, 10, 0.5m))
            }
        };

        [Fact]
        public void Totals_handle_fractions_intervals_annual_hours_and_activities()
        {
            var d = Plan();
            var tc9 = CurriculumMatrix.Component(d, 9, TC);
            Assert.Equal(5m, tc9.Min);
            Assert.Equal(5m, tc9.Max);
            Assert.Equal(2, tc9.Subjects); // the explicit 0 counts no subject
            var g9 = CurriculumMatrix.Grade(d, 9);
            Assert.Equal(8.5m, g9.Min);  // 4 + 0.5 + 1 + 2 + 1 (interval minimum) + 0
            Assert.Equal(10.5m, g9.Max); // … + 3 (interval maximum)
            Assert.False(g9.IsFixed);
            Assert.Equal(3, g9.Subjects);
            // Undistributed: A 4 + 0.5, B 1 − 1 = 0 and 2 − 1.5 = 0.5; the interval is not distributable.
            Assert.Equal(5m, g9.Undistributed);
            var g10 = CurriculumMatrix.Grade(d, 10);
            Assert.Equal(4m, g10.Min);   // 3.5 + 0.5; not applicable and annual hours count no weekly hours
            Assert.Equal(36, g10.Annual);
            Assert.Equal(3, g10.Subjects);
            var area = CurriculumMatrix.Area(d, AreaLC, 9);
            Assert.Equal((1m, 3m), (area.Min, area.Max));

            // References: green within, orange below, red above; an interval reaching below the reference is incomplete.
            Assert.Equal(ReferenceStatus.Incomplete, CurriculumMatrix.Compare(g10, new EditorReference { Grade = 10, Weekly = 6 })!.Status);
            Assert.Equal(-2m, CurriculumMatrix.Compare(g10, new EditorReference { Grade = 10, Weekly = 6 })!.DiffMin);
            Assert.Equal(ReferenceStatus.Ok, CurriculumMatrix.Compare(g10, new EditorReference { Grade = 10, Weekly = 4 })!.Status);
            Assert.Equal(ReferenceStatus.Exceeded, CurriculumMatrix.Compare(g10, new EditorReference { Grade = 10, Weekly = 3.5m })!.Status);
            Assert.Equal(ReferenceStatus.Ok, CurriculumMatrix.Compare(g9, new EditorReference { Grade = 9, Min = 8, Max = 11 })!.Status);
            Assert.Equal(ReferenceStatus.Incomplete, CurriculumMatrix.Compare(g9, new EditorReference { Grade = 9, Weekly = 10 })!.Status);
            Assert.Equal(ReferenceStatus.Exceeded, CurriculumMatrix.Compare(g9, new EditorReference { Grade = 9, Min = 7, Max = 9 })!.Status);
        }

        [Fact]
        public void The_check_reports_errors_warnings_and_information_with_their_place()
        {
            var d = Plan();
            d.Rows[0].Cells.Add(Range(CDEOS, 10, 3, 2));                                // minimum above maximum
            d.Rows[1].Cells[0].Activities.Add(new EditorActivity { ActivityTypeId = Lab, Weekly = 1 }); // B, IX TC: 2 of 1 hour
            d.Rows[2].Cells[0].Activities.Add(new EditorActivity { ActivityTypeId = Theory, Weekly = 1 }); // interval distributed
            d.Rows[3].Cells.Add(new EditorCell { ComponentId = CS, Grade = 10, Weekly = -1 }); // negative
            d.Rows.Add(Row(5, AreaMSN, "Disciplina A", Fixed(TC, 9, 1)));                  // duplicate
            d.Rows.Add(new EditorRow { Key = 6, StandardSubjectId = 102, Cells = { Fixed(TC, 9, 1) } }); // standard subject not associated
            d.References.Add(new EditorReference { Grade = 9, Weekly = 30 });
            var context = new CurriculumValidationContext
            {
                IsGlobal = false, ActivityTypes = new Dictionary<int, string> { [Theory] = "Teorie", [Lab] = "Laborator" }
            };
            var check = CurriculumValidationService.Check(d, context);
            bool Has(IssueSeverity s, string key, int? row = null) => check.Issues.Any(i => i.Severity == s && i.Key == key && (row == null || i.RowKey == row));

            Assert.True(Has(IssueSeverity.Error, CurriculumIssues.MinAboveMax, 1));
            Assert.True(Has(IssueSeverity.Error, CurriculumIssues.ActivitiesExceed, 2));
            Assert.True(Has(IssueSeverity.Warning, CurriculumIssues.ActivitiesIncomplete, 2)); // CS 1.5 of 2
            Assert.True(Has(IssueSeverity.Error, CurriculumIssues.ActivitiesOnNonFixed, 3));
            Assert.True(Has(IssueSeverity.Error, CurriculumIssues.Negative, 4));
            Assert.True(Has(IssueSeverity.Warning, CurriculumIssues.Duplicate, 5));
            Assert.True(Has(IssueSeverity.Error, CurriculumIssues.MappingMissing, 6));
            Assert.True(Has(IssueSeverity.Warning, CurriculumIssues.ReferenceIncomplete));
            var place = check.Issues.First(i => i.Key == CurriculumIssues.MinAboveMax);
            Assert.Equal(((byte?)10, (int?)CDEOS), (place.Grade, place.ComponentId));
            // Errors first, then warnings, then information.
            Assert.Equal(check.Issues.OrderBy(i => i.Severity).Select(i => i.Key), check.Issues.Select(i => i.Key));

            // Without the errors the plan has only warnings; a global template never distributes hours on activities.
            var clean = Plan();
            Assert.Equal(0, CurriculumValidationService.Check(clean, context).Errors);
            var global = CurriculumValidationService.Check(clean, new CurriculumValidationContext { IsGlobal = true });
            Assert.Contains(global.Issues, i => i.Key == CurriculumIssues.ActivitiesInGlobal);
            // A grade without any hours is an error.
            clean.Grades.Add(11);
            Assert.Contains(CurriculumValidationService.Check(clean, context).Issues, i => i.Key == CurriculumIssues.GradeNoSubjects && i.Grade == 11);
        }

        private async Task<(UserScope Scope, int Id)> GlobalDraftAsync(ServiceProvider sp)
        {
            var scope = await UserScope.CreateAsync(sp, await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin"));
            var id = await Ok(scope.Templates.CreateAsync(true, new TemplateInput
            {
                Code = Code(), Name = "Plan de test", CycleCode = "LIC", StudyRegimeCode = "NORMAL", EducationFormCode = "ZI",
                EntryGradeNumber = 9, Grades = { 9, 10 }
            }));
            return (scope, id);
        }

        [Fact]
        public async Task Saving_sends_changed_rows_checks_the_row_version_and_protects_published_templates()
        {
            await using var sp = _db.BuildServices();
            var (scope, id) = await GlobalDraftAsync(sp);
            await using var _ = scope;
            var view = await Ok(scope.Editor.GetAsync(id));
            Assert.True(view.CanEdit);
            Assert.Equal(new byte[] { 9, 10 }, view.Document.Grades);
            Assert.Empty(view.Document.Rows);

            // A standard subject, a generic position and an empty new row; components, areas and references of the plan.
            var info = await scope.Db.StandardNomenclatureItems.Where(s => s.Kind == StandardKind.Subject && s.Code == "INFO").Select(s => s.Id).SingleAsync();
            var changes = new EditorChanges
            {
                RowVersion = view.Document.RowVersion, Components = new List<int> { TC, CDEOS }, Areas = new List<int> { AreaMSN, AreaLC },
                Rows =
                {
                    new EditorRow { Key = -1, AreaId = AreaMSN, StandardSubjectId = info, Order = 10, Cells = { Fixed(TC, 9, 1), Fixed(TC, 10, 1.5m), Range(CDEOS, 9, 0, 1) } },
                    new EditorRow { Key = -2, AreaId = AreaLC, Label = "Limba modernă 1", PositionCode = CurriculumPositions.ModernLanguage1, Order = 20,
                        Cells = { Fixed(TC, 9, 2), Annual(TC, 10, 36), NotApplicable(CDEOS, 10) } },
                    new EditorRow { Key = -3, AreaId = AreaLC, Label = "Disciplină opțională", PositionCode = CurriculumPositions.Optional, Order = 30 }
                },
                References = new List<EditorReference> { new() { Grade = 9, Weekly = 4 }, new() { Grade = 9, ComponentId = CDEOS, Min = 0, Max = 1 } }
            };
            var saved = await Ok(scope.Editor.SaveAsync(id, changes));
            Assert.Equal(3, saved.KeyMap.Count);
            var doc = saved.Document;
            Assert.Equal(new[] { TC, CDEOS }, doc.Components);
            Assert.Equal(new[] { AreaMSN, AreaLC }, doc.Areas);
            Assert.Equal(3, doc.Rows.Count);
            var lm = doc.Rows.Single(r => r.Key == saved.KeyMap[-2]);
            Assert.Equal(CurriculumPositions.ModernLanguage1, lm.PositionCode);
            Assert.Equal(CurriculumValueKind.Annual, lm.Cells.Single(c => c.Grade == 10 && c.ComponentId == TC).Kind);
            Assert.True(lm.Cells.Single(c => c.ComponentId == CDEOS).NotApplicable);
            Assert.Equal(1.5m, doc.Rows.Single(r => r.Key == saved.KeyMap[-1]).Cells.Single(c => c.Grade == 10).Weekly);
            Assert.Empty(doc.Rows.Single(r => r.Key == saved.KeyMap[-3]).Cells); // an empty draft row is kept
            // The row of a subject with two components is two lines of the template, sharing the row number.
            var lines = await scope.Db.CurriculumTemplateItems.AsNoTracking().Where(i => i.CurriculumTemplateId == id && i.RowNumber == saved.KeyMap[-1]).ToListAsync();
            Assert.Equal(new int?[] { TC, CDEOS }, lines.Select(i => i.CurriculumComponentId).OrderBy(c => c));
            Assert.Equal(2, doc.References.Count);

            // A second save with the old row version is refused: nothing of the other change is overwritten.
            var stale = await scope.Editor.SaveAsync(id, new EditorChanges { RowVersion = view.Document.RowVersion, DeletedRows = { saved.KeyMap[-1] } });
            Assert.Equal(ServiceErrorKind.Conflict, stale.ErrorKind);
            Assert.Equal(3, (await Ok(scope.Editor.GetAsync(id))).Document.Rows.Count);

            // Only the changed row is sent: a value changed, one cell removed; another row only moves; the empty row is deleted.
            var row = doc.Rows.Single(r => r.Key == saved.KeyMap[-1]);
            row.Cells.RemoveAll(c => c.ComponentId == CDEOS);
            row.Cells.Single(c => c.Grade == 9).Weekly = 0.5m;
            var second = await Ok(scope.Editor.SaveAsync(id, new EditorChanges
            {
                RowVersion = doc.RowVersion, Rows = { row }, DeletedRows = { saved.KeyMap[-3] },
                Positions = { new EditorRowPosition { Key = saved.KeyMap[-2], AreaId = AreaMSN, Order = 5 } }
            }));
            Assert.Equal(2, second.Document.Rows.Count);
            Assert.Equal(saved.KeyMap[-2], second.Document.Rows[0].Key); // moved first, into the other area
            Assert.Equal(AreaMSN, second.Document.Rows[0].AreaId);
            Assert.Single(await scope.Db.CurriculumTemplateItems.AsNoTracking().Where(i => i.CurriculumTemplateId == id && i.RowNumber == saved.KeyMap[-1]).ToListAsync());
            // The component without hours stays a column of the plan.
            Assert.Equal(new[] { TC, CDEOS }, second.Document.Components);

            // Invalid values are refused by the server as well.
            var bad = second.Document.Rows[1];
            bad.Cells.Add(Range(CDEOS, 10, 3, 1));
            Assert.Equal(CurriculumEditorService.CellInvalid, (await scope.Editor.SaveAsync(id, new EditorChanges { RowVersion = second.Document.RowVersion, Rows = { bad } })).MessageKey);

            // Publishing is blocked by an error of the check (an interval without maximum), then allowed.
            var incomplete = second.Document.Rows[1];
            incomplete.Cells.RemoveAll(c => c.ComponentId == CDEOS && c.Grade == 10);
            incomplete.Cells.Add(Range(CDEOS, 10, 1, null));
            var third = await Ok(scope.Editor.SaveAsync(id, new EditorChanges { RowVersion = second.Document.RowVersion, Rows = { incomplete } }));
            var refused = await scope.Templates.PublishAsync(id);
            Assert.Equal(CurriculumIssues.ValueMissing, refused.MessageKey);
            var fixedRow = third.Document.Rows[1];
            fixedRow.Cells.Single(c => c.ComponentId == CDEOS).Max = 2;
            await Ok(scope.Editor.SaveAsync(id, new EditorChanges { RowVersion = third.Document.RowVersion, Rows = { fixedRow } }));
            await Ok(scope.Templates.PublishAsync(id));

            // A published template is read-only in the editor; a new version copies the whole content.
            var published = await Ok(scope.Editor.GetAsync(id));
            Assert.False(published.CanEdit);
            Assert.True(published.CanNewVersion);
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Editor.SaveAsync(id, new EditorChanges { RowVersion = published.Document.RowVersion })).ErrorKind);
            var v2 = await Ok(scope.Templates.NewVersionAsync(id));
            var copy = await Ok(scope.Editor.GetAsync(v2));
            Assert.True(copy.CanEdit);
            Assert.Equal(published.Document.Components, copy.Document.Components);
            Assert.Equal(published.Document.Areas, copy.Document.Areas);
            Assert.Equal(published.Document.References.Count, copy.Document.References.Count);
            Assert.Equal(published.Document.Rows.Select(r => (r.Key, r.Label, r.PositionCode, r.Cells.Count)),
                copy.Document.Rows.Select(r => (r.Key, r.Label, r.PositionCode, r.Cells.Count)));
            Assert.Equal(CurriculumValueKind.Range, copy.Document.Rows[1].Cells.Single(c => c.ComponentId == CDEOS && c.Grade == 10).Kind);
            Assert.Equal(published.Document.RowVersion, (await Ok(scope.Editor.GetAsync(id))).Document.RowVersion); // the original is unchanged
        }

        [Fact]
        public async Task Institutional_templates_distribute_hours_on_activities_within_the_institution()
        {
            await using var sp = _db.BuildServices();
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var manager = await _db.CreateUserAsync(TestData.Unique("tm"));
            var viewer = await _db.CreateUserAsync(TestData.Unique("view"));
            int institution;
            await using (var p = await UserScope.CreateAsync(sp, platformAdmin))
            {
                institution = await Ok(p.Institutions.CreateAsync(TestData.Institution()));
                await Ok(p.Members.AddMemberAsync(institution, manager.Username, new[] { InstitutionRoleCodes.InstitutionAdmin }));
                await Ok(p.Members.AddMemberAsync(institution, viewer.Username, new[] { InstitutionRoleCodes.Viewer }));
            }
            int id, info, rowKey;
            await using (var m = await UserScope.CreateAsync(sp, manager, institution))
            {
                var cycle = await Ok(m.Cycles.CreateAsync(new EducationCycleInput { Code = "GIM", Name = "Gimnaziu", GradeFrom = 5, GradeTo = 8, Color = "#DCE8FB" }));
                info = await Ok(m.Subjects.CreateAsync(new SubjectInput { Code = "INFO", Name = "Informatică", Abbreviation = "Info", ActivityTypeIds = { Theory, Lab } }));
                id = await Ok(m.Templates.CreateAsync(false, new TemplateInput
                {
                    Code = "P-EDIT", Name = "Plan propriu", CycleId = cycle, EducationFormCode = "ZI", EntryGradeNumber = 5, Grades = { 5, 6 }
                }));
                var view = await Ok(m.Editor.GetAsync(id));
                Assert.Contains(view.Subjects, s => s.Id == info);
                Assert.Equal(new[] { Theory, Lab }, view.SubjectActivities[info].OrderBy(x => x));
                // Informatics 3 hours = theory 1 + laboratory 2; grade VI without distribution.
                var saved = await Ok(m.Editor.SaveAsync(id, new EditorChanges
                {
                    RowVersion = view.Document.RowVersion, Grades = new List<byte> { 5, 6, 7 },
                    Rows = { new EditorRow { Key = -1, SubjectId = info, Order = 10, Cells = { Fixed(0, 5, 3, (Theory, 1), (Lab, 2)), Fixed(0, 6, 1), Fixed(0, 7, 1) } } }
                }));
                rowKey = saved.KeyMap[-1];
                var row = saved.Document.Rows.Single();
                Assert.Equal(3m, row.Cells.Single(c => c.Grade == 5).Weekly); // the curricular value is kept
                Assert.Equal(3m, row.Cells.Single(c => c.Grade == 5).Activities.Sum(a => a.Weekly));
                Assert.Equal(1m, CurriculumMatrix.Grade(saved.Document, 6).Undistributed);
                Assert.Equal(new byte[] { 5, 6, 7 }, saved.Document.Grades);

                var check = await Ok(m.Validation.CheckAsync(id));
                Assert.Equal(0, check.Errors);
                // Unsaved state: the activities exceed the subject.
                var unsaved = saved.Document;
                unsaved.Rows[0].Cells.Single(c => c.Grade == 6).Activities.Add(new EditorActivity { ActivityTypeId = Lab, Weekly = 2 });
                Assert.Contains((await Ok(m.Validation.CheckAsync(id, unsaved))).Issues, i => i.Key == CurriculumIssues.ActivitiesExceed && i.Grade == 6);

                // Removing a grade removes its hours.
                var fewer = await Ok(m.Editor.SaveAsync(id, new EditorChanges { RowVersion = saved.Document.RowVersion, Grades = new List<byte> { 5, 6 } }));
                Assert.DoesNotContain(fewer.Document.Rows[0].Cells, c => c.Grade == 7);
                // A duplicate keeps the distribution (same institution).
                var dup = await Ok(m.Templates.DuplicateAsync(id, new DuplicateInput { Code = "P-EDIT-2", Name = "Copie" }));
                var dupDoc = (await Ok(m.Editor.GetAsync(dup))).Document;
                Assert.Equal(2, dupDoc.Rows[0].Cells.Single(c => c.Grade == 5).Activities.Count);
            }
            await using (var v = await UserScope.CreateAsync(sp, viewer, institution))
            {
                var view = await Ok(v.Editor.GetAsync(id));
                Assert.False(view.CanEdit);
                Assert.False(view.CanPublish);
                Assert.Equal(ServiceErrorKind.Forbidden, (await v.Editor.SaveAsync(id, new EditorChanges { RowVersion = view.Document.RowVersion, DeletedRows = { rowKey } })).ErrorKind);
            }
            // Another institution does not see the template.
            await using (var p = await UserScope.CreateAsync(sp, platformAdmin))
            {
                var other = await Ok(p.Institutions.CreateAsync(TestData.Institution()));
                await Ok(p.Members.AddMemberAsync(other, viewer.Username, new[] { InstitutionRoleCodes.InstitutionAdmin }));
                await using var o = await UserScope.CreateAsync(sp, viewer, other);
                Assert.Equal(ServiceErrorKind.NotFound, (await o.Editor.GetAsync(id)).ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, (await o.Editor.SaveAsync(id, new EditorChanges { RowVersion = "AAAAAAAAAAA=" })).ErrorKind);
            }
        }
    

        [Fact]
        public async Task Editor_endpoints_need_the_antiforgery_token_and_refuse_a_stale_row_version()
        {
            await using var sp = _db.BuildServices();
            var admin = TestData.Unique("padmin");
            int id;
            await using (var scope = await UserScope.CreateAsync(sp, await _db.CreateUserAsync(admin, "Admin")))
            {
                id = await Ok(scope.Templates.CreateAsync(true, new TemplateInput
                {
                    Code = Code(), Name = "Plan de test", CycleCode = "LIC", StudyRegimeCode = "NORMAL", EducationFormCode = "ZI",
                    EntryGradeNumber = 9, Grades = { 9, 10 }
                }));
            }

            using var factory = new PortalFactory(_db);
            var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            var login = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string> { ["username"] = admin, ["password"] = "pass" }));
            Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);

            // The content, the rights and the texts of the editor (in Romanian, the default language).
            using var data = JsonDocument.Parse(await client.GetStringAsync($"/GlobalCurriculum/EditorData/{id}"));
            var root = data.RootElement;
            Assert.True(root.GetProperty("view").GetProperty("canEdit").GetBoolean());
            Assert.Equal("Verifică planul", root.GetProperty("texts").GetProperty("Check the plan").GetString());
            Assert.Equal(",", root.GetProperty("decimalSeparator").GetString());
            var token = root.GetProperty("token").GetString()!;
            var rowVersion = root.GetProperty("view").GetProperty("document").GetProperty("rowVersion").GetString()!;

            HttpRequestMessage Post(string action, object body, bool withToken = true)
            {
                var request = new HttpRequestMessage(HttpMethod.Post, $"/GlobalCurriculum/{action}/{id}") { Content = JsonContent.Create(body) };
                request.Headers.Add("X-Requested-With", "XMLHttpRequest");
                if (withToken) request.Headers.Add("RequestVerificationToken", token);
                return request;
            }
            var changes = new
            {
                rowVersion,
                rows = new[] { new { key = -1, areaId = (int?)null, label = "Disciplina de test", requirement = 1, order = 10,
                    cells = new[] { new { componentId = TC, grade = 9, kind = 1, weekly = 0.5m } } } }
            };
            // Without the token nothing is saved.
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(Post("EditorSave", changes, false))).StatusCode);
            var saved = await client.SendAsync(Post("EditorSave", changes));
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            using var savedJson = JsonDocument.Parse(await saved.Content.ReadAsStringAsync());
            var newKey = savedJson.RootElement.GetProperty("keyMap").GetProperty("-1").GetInt32();
            var row = savedJson.RootElement.GetProperty("document").GetProperty("rows").EnumerateArray().Single();
            Assert.Equal(newKey, row.GetProperty("key").GetInt32());
            Assert.Equal(0.5m, row.GetProperty("cells")[0].GetProperty("weekly").GetDecimal());

            // The same row version a second time: another save happened meanwhile, so it is refused (409), not overwritten.
            var stale = await client.SendAsync(Post("EditorSave", changes));
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            using var staleJson = JsonDocument.Parse(await stale.Content.ReadAsStringAsync());
            Assert.True(staleJson.RootElement.GetProperty("conflict").GetBoolean());

            // The check of the content shown (not saved): a grade without subjects is an error, with its place.
            var check = await client.SendAsync(Post("EditorCheck", savedJson.RootElement.GetProperty("document")));
            Assert.Equal(HttpStatusCode.OK, check.StatusCode);
            using var checkJson = JsonDocument.Parse(await check.Content.ReadAsStringAsync());
            Assert.True(checkJson.RootElement.GetProperty("errors").GetInt32() > 0);
            Assert.Contains(checkJson.RootElement.GetProperty("issues").EnumerateArray(),
                i => i.GetProperty("severity").GetInt32() == 1 && i.GetProperty("grade").ValueKind == JsonValueKind.Number && i.GetProperty("grade").GetInt32() == 10
                     && i.GetProperty("text").GetString()!.StartsWith("Clasa", StringComparison.Ordinal));
            // Publishing is refused while the plan has errors.
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(Post("EditorPublish", new { }))).StatusCode);

            // An institution member without the platform role does not reach the global editor.
            var other = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            var user = await _db.CreateUserAsync(TestData.Unique("user"));
            await other.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string> { ["username"] = user.Username, ["password"] = "pass" }));
            var denied = await other.GetAsync($"/GlobalCurriculum/EditorData/{id}");
            Assert.NotEqual(HttpStatusCode.OK, denied.StatusCode);
        }

        /// <summary>Every text of curriculum-editor.js is sent by the server and translated in Romanian and English.</summary>
        [Fact]
        public void Editor_texts_cover_the_script_and_are_translated()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "DocumentPortal", "wwwroot", "js", "curriculum-editor.js"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var web = Path.Combine(dir!.FullName, "DocumentPortal");
            var script = File.ReadAllText(Path.Combine(web, "wwwroot", "js", "curriculum-editor.js"));
            var used = Regex.Matches(script, @"\b[TF]\(\s*'((?:[^'\\]|\\.)*)'").Select(m => m.Groups[1].Value.Replace("\\'", "'")).ToHashSet();
            var positions = Regex.Match(script, @"POSITION_NAMES = \{(.*?)\};", RegexOptions.Singleline).Groups[1].Value;
            foreach (Match m in Regex.Matches(positions, @":\s*'([^']*)'")) used.Add(m.Groups[1].Value);
            Assert.True(used.Count > 100);
            Assert.Empty(used.Except(CurriculumEditorTexts.Keys));
            foreach (var culture in new[] { "ro", "en" })
            {
                var resx = System.Xml.Linq.XDocument.Load(Path.Combine(web, "Resources", $"SharedResource.{culture}.resx"));
                var names = resx.Root!.Elements("data").Select(e => (string)e.Attribute("name")!).ToList();
                Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
                Assert.Empty(CurriculumEditorTexts.Keys.Except(names));
            }
        }
    }
}
