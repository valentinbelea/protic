using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Services;
using DocumentPortal.Services.Classes;
using DocumentPortal.Services.SchoolYears;
using DocumentPortal.ViewModels.Classes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>
    /// Timetable › Configuration › Classes and groups: tabs Classes (cards or table), Groups of students (sets and groups
    /// of a class) and Room assignment (home rooms), for the school year chosen in the timetable area.
    /// </summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class ClassesController : AppControllerBase
    {
        public const string ChangedEvent = InfrastructureController.ChangedEvent;
        private const string ClassForm = "~/Views/Classes/Forms/_ClassForm.cshtml";
        private const string GenerateForm = "~/Views/Classes/Forms/_Generate.cshtml";
        private const string PromoteForm = "~/Views/Classes/Forms/_Promote.cshtml";
        private const string SetForm = "~/Views/Classes/Forms/_GroupSetForm.cshtml";
        private const string GroupForm = "~/Views/Classes/Forms/_GroupForm.cshtml";
        private const string GenerateGroupsForm = "~/Views/Classes/Forms/_GenerateGroups.cshtml";

        private readonly IStudentClassService _classes;
        private readonly IStudentGroupService _groups;
        private readonly IClassRoomService _rooms;
        private readonly IClassPromotionService _promotion;
        private readonly ISchoolYearSelection _selection;

        public ClassesController(IStudentClassService classes, IStudentGroupService groups, IClassRoomService rooms,
            IClassPromotionService promotion, ISchoolYearSelection selection)
        {
            _classes = classes;
            _groups = groups;
            _rooms = rooms;
            _promotion = promotion;
            _selection = selection;
        }

        public async Task<IActionResult> Index(string? tab, int? year, int? cls, ClassFilter filter)
        {
            var model = await BuildAsync(tab, year, cls, filter);
            return model == null ? Forbid() : View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Content(string? tab, int? year, int? cls, ClassFilter filter)
        {
            var model = await BuildAsync(tab, year, cls, filter);
            return model == null ? Forbid() : PartialView("_TabContent", model);
        }

        internal static string PageUrl(IUrlHelper url, string tab, int? year, int? cls = null) => url.Action("Index", "Classes", new { tab, year, cls })!;

        private async Task<ClassPageModel?> BuildAsync(string? tab, int? year, int? cls, ClassFilter filter)
        {
            var p = _classes.Permissions;
            if (!p.CanView) return null;
            var selection = await _selection.ResolveAsync(year);
            var model = new ClassPageModel
            {
                Tab = ClassTabs.Normalize(tab), Permissions = p, Selection = selection, Filter = filter,
                Year = await _classes.GetYearAsync(selection.Selected?.Id)
            };
            if (model.Year == null) return model;
            var yearId = model.Year.Id;
            switch (model.Tab)
            {
                case ClassTabs.Groups:
                    model.List = (await _classes.ListAsync(yearId, new ClassFilter { Status = "all" })).Value;
                    var items = model.List?.Items ?? Array.Empty<ClassItem>();
                    model.SelectedClassId = items.Any(c => c.Id == cls) ? cls : items.FirstOrDefault(c => c.IsActive)?.Id ?? items.FirstOrDefault()?.Id;
                    if (model.SelectedClassId != null) model.Groups = (await _groups.GetClassAsync(model.SelectedClassId.Value)).Value;
                    break;
                case ClassTabs.Rooms:
                    model.Board = (await _rooms.GetBoardAsync(yearId)).Value;
                    break;
                default:
                    model.Lookups = await _classes.GetLookupsAsync(yearId);
                    model.List = (await _classes.ListAsync(yearId, filter)).Value;
                    break;
            }
            return model;
        }

        private IActionResult Changed(string message, string tab, int? year, int? cls = null)
        {
            if (IsAjax) return Json(new { @event = ChangedEvent, message });
            TempData[SuccessKey] = message;
            return Redirect(PageUrl(Url, tab, year, cls));
        }

        private IActionResult Live(ServiceResult result, string messageKey, string tab, int? year, int? cls = null) =>
            LiveResult(result, ChangedEvent, messageKey, PageUrl(Url, tab, year, cls));

        // ---- Class dialog ----

        private async Task<ClassFormModel> FillAsync(ClassFormModel model)
        {
            model.Year = await _classes.GetYearAsync(model.YearId);
            model.Lookups = await _classes.GetLookupsAsync(model.YearId, model.Id);
            if (model.Id != null) model.Current = (await _classes.GetAsync(model.Id.Value)).Value;
            // The track and the profile of the cascading selects follow from the specialization.
            var spec = model.Lookups.Specialization(model.Input.SpecializationId);
            if (spec != null)
            {
                model.Input.ProfileId = spec.ProfileId;
                model.Input.TrackId = spec.TrackId;
            }
            return model;
        }

        [HttpGet]
        public async Task<IActionResult> Create(int? year, int? level)
        {
            if (!_classes.Permissions.CanManage) return Forbid();
            var yearId = (await _selection.ResolveAsync(year)).Selected?.Id;
            if (yearId == null) return NotFound();
            var model = new ClassFormModel { YearId = yearId.Value };
            model.Input.GradeLevelId = level;
            model.Input.StudentCount = 25;
            if (level != null) model.Input.Suffix = await _classes.SuggestSuffixAsync(yearId.Value, level.Value);
            return ModalForm(ClassForm, await FillAsync(model));
        }

        [HttpGet]
        public async Task<IActionResult> SuggestSuffix(int year, int level) =>
            _classes.Permissions.CanView ? Json(new { suffix = await _classes.SuggestSuffixAsync(year, level) }) : Forbid();

        [HttpPost]
        public async Task<IActionResult> Create(ClassFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(ClassForm, await FillAsync(model));
            var result = await _classes.CreateAsync(model.YearId, model.Input);
            if (!result.Succeeded) return await ClassErrorAsync(result, model);
            return Changed(SaveMessage("The class was added.", result.Value!), ClassTabs.Classes, model.YearId);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id, string? section)
        {
            if (!_classes.Permissions.CanManage) return Forbid();
            var found = await _classes.GetAsync(id);
            if (!found.Succeeded) return FatalResult(found) ?? NotFound();
            var c = found.Value!;
            return ModalForm(ClassForm, await FillAsync(new ClassFormModel
            {
                Id = id, YearId = c.SchoolYearId, RowVersion = Convert.ToBase64String(c.RowVersion), Section = section,
                Input = new ClassInput
                {
                    GradeLevelId = c.GradeLevelId, Suffix = c.Suffix, StudentCount = c.StudentCount, Color = c.Color, IsActive = c.IsActive, Notes = c.Notes,
                    SpecializationId = c.SpecializationId, StudyRegimeId = c.StudyRegimeId, IntensiveSubjectId = c.IntensiveSubjectId,
                    TeachingLanguage = c.TeachingLanguage, ShiftId = c.IsShiftInherited ? null : c.ShiftId, HomeRoomId = c.HomeRoomId,
                    FormTeacherInstitutionId = c.FormTeacherInstitutionId
                }
            }));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, ClassFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm(ClassForm, await FillAsync(model));
            var result = await _classes.UpdateAsync(id, model.Input, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return await ClassErrorAsync(result, model);
            return Changed(SaveMessage("The class was saved.", result.Value!), ClassTabs.Classes, model.YearId);
        }

        /// <summary>Success message with the warnings of the save (double form teacher, sets to rebalance).</summary>
        private string SaveMessage(string key, ClassSaveOutcome outcome)
        {
            var parts = new List<string> { L[key].Value };
            if (outcome.FormTeacherElsewhere.Count > 0)
                parts.Add(Format(new ServiceMessage("The form teacher is also form teacher of {0}.", string.Join(", ", outcome.FormTeacherElsewhere))));
            if (outcome.AffectedSets.Count > 0)
                parts.Add(Format(new ServiceMessage("The number of students changed: rebalance the groups of {0} (tab Groups of students).",
                    string.Join(", ", outcome.AffectedSets.Select(s => s.SetName)))));
            return string.Join(" ", parts);
        }

        private async Task<IActionResult> ClassErrorAsync(ServiceResult result, ClassFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result);
            model.Section = result.Field switch
            {
                "Input.SpecializationId" or "Input.StudyRegimeId" or "Input.IntensiveSubjectId" or "Input.TeachingLanguage" => "structure",
                "Input.ShiftId" or "Input.HomeRoomId" or "Input.FormTeacherInstitutionId" => "organization",
                _ => model.Section
            };
            return ModalForm(ClassForm, await FillAsync(model));
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id, int? year) => Live(await _classes.SetActiveAsync(id, true), "The class was activated.", ClassTabs.Classes, year);

        [HttpPost]
        public async Task<IActionResult> Deactivate(int id, int? year) => Live(await _classes.SetActiveAsync(id, false), "The class was deactivated.", ClassTabs.Classes, year);

        [HttpPost]
        public async Task<IActionResult> Delete(int id, int? year) => Live(await _classes.DeleteAsync(id), "The class was deleted.", ClassTabs.Classes, year);

        // ---- Generate classes ----

        private async Task<GenerateFormModel> FillGenerateAsync(GenerateFormModel model)
        {
            model.Year = await _classes.GetYearAsync(model.YearId);
            model.Levels = (await _classes.GetGenerationLevelsAsync(model.YearId)).Value ?? Array.Empty<GenerationLevel>();
            model.Lookups = await _classes.GetLookupsAsync(model.YearId);
            return model;
        }

        [HttpGet]
        public async Task<IActionResult> Generate(int? year)
        {
            if (!_classes.Permissions.CanManage) return Forbid();
            var yearId = (await _selection.ResolveAsync(year)).Selected?.Id;
            if (yearId == null) return NotFound();
            var model = await FillGenerateAsync(new GenerateFormModel { YearId = yearId.Value });
            model.Input.Levels = model.Levels.Select(l => new GenerateLevelInput
            {
                GradeLevelId = l.Level.Id, DesiredTotal = l.Existing.Count, StudentCount = 25, ShiftId = l.Level.DefaultShiftId
            }).ToList();
            return ModalForm(GenerateForm, model);
        }

        [HttpPost]
        public async Task<IActionResult> Generate(GenerateFormModel model)
        {
            if (!_classes.Permissions.CanManage) return Forbid();
            await FillGenerateAsync(model);
            switch (model.Input.Step)
            {
                case "preview":
                {
                    var preview = await _classes.PreviewGenerationAsync(model.YearId, model.Input.Levels);
                    if (!preview.Succeeded)
                    {
                        model.Input.Step = null;
                        return GenerateError(preview, model);
                    }
                    model.Preview = preview.Value;
                    model.Input.Rows = preview.Value!.Rows.Select(r => r.Input).ToList();
                    ModelState.Clear();
                    return ModalForm(GenerateForm, model);
                }
                case "check":
                    model.Preview = (await _classes.CheckGenerationAsync(model.YearId, model.Input.Rows)).Value;
                    model.Input.Step = "preview";
                    ModelState.Clear();
                    return ModalForm(GenerateForm, model);
                case "save":
                {
                    var result = await _classes.GenerateAsync(model.YearId, model.Input.Rows);
                    if (result.Succeeded)
                        return Changed(Format(new ServiceMessage("{0} class(es) were added.", result.Value)), ClassTabs.Classes, model.YearId);
                    model.Preview = (await _classes.CheckGenerationAsync(model.YearId, model.Input.Rows)).Value;
                    model.Input.Step = "preview";
                    return GenerateError(result, model);
                }
                default:
                    model.Input.Step = null;
                    ModelState.Clear();
                    return ModalForm(GenerateForm, model);
            }
        }

        private IActionResult GenerateError(ServiceResult result, GenerateFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            ModelState.Clear();
            AddError(result);
            return ModalForm(GenerateForm, model);
        }

        // ---- Promotion from the previous year ----

        [HttpGet]
        public async Task<IActionResult> Promote(int year, int? source)
        {
            if (!_classes.Permissions.CanManage) return Forbid();
            var model = new PromotionFormModel { YearId = year };
            model.Input.SourceYearId = source;
            return await PromotePreviewAsync(model);
        }

        private async Task<IActionResult> PromotePreviewAsync(PromotionFormModel model, ServiceResult? error = null)
        {
            var preview = await _promotion.PreviewAsync(model.YearId, model.Input);
            if (!preview.Succeeded) return FatalResult(preview) ?? GenerateFailure(preview);
            model.Preview = preview.Value;
            model.Input.SourceYearId = preview.Value!.SourceYearId;
            model.Year = await _classes.GetYearAsync(model.YearId);
            model.Lookups = await _classes.GetLookupsAsync(model.YearId);
            ModelState.Clear();
            if (error != null) AddError(error);
            return ModalForm(PromoteForm, model);
        }

        private IActionResult GenerateFailure(ServiceResult result)
        {
            if (IsAjax)
            {
                Response.StatusCode = StatusCodes.Status409Conflict;
                return Json(new { error = Message(result) });
            }
            return ActionFailure(result, PageUrl(Url, ClassTabs.Classes, null));
        }

        [HttpPost]
        public async Task<IActionResult> Promote(PromotionFormModel model)
        {
            if (model.Input.Step != "save")
            {
                // A different source year: the rows of the previous one do not apply.
                if (model.Input.Step == "source") model.Input.Rows.Clear();
                return await PromotePreviewAsync(model);
            }
            var result = await _promotion.PromoteAsync(model.YearId, model.Input);
            if (result.Succeeded)
                return Changed(Format(new ServiceMessage("{0} class(es) were taken over from the previous year.", result.Value)), ClassTabs.Classes, model.YearId);
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            return await PromotePreviewAsync(model, result);
        }

        // ---- Groups: sets ----

        private async Task<GroupSetFormModel> FillSetAsync(GroupSetFormModel model)
        {
            var cls = (await _groups.GetClassAsync(model.ClassId)).Value;
            model.ClassName = cls?.ClassName;
            model.Activities = await _groups.GetSubjectActivitiesAsync();
            if (cls != null) model.Subjects = (await _classes.GetLookupsAsync(cls.YearId)).Subjects.Where(s => s.IsActive).ToList();
            return model;
        }

        [HttpGet]
        public async Task<IActionResult> CreateSet(int classId)
        {
            if (!_groups.Permissions.CanManage) return Forbid();
            var cls = await _groups.GetClassAsync(classId);
            if (!cls.Succeeded) return FatalResult(cls) ?? NotFound();
            return ModalForm(SetForm, await FillSetAsync(new GroupSetFormModel { ClassId = classId }));
        }

        [HttpPost]
        public async Task<IActionResult> CreateSet(GroupSetFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(SetForm, await FillSetAsync(model));
            var result = await _groups.CreateSetAsync(model.ClassId, model.Input);
            if (!result.Succeeded) return await SetErrorAsync(result, model);
            return await GroupsChangedAsync("The set of groups was added.", model.ClassId);
        }

        [HttpGet]
        public async Task<IActionResult> EditSet(int id)
        {
            if (!_groups.Permissions.CanManage) return Forbid();
            var set = await _groups.GetSetAsync(id);
            if (!set.Succeeded) return FatalResult(set) ?? NotFound();
            var s = set.Value!;
            return ModalForm(SetForm, await FillSetAsync(new GroupSetFormModel
            {
                Id = id, ClassId = s.ClassId, RowVersion = s.RowVersion,
                Input = new GroupSetInput { Name = s.Name, Description = s.Description, CoversWholeClass = s.CoversWholeClass, IsActive = s.IsActive, Subjects = s.Subjects.Select(x => x.Key).ToList() }
            }));
        }

        private async Task<int> ClassOfSetAsync(int setId) => (await _groups.GetSetAsync(setId)).Value?.ClassId ?? 0;

        [HttpPost]
        public async Task<IActionResult> EditSet(int id, GroupSetFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm(SetForm, await FillSetAsync(model));
            var result = await _groups.UpdateSetAsync(id, model.Input, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return await SetErrorAsync(result, model);
            return await GroupsChangedAsync("The set of groups was saved.", model.ClassId);
        }

        private async Task<IActionResult> SetErrorAsync(ServiceResult result, GroupSetFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result);
            return ModalForm(SetForm, await FillSetAsync(model));
        }

        private async Task<IActionResult> GroupsChangedAsync(string key, int classId)
        {
            var year = (await _groups.GetClassAsync(classId)).Value?.YearId;
            return Changed(L[key].Value, ClassTabs.Groups, year, classId);
        }

        [HttpPost]
        public async Task<IActionResult> DeleteSet(int id, int? year, int? cls) =>
            Live(await _groups.DeleteSetAsync(id), "The set of groups was deleted.", ClassTabs.Groups, year, cls);

        [HttpPost]
        public async Task<IActionResult> Rebalance(int id, int? year, int? cls) =>
            Live(await _groups.RebalanceAsync(id), "The groups were rebalanced to the number of students of the class.", ClassTabs.Groups, year, cls);

        // ---- Groups ----

        private async Task<GroupFormModel?> FillGroupAsync(GroupFormModel model)
        {
            var set = (await _groups.GetSetAsync(model.SetId)).Value;
            if (set == null) return null;
            var cls = (await _groups.GetClassAsync(set.ClassId)).Value!;
            model.SetName = set.Name;
            model.ClassName = cls.ClassName;
            model.ClassStudents = cls.StudentCount;
            model.OthersTotal = set.Groups.Where(g => g.IsActive && g.Id != model.Id).Sum(g => g.StudentCount);
            model.Subjects = (await _classes.GetLookupsAsync(cls.YearId)).Subjects.Where(s => s.IsActive || s.Id == model.Input.SubjectId).ToList();
            return model;
        }

        [HttpGet]
        public async Task<IActionResult> CreateGroup(int setId)
        {
            if (!_groups.Permissions.CanManage) return Forbid();
            var model = new GroupFormModel { SetId = setId };
            var set = (await _groups.GetSetAsync(setId)).Value;
            if (set == null) return NotFound();
            var n = set.Groups.Count + 1;
            model.Input = new GroupInput { Code = "G" + n, Name = L["Group"].Value + " " + n, StudentCount = 0, Color = Services.Subjects.SubjectService.Palette[(n - 1) % Services.Subjects.SubjectService.Palette.Count] };
            var filled = await FillGroupAsync(model);
            model.Input.StudentCount = Math.Max(0, filled!.ClassStudents - filled.OthersTotal);
            return ModalForm(GroupForm, filled);
        }

        [HttpPost]
        public async Task<IActionResult> CreateGroup(GroupFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return await GroupFormAsync(model);
            var result = await _groups.CreateGroupAsync(model.SetId, model.Input);
            if (!result.Succeeded) return await GroupErrorAsync(result, model);
            return await GroupsChangedAsync("The group was added.", await ClassOfSetAsync(model.SetId));
        }

        [HttpGet]
        public async Task<IActionResult> EditGroup(int id)
        {
            if (!_groups.Permissions.CanManage) return Forbid();
            var group = await _groups.GetGroupAsync(id);
            if (!group.Succeeded) return FatalResult(group) ?? NotFound();
            var g = group.Value!;
            return await GroupFormAsync(new GroupFormModel
            {
                Id = id, SetId = g.SetId, RowVersion = g.RowVersion,
                Input = new GroupInput { Code = g.Code, Name = g.Name, StudentCount = g.StudentCount, SubjectId = g.SubjectId, Color = g.Color, IsActive = g.IsActive }
            });
        }

        private async Task<IActionResult> GroupFormAsync(GroupFormModel model)
        {
            var filled = await FillGroupAsync(model);
            return filled == null ? NotFound() : ModalForm(GroupForm, filled);
        }

        [HttpPost]
        public async Task<IActionResult> EditGroup(int id, GroupFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return await GroupFormAsync(model);
            var result = await _groups.UpdateGroupAsync(id, model.Input, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return await GroupErrorAsync(result, model);
            return await GroupsChangedAsync("The group was saved.", await ClassOfSetAsync(model.SetId));
        }

        private async Task<IActionResult> GroupErrorAsync(ServiceResult result, GroupFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result);
            return await GroupFormAsync(model);
        }

        [HttpPost]
        public async Task<IActionResult> DeleteGroup(int id, int? year, int? cls) =>
            Live(await _groups.DeleteGroupAsync(id), "The group was deleted.", ClassTabs.Groups, year, cls);

        /// <summary>Counts of a set after dragging a separator or numeric editing (JSON).</summary>
        [HttpPost]
        public async Task<IActionResult> SaveCounts([FromBody] GroupCountsInput input)
        {
            var result = await _groups.SaveCountsAsync(input ?? new GroupCountsInput());
            return JsonResult(result, "The numbers of the groups were saved.");
        }

        private IActionResult JsonResult(ServiceResult result, string messageKey, object? extra = null)
        {
            if (result.Succeeded) return Json(new { message = L[messageKey].Value, extra });
            if (result.ErrorKind == ServiceErrorKind.Forbidden) return Forbid();
            if (result.ErrorKind == ServiceErrorKind.NotFound) return NotFound();
            Response.StatusCode = StatusCodes.Status409Conflict;
            return Json(new { error = Message(result) });
        }

        // ---- Generate groups ----

        private async Task<GenerateGroupsFormModel?> FillGenerateGroupsAsync(GenerateGroupsFormModel model)
        {
            var cls = (await _groups.GetClassAsync(model.ClassId)).Value;
            if (cls == null) return null;
            model.ClassName = cls.ClassName;
            model.ClassStudents = cls.StudentCount;
            model.ExistingSets = cls.Sets.Select(s => s.Name).ToList();
            model.Activities = await _groups.GetSubjectActivitiesAsync();
            var lookups = await _classes.GetLookupsAsync(cls.YearId);
            model.Subjects = lookups.Subjects.Where(s => s.IsActive).ToList();
            model.Rooms = lookups.Rooms.Where(r => r.IsActive).ToList();
            return model;
        }

        [HttpGet]
        public async Task<IActionResult> GenerateGroups(int classId)
        {
            if (!_groups.Permissions.CanManage) return Forbid();
            var model = await FillGenerateGroupsAsync(new GenerateGroupsFormModel { ClassId = classId });
            if (model == null) return NotFound();
            model.Input.Prefix = L["Group"].Value;
            return ModalForm(GenerateGroupsForm, model);
        }

        [HttpPost]
        public async Task<IActionResult> GenerateGroups(GenerateGroupsFormModel model)
        {
            if (!_groups.Permissions.CanManage) return Forbid();
            if (await FillGenerateGroupsAsync(model) == null) return NotFound();
            if (model.Input.Step == "save")
            {
                var result = await _groups.GenerateAsync(model.ClassId, model.Input);
                if (result.Succeeded) return await GroupsChangedAsync("The groups were generated.", model.ClassId);
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                model.Preview = new GroupGenerationPreview(model.ClassStudents, null, null,
                    model.ExistingSets.Contains(model.Input.SetName.Trim()), model.Input.Rows);
                model.Input.Step = "preview";
                ModelState.Clear();
                AddError(result);
                return ModalForm(GenerateGroupsForm, model);
            }
            if (model.Input.Step == "preview")
            {
                ModelState.Clear();
                var preview = await _groups.PreviewGenerationAsync(model.ClassId, model.Input);
                if (!preview.Succeeded)
                {
                    model.Input.Step = null;
                    AddError(preview);
                    return ModalForm(GenerateGroupsForm, model);
                }
                model.Preview = preview.Value;
                model.Input.Rows = preview.Value!.Rows.ToList();
                return ModalForm(GenerateGroupsForm, model);
            }
            model.Input.Step = null;
            ModelState.Clear();
            return ModalForm(GenerateGroupsForm, model);
        }

        // ---- Room assignment ----

        /// <summary>Home room of a class (drag and drop or the selector), JSON: message and the overlapping classes.</summary>
        [HttpPost]
        public async Task<IActionResult> AssignRoom([FromBody] RoomAssignInput input)
        {
            var result = await _rooms.AssignAsync(input ?? new RoomAssignInput());
            if (!result.Succeeded) return JsonResult(result, string.Empty);
            var message = input!.RoomId == null ? L["The home room was removed."].Value : L["The home room was assigned."].Value;
            if (result.Value!.Count > 0) message += " " + Format(new ServiceMessage(ClassRoomService.Overlaps, string.Join(", ", result.Value)));
            return Json(new { message });
        }

        /// <summary>The same without JavaScript (selector in a form).</summary>
        [HttpPost]
        public async Task<IActionResult> AssignRoomForm(RoomAssignInput input, int? year)
        {
            var result = await _rooms.AssignAsync(input);
            return LiveResult(result, ChangedEvent, input.RoomId == null ? "The home room was removed." : "The home room was assigned.",
                PageUrl(Url, ClassTabs.Rooms, year));
        }
    }
}
