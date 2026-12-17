using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Data;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Services;
using DocumentPortal.Services.Curriculum;
using DocumentPortal.Services.SchoolYears;
using DocumentPortal.ViewModels.Curriculum;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DocumentPortal.Controllers
{
    /// <summary>
    /// Actions on one template, shared by the institution pages (Timetable › Curriculum plans) and the platform
    /// administration (Global framework plans). The services decide the rights: the controllers only show what they allow.
    /// </summary>
    public abstract class CurriculumTemplatesControllerBase : AppControllerBase
    {
        public const string ChangedEvent = InfrastructureController.ChangedEvent;
        protected const string Views = "~/Views/Curriculum/";
        protected readonly ICurriculumTemplateService Templates;
        protected readonly ICurriculumEditorService Editor;
        protected readonly ICurriculumValidationService Validation;

        protected CurriculumTemplatesControllerBase(ICurriculumTemplateService templates, ICurriculumEditorService editor,
            ICurriculumValidationService validation)
        {
            Templates = templates;
            Editor = editor;
            Validation = validation;
        }

        /// <summary>True for the administration (global templates), false for the institution pages.</summary>
        protected abstract bool IsAdmin { get; }

        protected abstract string ListUrl(string? tab = null);

        protected string DetailsUrl(int id) => Url.Action("Details", new { id })!;

        /// <summary>The administration works only on global templates; the institution pages on visible ones.</summary>
        protected async Task<(TemplateDetail? Detail, IActionResult? Error)> FindAsync(int id)
        {
            var found = await Templates.GetAsync(id);
            if (!found.Succeeded) return (null, FatalResult(found) ?? NotFound());
            if (IsAdmin && !found.Value!.IsGlobal) return (null, NotFound());
            return (found.Value, null);
        }

        public async Task<IActionResult> Details(int id)
        {
            var (detail, error) = await FindAsync(id);
            if (error != null) return error;
            ViewData["IsAdmin"] = IsAdmin;
            return View(Views + "Details.cshtml", detail);
        }

        [HttpGet]
        public async Task<IActionResult> DetailContent(int id)
        {
            var (detail, error) = await FindAsync(id);
            if (error != null) return error;
            ViewData["IsAdmin"] = IsAdmin;
            return PartialView(Views + "_Detail.cshtml", detail);
        }

        // ---- Header ----

        private async Task<TemplateFormModel> FillAsync(TemplateFormModel model)
        {
            model.IsGlobal = IsAdmin;
            model.Lookups = await Templates.GetLookupsAsync(IsAdmin);
            return model;
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            if (!(IsAdmin ? Templates.Permissions.CanManageGlobal : Templates.Permissions.CanManage)) return Forbid();
            var input = new TemplateInput();
            if (IsAdmin) input.StudyRegimeCode = "NORMAL";
            return ModalForm(Views + "Forms/_Template.cshtml", await FillAsync(new TemplateFormModel { Input = input }));
        }

        [HttpPost]
        public async Task<IActionResult> Create(TemplateFormModel model)
        {
            model.Id = null;
            var result = await Templates.CreateAsync(IsAdmin, model.Input);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, "Input");
                return ModalForm(Views + "Forms/_Template.cshtml", await FillAsync(model));
            }
            return ModalSuccess(DetailsUrl(result.Value), "The template was created.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var (detail, error) = await FindAsync(id);
            if (error != null) return error;
            if (!detail!.CanEdit) return Forbid();
            return ModalForm(Views + "Forms/_Template.cshtml", await FillAsync(new TemplateFormModel
            {
                Id = id, Input = Templates.ToInput(detail.Template), IsTakenOver = detail.Template.SourceTemplateId != null
            }));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, TemplateFormModel model)
        {
            model.Id = id;
            var result = await Templates.UpdateAsync(id, model.Input);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, "Input");
                return ModalForm(Views + "Forms/_Template.cshtml", await FillAsync(model));
            }
            return ModalEvent(ChangedEvent, "The template was saved.", DetailsUrl(id));
        }

        // ---- Lines ----

        private async Task<ItemFormModel> FillItemAsync(ItemFormModel model, TemplateDetail detail)
        {
            model.IsGlobal = detail.IsGlobal;
            model.Lookups = await Templates.GetLookupsAsync(detail.IsGlobal);
            model.Grades = detail.Grades.Select(g => g.GradeNumber).OrderBy(g => g).ToList();
            model.TemplateName = detail.Template.Name;
            // One row of hours per grade of the template, in order.
            var hours = model.Input.Hours.ToDictionary(h => h.GradeNumber);
            model.Input.Hours = model.Grades.Select(g => hours.TryGetValue(g, out var h) ? h : new ItemHoursInput { GradeNumber = g }).ToList();
            return model;
        }

        [HttpGet]
        public async Task<IActionResult> Item(int templateId, int? itemId)
        {
            var (detail, error) = await FindAsync(templateId);
            if (error != null) return error;
            if (!detail!.CanEdit) return Forbid();
            var input = new ItemInput { ComponentId = 1 };
            if (itemId != null)
            {
                var row = detail.Items.FirstOrDefault(i => i.Id == itemId);
                if (row == null) return NotFound();
                input = new ItemInput
                {
                    AreaId = row.AreaId, ComponentId = row.ComponentId, StandardSubjectId = row.StandardSubjectId, SubjectId = row.SubjectId,
                    Label = row.Label, ActivityTypeId = row.ActivityTypeId, Requirement = row.Requirement, DisplayOrder = row.DisplayOrder,
                    Notes = row.Notes, RowVersion = row.RowVersion,
                    Hours = row.Hours.Select(h => new ItemHoursInput
                    {
                        GradeNumber = h.Key, Weekly = CurriculumText.Hours(h.Value.Weekly), Min = CurriculumText.Hours(h.Value.Min),
                        Max = CurriculumText.Hours(h.Value.Max), Annual = h.Value.Annual
                    }).ToList()
                };
            }
            return ModalForm(Views + "Forms/_Item.cshtml", await FillItemAsync(new ItemFormModel { TemplateId = templateId, ItemId = itemId, Input = input }, detail));
        }

        [HttpPost]
        public async Task<IActionResult> Item(int templateId, int? itemId, ItemFormModel model)
        {
            var (detail, error) = await FindAsync(templateId);
            if (error != null) return error;
            model.TemplateId = templateId;
            model.ItemId = itemId;
            var result = await Templates.SaveItemAsync(templateId, itemId, model.Input);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, "Input");
                return ModalForm(Views + "Forms/_Item.cshtml", await FillItemAsync(model, detail!));
            }
            return ModalEvent(ChangedEvent, itemId == null ? "The line was added." : "The line was saved.", DetailsUrl(templateId));
        }

        [HttpPost]
        public async Task<IActionResult> DeleteItem(int templateId, int itemId) =>
            LiveResult(await Templates.DeleteItemAsync(itemId), ChangedEvent, "The line was deleted.", DetailsUrl(templateId));

        // ---- Status and versions ----

        [HttpPost]
        public async Task<IActionResult> Publish(int id) =>
            LiveResult(await Templates.PublishAsync(id), ChangedEvent, "The template was published.", DetailsUrl(id));

        [HttpPost]
        public async Task<IActionResult> Archive(int id) =>
            LiveResult(await Templates.ArchiveAsync(id), ChangedEvent, "The template was archived.", DetailsUrl(id));

        [HttpPost]
        public async Task<IActionResult> NewVersion(int id)
        {
            var result = await Templates.NewVersionAsync(id);
            if (!result.Succeeded) return ActionFailure(result, DetailsUrl(id));
            return Success(DetailsUrl(result.Value), "A new draft version was created. Change it, then publish it.");
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await Templates.DeleteAsync(id);
            if (!result.Succeeded) return ActionFailure(result, DetailsUrl(id));
            return Success(ListUrl(IsAdmin ? null : CurriculumTabs.Institution), "The template was deleted.");
        }

        [HttpGet]
        public async Task<IActionResult> Duplicate(int id)
        {
            var (detail, error) = await FindAsync(id);
            if (error != null) return error;
            if (!detail!.CanDuplicate) return Forbid();
            return ModalForm(Views + "Forms/_Duplicate.cshtml", new DuplicateFormModel
            {
                Id = id, SourceName = $"{detail.Template.Name} (v{detail.Template.VersionNumber})",
                Input = new DuplicateInput { Code = detail.Template.Code + "-COPIE", Name = detail.Template.Name + " (copie)" }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Duplicate(int id, DuplicateFormModel model)
        {
            model.Id = id;
            var result = await Templates.DuplicateAsync(id, model.Input);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, "Input");
                var (detail, _) = await FindAsync(id);
                model.SourceName = detail?.Template.Name ?? "";
                return ModalForm(Views + "Forms/_Duplicate.cshtml", model);
            }
            return ModalSuccess(DetailsUrl(result.Value), "The template was duplicated as a new draft.");
        }

        [HttpGet]
        public async Task<IActionResult> Close(int id)
        {
            var (detail, error) = await FindAsync(id);
            if (error != null) return error;
            if (!detail!.CanCloseApplicability) return Forbid();
            var t = detail.Template;
            return ModalForm(Views + "Forms/_Close.cshtml", new CloseFormModel
            {
                Id = id, Name = t.Name, CurrentToCohort = t.ApplicableToCohortYear, CurrentEffectiveTo = t.EffectiveToSchoolYear,
                Input = new CloseApplicabilityInput { ApplicableToCohortYear = t.ApplicableToCohortYear, EffectiveToSchoolYear = t.EffectiveToSchoolYear }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Close(int id, CloseFormModel model)
        {
            model.Id = id;
            var result = await Templates.CloseApplicabilityAsync(id, model.Input);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, "Input");
                var (detail, _) = await FindAsync(id);
                if (detail != null)
                {
                    model.Name = detail.Template.Name;
                    model.CurrentToCohort = detail.Template.ApplicableToCohortYear;
                    model.CurrentEffectiveTo = detail.Template.EffectiveToSchoolYear;
                }
                return ModalForm(Views + "Forms/_Close.cshtml", model);
            }
            return ModalEvent(ChangedEvent, "The applicability was closed.", DetailsUrl(id));
        }

        // ---- Matrix editor (stage 4.1.2): JSON for curriculum-editor.js ----

        /// <summary>Content, rights, choices and texts of the editor. The administration opens only global templates.</summary>
        [HttpGet]
        public async Task<IActionResult> EditorData(int id)
        {
            var (_, error) = await FindAsync(id);
            if (error != null) return error;
            var view = await Editor.GetAsync(id);
            if (!view.Succeeded) return FatalResult(view) ?? NotFound();
            var antiforgery = HttpContext.RequestServices.GetRequiredService<IAntiforgery>();
            return Json(new
            {
                view = view.Value,
                texts = CurriculumEditorTexts.Keys.Distinct().ToDictionary(k => k, k => L[k].Value),
                decimalSeparator = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator,
                token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken,
                urls = EditorUrls(id)
            });
        }

        private object EditorUrls(int id) => new
        {
            data = Url.Action("EditorData", new { id }), save = Url.Action("EditorSave", new { id }), check = Url.Action("EditorCheck", new { id }),
            publish = Url.Action("EditorPublish", new { id }), newVersion = Url.Action("EditorNewVersion", new { id }), details = DetailsUrl(id)
        };

        /// <summary>Error of an editor request as JSON: 404/403 as such, a conflict (409) or a refused change (400) with its message.</summary>
        private IActionResult EditorFailure(ServiceResult result)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            var conflict = result.ErrorKind == ServiceErrorKind.Conflict;
            Response.StatusCode = conflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest;
            return Json(new { error = Message(result), details = result.Details.Select(Format).ToList(), conflict });
        }

        /// <summary>Saves the changes of the editor (only what changed), in one transaction, checking the row version of the template.</summary>
        [HttpPost]
        public async Task<IActionResult> EditorSave(int id, [FromBody] EditorChanges? changes)
        {
            var (_, error) = await FindAsync(id);
            if (error != null) return error;
            if (changes == null) return BadRequest();
            var result = await Editor.SaveAsync(id, changes);
            if (!result.Succeeded) return EditorFailure(result);
            return Json(new { document = result.Value!.Document, keyMap = result.Value.KeyMap.ToDictionary(k => k.Key.ToString(CultureInfo.InvariantCulture), k => k.Value) });
        }

        /// <summary>Checks the plan as shown in the editor (saved or not). Nothing is saved.</summary>
        [HttpPost]
        public async Task<IActionResult> EditorCheck(int id, [FromBody] EditorDocument? document)
        {
            var (_, error) = await FindAsync(id);
            if (error != null) return error;
            if (document != null) document.TemplateId = id;
            var check = await Validation.CheckAsync(id, document);
            if (!check.Succeeded) return EditorFailure(check);
            var c = check.Value!;
            return Json(new
            {
                errors = c.Errors, warnings = c.Warnings, infos = c.Infos,
                issues = c.Issues.Select(i => new
                {
                    severity = (int)i.Severity, text = Format(new ServiceMessage(i.Key, i.Args)),
                    rowKey = i.RowKey, grade = i.Grade, componentId = i.ComponentId, areaId = i.AreaId
                })
            });
        }

        [HttpPost]
        public async Task<IActionResult> EditorPublish(int id)
        {
            var (_, error) = await FindAsync(id);
            if (error != null) return error;
            var result = await Templates.PublishAsync(id);
            if (!result.Succeeded) return EditorFailure(result);
            return Json(new { message = L["The template was published."].Value });
        }

        /// <summary>A new draft version, a full copy of a published one; the editor opens on it.</summary>
        [HttpPost]
        public async Task<IActionResult> EditorNewVersion(int id)
        {
            var (_, error) = await FindAsync(id);
            if (error != null) return error;
            var result = await Templates.NewVersionAsync(id);
            if (!result.Succeeded) return EditorFailure(result);
            return Json(new { id = result.Value, urls = EditorUrls(result.Value), message = L["A new draft version was created. Change it, then publish it."].Value });
        }

        [HttpGet]
        public async Task<IActionResult> Versions(int id)
        {
            var (detail, error) = await FindAsync(id);
            if (error != null) return error;
            var rows = await Templates.GetVersionsAsync(id);
            if (!rows.Succeeded) return FatalResult(rows) ?? NotFound();
            return ModalForm(Views + "Forms/_Versions.cshtml", new VersionsModel { CurrentId = id, Name = detail!.Template.Name, Rows = rows.Value! });
        }
    }

    /// <summary>Timetable › Curriculum plans: the national catalog (published global templates) and the institution's templates.</summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class CurriculumController : CurriculumTemplatesControllerBase
    {
        private readonly ICurriculumTakeoverService _takeover;
        private readonly IStandardMappingService _mappings;
        private readonly ISchoolYearSelection _selection;
        private readonly ApplicationDbContext _db;

        public CurriculumController(ICurriculumTemplateService templates, ICurriculumEditorService editor, ICurriculumValidationService validation,
            ICurriculumTakeoverService takeover, IStandardMappingService mappings, ISchoolYearSelection selection, ApplicationDbContext db)
            : base(templates, editor, validation)
        {
            _takeover = takeover;
            _mappings = mappings;
            _selection = selection;
            _db = db;
        }

        protected override bool IsAdmin => false;

        protected override string ListUrl(string? tab = null) => Url.Action("Index", new { tab })!;

        public async Task<IActionResult> Index(string? tab, TemplateFilter filter)
        {
            var model = await BuildAsync(tab, filter);
            return model == null ? Forbid() : View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Content(string? tab, TemplateFilter filter)
        {
            var model = await BuildAsync(tab, filter);
            return model == null ? Forbid() : PartialView("_List", model);
        }

        private async Task<CurriculumPageModel?> BuildAsync(string? tab, TemplateFilter filter)
        {
            var p = Templates.Permissions;
            if (!p.CanView) return null;
            var selection = await _selection.ResolveAsync();
            var year = selection.Selected == null ? null
                : await _db.SchoolYears.AsNoTracking().Where(y => y.Id == selection.Selected.Id).Select(y => new { y.Name, y.StartDate }).FirstOrDefaultAsync();
            var model = new CurriculumPageModel
            {
                Tab = CurriculumTabs.Normalize(tab, false), Filter = filter, Permissions = p, Selection = selection, SelectedYearName = year?.Name
            };
            model.List = await Templates.ListAsync(model.Scope, filter, year?.StartDate.Year);
            return model;
        }

        // ---- Take over a global template (dialog in four steps) ----

        private const string TakeoverForm = Views + "Forms/_Takeover.cshtml";

        [HttpGet]
        public async Task<IActionResult> Takeover(int id)
        {
            var model = new TakeoverFormModel { Input = new TakeoverInput { TemplateId = id, Step = 1 } };
            var preview = await _takeover.PreviewAsync(model.Input);
            if (!preview.Succeeded) return FatalResult(preview) ?? NotFound();
            model.Preview = preview.Value;
            return ModalForm(TakeoverForm, model);
        }

        [HttpPost]
        public async Task<IActionResult> Takeover(TakeoverFormModel model)
        {
            var input = model.Input;
            ModelState.Clear();
            if (input.Action == "save")
            {
                var saved = await _takeover.ConfirmAsync(input);
                if (saved.Succeeded) return ModalSuccess(DetailsUrl(saved.Value), "The template was taken over as a draft of the institution.");
                var fatal = FatalResult(saved);
                if (fatal != null) return fatal;
                AddError(saved, "Input");
                input.Step = 4;
            }
            var preview = await _takeover.PreviewAsync(input);
            if (!preview.Succeeded) return FatalResult(preview) ?? NotFound();
            var p = preview.Value!;
            switch (input.Action)
            {
                case "next" when input.Step == 2 && p.SelectedGrades.Count == 0:
                    ModelState.AddModelError("Input.Grades", L[CurriculumMessages.NoGrades].Value);
                    break;
                case "next" when input.Step == 3 && p.Unresolved > 0:
                    ModelState.AddModelError(string.Empty, Format(new ServiceMessage(CurriculumMessages.UnresolvedMappings,
                        string.Join(", ", p.Rows.Where(r => r.Required && !r.IsResolved).Select(r => r.StandardName)))));
                    break;
                case "next":
                    input.Step = Math.Min(4, input.Step + 1);
                    break;
                case "back":
                    input.Step = Math.Max(1, input.Step - 1);
                    break;
            }
            // A different version chosen in step 1: its grades and lines start again from all grades.
            if (input.Action == "version")
            {
                input.GradesChosen = false;
                input.Grades.Clear();
                input.Step = 1;
                preview = await _takeover.PreviewAsync(input);
                if (!preview.Succeeded) return FatalResult(preview) ?? NotFound();
                p = preview.Value!;
            }
            model.Preview = p;
            return ModalForm(TakeoverForm, model);
        }

        // ---- Associations with the standard nomenclature ----

        [HttpGet]
        public async Task<IActionResult> Mappings(StandardKind kind = StandardKind.Subject)
        {
            var page = await _mappings.GetAsync(kind);
            if (!page.Succeeded) return FatalResult(page) ?? NotFound();
            return ModalForm(Views + "Forms/_Mappings.cshtml", new MappingsFormModel
            {
                Page = page.Value!,
                Input = new MappingsInput { Kind = kind, Rows = page.Value!.Rows.Select(r => new MappingRowInput { LocalId = r.LocalId, StandardId = r.StandardId }).ToList() }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Mappings(MappingsFormModel model)
        {
            var result = await _mappings.SaveAsync(model.Input);
            if (result.Succeeded) return ModalEvent(ChangedEvent, "The associations were saved.", ListUrl(CurriculumTabs.Institution));
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, "Input");
            var page = await _mappings.GetAsync(model.Input.Kind);
            if (!page.Succeeded) return FatalResult(page) ?? NotFound();
            model.Page = page.Value!;
            return ModalForm(Views + "Forms/_Mappings.cshtml", model);
        }
    }

    /// <summary>Administration › Global framework plans: global templates, standard nomenclature, components and areas.</summary>
    [Authorize(Policy = InstitutionPolicies.PlatformAdmin)]
    [AutoValidateAntiforgeryToken]
    public class GlobalCurriculumController : CurriculumTemplatesControllerBase
    {
        private readonly IStandardNomenclatureService _standards;
        private readonly ICurriculumTemplateSeedService _seed;

        public GlobalCurriculumController(ICurriculumTemplateService templates, ICurriculumEditorService editor, ICurriculumValidationService validation,
            IStandardNomenclatureService standards, ICurriculumTemplateSeedService seed) : base(templates, editor, validation)
        {
            _standards = standards;
            _seed = seed;
        }

        protected override bool IsAdmin => true;

        protected override string ListUrl(string? tab = null) => Url.Action("Index", new { tab })!;

        public async Task<IActionResult> Index(string? tab, TemplateFilter filter, StandardKind kind = StandardKind.Subject) =>
            View("~/Views/Curriculum/Index.cshtml", await BuildAsync(tab, filter, kind));

        [HttpGet]
        public async Task<IActionResult> Content(string? tab, TemplateFilter filter, StandardKind kind = StandardKind.Subject) =>
            PartialView("~/Views/Curriculum/_List.cshtml", await BuildAsync(tab, filter, kind));

        private async Task<CurriculumPageModel> BuildAsync(string? tab, TemplateFilter filter, StandardKind kind)
        {
            var model = new CurriculumPageModel
            {
                IsAdmin = true, Tab = CurriculumTabs.Normalize(tab, true), Filter = filter, Permissions = Templates.Permissions,
                Kind = Enum.IsDefined(kind) ? kind : StandardKind.Subject
            };
            switch (model.Tab)
            {
                case CurriculumTabs.Standard:
                    model.Standards = await _standards.ListAsync(model.Kind);
                    break;
                case CurriculumTabs.Components:
                case CurriculumTabs.Areas:
                    model.Entries = await _standards.ListEntriesAsync(model.Tab == CurriculumTabs.Components);
                    break;
                default:
                    model.List = await Templates.ListAsync(TemplateScope.Global, filter);
                    break;
            }
            return model;
        }

        [HttpPost]
        public async Task<IActionResult> SetOfficial(int id, bool official) =>
            LiveResult(await Templates.SetOfficialAsync(id, official), ChangedEvent,
                official ? "The template was marked as official." : "The template is no longer marked as official.", DetailsUrl(id));

        // ---- Predefined framework plans (OMEC 4350/2025…) ----

        /// <summary>The synchronization dialog: a dry analysis of the files, nothing is written.</summary>
        [HttpGet]
        public async Task<IActionResult> Sync()
        {
            var result = await _seed.OverviewAsync();
            if (!result.Succeeded) return FatalResult(result) ?? NotFound();
            SeedSyncRow Row(SeedEntry e) => new(e, CurriculumLabels.SeedStatus(e.Status), Format(CurriculumLabels.SeedAction(e.Action, e.CatalogVersion)),
                SeedLines(e.Messages.Concat(e.Warnings.Where(w => w.Key == CurriculumSeedMessages.SubjectWillBeAdded))),
                e.Warnings.Where(w => w.Key != CurriculumSeedMessages.SubjectWillBeAdded).Select(Format).ToList(),
                e.TemplateId == null ? null : DetailsUrl(e.TemplateId.Value));
            var model = new SeedSyncModel
            {
                Families = result.Value!.Families.Select(f => new SeedSyncFamily(f, f.Entries.Select(Row).ToList())).ToList(),
                Orphans = result.Value.Orphans.Select(o => new SeedSyncOrphan(o, DetailsUrl(o.TemplateId))).ToList()
            };
            return ModalForm(Views + "Forms/_Sync.cshtml", model);
        }

        /// <summary>The messages of a plan, the standard subjects added to the nomenclature merged into one line.</summary>
        private List<string> SeedLines(IEnumerable<ServiceMessage> messages)
        {
            var list = messages.ToList();
            var lines = new List<string>();
            foreach (var (key, merged) in new[] { (CurriculumSeedMessages.SubjectWillBeAdded, "Standard subjects that will be added to the nomenclature: {0}."),
                                                  (CurriculumSeedMessages.SubjectAdded, "Standard subjects added to the nomenclature: {0}.") })
            {
                var subjects = list.Where(m => m.Key == key).Select(m => $"{m.Args[0]} ({m.Args[1]})").ToList();
                if (subjects.Count > 0) lines.Add(Format(new ServiceMessage(merged, string.Join(", ", subjects))));
            }
            return list.Where(m => m.Key != CurriculumSeedMessages.SubjectWillBeAdded && m.Key != CurriculumSeedMessages.SubjectAdded).Select(Format).Concat(lines).ToList();
        }

        /// <summary>Applies one predefined plan (the dialog posts them one by one, to show the progress).</summary>
        [HttpPost]
        public async Task<IActionResult> SyncApply(string code)
        {
            var result = await _seed.ApplyAsync(code ?? "");
            if (!result.Succeeded)
            {
                if (result.ErrorKind == ServiceErrorKind.Forbidden) return Forbid();
                Response.StatusCode = StatusCodes.Status409Conflict;
                return Json(new { error = Message(result) });
            }
            var r = result.Value!;
            var e = r.Entry;
            var kind = r.Applied
                ? e.Action switch { SeedAction.Create => "inserted", SeedAction.CreateVersion => "version", _ => "updated" }
                : e.Status is SeedStatus.Invalid or SeedStatus.Incomplete ? "error" : "ignored";
            var warnings = e.Warnings.Where(w => w.Key != CurriculumSeedMessages.SubjectWillBeAdded).Select(Format).ToList();
            return Json(new
            {
                code = e.Code, applied = r.Applied, kind, version = r.Version,
                status = r.Applied ? L["Applied"].Value : L[CurriculumLabels.SeedStatus(e.Status)].Value,
                result = r.Applied ? Format(r.Messages[0]) : L["No action"].Value,
                messages = SeedLines(r.Messages), warnings, addedSubjects = r.AddedSubjects.Count,
                url = r.TemplateId == null ? null : DetailsUrl(r.TemplateId.Value)
            });
        }

        /// <summary>Confirms (or withdraws the confirmation) that the content of an imported draft was checked against the official document.</summary>
        [HttpPost]
        public async Task<IActionResult> ConfirmContent(int id, bool confirmed) =>
            LiveResult(await _seed.ConfirmContentAsync(id, confirmed), ChangedEvent,
                confirmed ? "The content was confirmed." : "The confirmation of the content was withdrawn.", DetailsUrl(id));

        /// <summary>Marks a reviewed global draft as official and publishes it, in one step.</summary>
        [HttpPost]
        public async Task<IActionResult> PublishOfficial(int id) =>
            LiveResult(await Templates.PublishAsync(id, markOfficial: true), ChangedEvent, "The template was marked as official and published.", DetailsUrl(id));

        // ---- Standard nomenclature ----

        private const string StandardForm = Views + "Forms/_Standard.cshtml";

        [HttpGet]
        public async Task<IActionResult> Standard(int? id, StandardKind kind = StandardKind.Subject)
        {
            var model = new StandardFormModel { Id = id, Input = new StandardItemInput { Kind = kind } };
            if (id != null)
            {
                var item = await _standards.GetAsync(id.Value);
                if (item == null) return NotFound();
                model.Input = new StandardItemInput
                {
                    Kind = item.Kind, Code = item.Code, Name = item.Name, ShortName = item.ShortName, Description = item.Description,
                    ParentId = item.ParentId, GradeFrom = item.GradeFrom, GradeTo = item.GradeTo, DisplayOrder = item.DisplayOrder,
                    RowVersion = Convert.ToBase64String(item.RowVersion)
                };
            }
            model.Parents = await _standards.ParentsAsync(model.Input.Kind);
            return ModalForm(StandardForm, model);
        }

        [HttpPost]
        public async Task<IActionResult> Standard(int? id, StandardFormModel model)
        {
            model.Id = id;
            var result = await _standards.SaveAsync(id, model.Input);
            if (result.Succeeded) return ModalEvent(ChangedEvent, "The element was saved.", Url.Action("Index", new { tab = CurriculumTabs.Standard, kind = model.Input.Kind })!);
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, "Input");
            model.Parents = await _standards.ParentsAsync(model.Input.Kind);
            return ModalForm(StandardForm, model);
        }

        [HttpPost]
        public async Task<IActionResult> StandardActive(int id, bool active, StandardKind kind) =>
            LiveResult(await _standards.SetActiveAsync(id, active), ChangedEvent, active ? "The element was activated." : "The element was deactivated.",
                Url.Action("Index", new { tab = CurriculumTabs.Standard, kind })!);

        // ---- Curricular components and areas ----

        private const string EntryForm = Views + "Forms/_Entry.cshtml";

        [HttpGet]
        public async Task<IActionResult> Entry(bool components, int? id)
        {
            var model = new EntryFormModel { Id = id, Components = components };
            if (id != null)
            {
                var entry = await _standards.GetEntryAsync(components, id.Value);
                if (entry == null) return NotFound();
                model.Input = new CatalogEntryInput
                {
                    Code = entry.Code, Name = entry.Name, Description = entry.Description, DisplayOrder = entry.DisplayOrder,
                    RowVersion = Convert.ToBase64String(entry.RowVersion)
                };
            }
            return ModalForm(EntryForm, model);
        }

        [HttpPost]
        public async Task<IActionResult> Entry(bool components, int? id, EntryFormModel model)
        {
            model.Id = id;
            model.Components = components;
            var result = await _standards.SaveEntryAsync(components, id, model.Input);
            if (result.Succeeded)
                return ModalEvent(ChangedEvent, "The element was saved.", Url.Action("Index", new { tab = components ? CurriculumTabs.Components : CurriculumTabs.Areas })!);
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, "Input");
            return ModalForm(EntryForm, model);
        }

        [HttpPost]
        public async Task<IActionResult> EntryActive(bool components, int id, bool active) =>
            LiveResult(await _standards.SetEntryActiveAsync(components, id, active), ChangedEvent,
                active ? "The element was activated." : "The element was deactivated.",
                Url.Action("Index", new { tab = components ? CurriculumTabs.Components : CurriculumTabs.Areas })!);
    }
}
