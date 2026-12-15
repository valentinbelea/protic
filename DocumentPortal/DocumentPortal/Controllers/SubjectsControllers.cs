using System;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Services;
using DocumentPortal.Services.Infrastructure;
using DocumentPortal.Services.Subjects;
using DocumentPortal.ViewModels.Subjects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>
    /// Timetable › Configuration › Subjects: tabs Subjects (default), Activity types, Room compatibility. Independent
    /// of the school year. The tab content is also served alone (Content) and refreshed after every change.
    /// </summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class SubjectsController : AppControllerBase
    {
        public const string ChangedEvent = InfrastructureController.ChangedEvent;
        private const string Form = "~/Views/Subjects/Forms/_SubjectForm.cshtml";

        private readonly ISubjectService _subjects;
        private readonly IActivityTypeService _activityTypes;
        private readonly IRoomTypeService _roomTypes;
        private readonly ISubjectCompatibilityService _compatibility;

        public SubjectsController(ISubjectService subjects, IActivityTypeService activityTypes, IRoomTypeService roomTypes,
            ISubjectCompatibilityService compatibility)
        {
            _subjects = subjects;
            _activityTypes = activityTypes;
            _roomTypes = roomTypes;
            _compatibility = compatibility;
        }

        public async Task<IActionResult> Index(string? tab, SubjectFilter filter)
        {
            var model = await BuildAsync(tab, filter);
            return model == null ? Forbid() : View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Content(string? tab, SubjectFilter filter)
        {
            var model = await BuildAsync(tab, filter);
            return model == null ? Forbid() : PartialView("_TabContent", model);
        }

        internal static string PageUrl(IUrlHelper url, string tab) => url.Action("Index", "Subjects", new { tab })!;

        private async Task<SubjectPageModel?> BuildAsync(string? tab, SubjectFilter filter)
        {
            if (!_subjects.Permissions.CanView) return null;
            var model = new SubjectPageModel { Tab = SubjectTabs.Normalize(tab), Permissions = _subjects.Permissions, Filter = filter };
            switch (model.Tab)
            {
                case SubjectTabs.Activities:
                    model.ActivityTypes = (await _activityTypes.ListAsync()).Value;
                    break;
                case SubjectTabs.Compatibility:
                    model.Matrix = (await _compatibility.GetMatrixAsync()).Value;
                    break;
                default:
                    model.Subjects = (await _subjects.ListAsync(filter)).Value;
                    model.ActivityTypes = (await _activityTypes.ListAsync()).Value;
                    model.RoomTypes = await _roomTypes.ListSelectableAsync();
                    break;
            }
            return model;
        }

        // ---- Subject dialogs ----

        private string SubjectsUrl => PageUrl(Url, SubjectTabs.Subjects);

        private IActionResult Changed(string messageKey) => ModalEvent(ChangedEvent, messageKey, SubjectsUrl);

        private async Task<SubjectFormModel> FillAsync(SubjectFormModel model)
        {
            model.ActivityTypes = await _activityTypes.ListVisibleAsync();
            if (model.SourceId != null) model.SourceName = (await _subjects.GetAsync(model.SourceId.Value)).Value?.Name;
            return model;
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            if (!_subjects.Permissions.CanManageSubjects) return Forbid();
            var model = await FillAsync(new SubjectFormModel());
            model.Input.Color = await _subjects.SuggestColorAsync();
            // Theory by default.
            var theory = model.ActivityTypes.FirstOrDefault(t => t.IsSystem && t.Code == ActivityType.Theory && t.IsActive);
            if (theory != null) model.Input.ActivityTypeIds.Add(theory.Id);
            return ModalForm(Form, model);
        }

        /// <summary>New subject with the activities and the room rules of another one (code and name are left empty).</summary>
        [HttpGet]
        public async Task<IActionResult> Duplicate(int id)
        {
            if (!_subjects.Permissions.CanManageSubjects) return Forbid();
            var source = await _subjects.GetAsync(id);
            if (!source.Succeeded) return FatalResult(source) ?? NotFound();
            var s = source.Value!;
            var model = await FillAsync(new SubjectFormModel
            {
                SourceId = id,
                Input = new SubjectInput
                {
                    Abbreviation = s.Abbreviation, Description = s.Description, DifficultyLevel = (int)s.DifficultyLevel,
                    Color = await _subjects.SuggestColorAsync(),
                    ActivityTypeIds = s.ActivityTypes.Select(a => a.ActivityTypeId).ToList()
                }
            });
            return ModalForm(Form, model);
        }

        [HttpPost]
        public async Task<IActionResult> Create(SubjectFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _subjects.CreateAsync(model.Input, model.SourceId);
            if (!result.Succeeded) return await FormErrorAsync(result, model);
            return Changed(model.SourceId == null ? "The subject was added." : "The subject was duplicated with its activities and room compatibilities.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_subjects.Permissions.CanManageSubjects) return Forbid();
            var subject = await _subjects.GetAsync(id);
            if (!subject.Succeeded) return FatalResult(subject) ?? NotFound();
            var s = subject.Value!;
            return ModalForm(Form, await FillAsync(new SubjectFormModel
            {
                Id = id,
                RowVersion = Convert.ToBase64String(s.RowVersion),
                Input = new SubjectInput
                {
                    Code = s.Code, Name = s.Name, Abbreviation = s.Abbreviation, Description = s.Description,
                    DifficultyLevel = (int)s.DifficultyLevel, Color = s.Color, DisplayOrder = s.DisplayOrder,
                    ActivityTypeIds = s.ActivityTypes.Select(a => a.ActivityTypeId).ToList()
                }
            }));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, SubjectFormModel model)
        {
            model.Id = id;
            model.SourceId = null;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _subjects.UpdateAsync(id, model.Input, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return await FormErrorAsync(result, model);
            return Changed("The subject was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id) => Live(await _subjects.ActivateAsync(id), "The subject was activated.");

        [HttpPost]
        public async Task<IActionResult> Deactivate(int id) => Live(await _subjects.DeactivateAsync(id), "The subject was deactivated.");

        [HttpPost]
        public async Task<IActionResult> Delete(int id) => Live(await _subjects.DeleteAsync(id), "The subject was deleted.");

        private IActionResult Live(ServiceResult result, string messageKey) => LiveResult(result, ChangedEvent, messageKey, SubjectsUrl);

        private async Task<IActionResult> FormErrorAsync(ServiceResult result, SubjectFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(SubjectFormModel.Input));
            return ModalForm(Form, await FillAsync(model));
        }
    }

    /// <summary>Own activity types of the institution (tab Activity types of the subjects page).</summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class ActivityTypesController : AppControllerBase
    {
        private const string Form = "~/Views/Subjects/Forms/_ActivityTypeForm.cshtml";
        private readonly IActivityTypeService _types;

        public ActivityTypesController(IActivityTypeService types) => _types = types;

        private string PageUrl => SubjectsController.PageUrl(Url, SubjectTabs.Activities);

        private IActionResult Live(ServiceResult result, string messageKey) =>
            LiveResult(result, SubjectsController.ChangedEvent, messageKey, PageUrl);

        [HttpGet]
        public IActionResult Create() => _types.Permissions.CanManageSubjects ? ModalForm(Form, new ActivityTypeFormModel()) : Forbid();

        [HttpPost]
        public async Task<IActionResult> Create(ActivityTypeFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(Form, model);
            var result = await _types.CreateAsync(model.Input);
            if (!result.Succeeded) return FormError(result, model);
            return ModalEvent(SubjectsController.ChangedEvent, "The activity type was added.", PageUrl);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_types.Permissions.CanManageSubjects) return Forbid();
            var type = await _types.GetAsync(id);
            if (!type.Succeeded) return FatalResult(type) ?? NotFound();
            var t = type.Value!;
            if (t.IsSystem) return Forbid();
            return ModalForm(Form, new ActivityTypeFormModel
            {
                Id = id, RowVersion = Convert.ToBase64String(t.RowVersion),
                Input = new ActivityTypeInput { Code = t.Code, Name = t.Name, Abbreviation = t.Abbreviation, Description = t.Description, DisplayOrder = t.DisplayOrder }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, ActivityTypeFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm(Form, model);
            var result = await _types.UpdateAsync(id, model.Input, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return FormError(result, model);
            return ModalEvent(SubjectsController.ChangedEvent, "The activity type was saved.", PageUrl);
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id) => Live(await _types.ActivateAsync(id), "The activity type was activated.");

        [HttpPost]
        public async Task<IActionResult> Deactivate(int id) => Live(await _types.DeactivateAsync(id), "The activity type was deactivated.");

        [HttpPost]
        public async Task<IActionResult> Delete(int id) => Live(await _types.DeleteAsync(id), "The activity type was deleted.");

        private IActionResult FormError(ServiceResult result, ActivityTypeFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(ActivityTypeFormModel.Input));
            return ModalForm(Form, model);
        }
    }

    /// <summary>System activity types, shared by every institution (platform administrator).</summary>
    [Authorize(Policy = InstitutionPolicies.PlatformAdmin)]
    [AutoValidateAntiforgeryToken]
    public class SystemActivityTypesController : AppControllerBase
    {
        private const string Form = "~/Views/Subjects/Forms/_ActivityTypeForm.cshtml";
        private readonly IActivityTypeService _types;

        public SystemActivityTypesController(IActivityTypeService types) => _types = types;

        private string IndexUrl => Url.Action(nameof(Index))!;

        public async Task<IActionResult> Index()
        {
            var list = await _types.ListSystemAsync();
            return list.Succeeded ? View(new SystemActivityTypesPageModel { Items = list.Value! }) : FatalResult(list) ?? Forbid();
        }

        [HttpGet]
        public IActionResult Create() => ModalForm(Form, new ActivityTypeFormModel { System = true });

        [HttpPost]
        public async Task<IActionResult> Create(ActivityTypeFormModel model)
        {
            model.System = true;
            if (!ModelState.IsValid) return ModalForm(Form, model);
            var result = await _types.CreateSystemAsync(model.Input);
            if (!result.Succeeded) return FormError(result, model);
            return ModalSuccess(IndexUrl, "The activity type was added.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var item = (await _types.ListSystemAsync()).Value?.FirstOrDefault(t => t.Id == id);
            if (item == null) return NotFound();
            return ModalForm(Form, new ActivityTypeFormModel
            {
                Id = id, System = true,
                Input = new ActivityTypeInput { Code = item.Code, Name = item.Name, Abbreviation = item.Abbreviation, Description = item.Description, DisplayOrder = item.DisplayOrder }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, ActivityTypeFormModel model)
        {
            model.Id = id;
            model.System = true;
            if (!ModelState.IsValid) return ModalForm(Form, model);
            var result = await _types.UpdateSystemAsync(id, model.Input, null);
            if (!result.Succeeded) return FormError(result, model);
            return ModalSuccess(IndexUrl, "The activity type was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> SetActive(int id, bool isActive)
        {
            var result = await _types.SetSystemActiveAsync(id, isActive);
            return result.Succeeded
                ? Success(IndexUrl, isActive ? "The activity type was activated." : "The activity type was deactivated.")
                : ActionFailure(result, IndexUrl);
        }

        private IActionResult FormError(ServiceResult result, ActivityTypeFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(ActivityTypeFormModel.Input));
            return ModalForm(Form, model);
        }
    }

    /// <summary>Room compatibility matrix (save) and the static room check.</summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class SubjectCompatibilityController : AppControllerBase
    {
        private const string CheckForm = "~/Views/Subjects/Forms/_RoomCheck.cshtml";
        private readonly ISubjectCompatibilityService _compatibility;
        private readonly IRoomCompatibilityService _rooms;
        private readonly ISubjectService _subjects;

        public SubjectCompatibilityController(ISubjectCompatibilityService compatibility, IRoomCompatibilityService rooms, ISubjectService subjects)
        {
            _compatibility = compatibility;
            _rooms = rooms;
            _subjects = subjects;
        }

        /// <summary>JSON post of the changed matrix rows (antiforgery token in the RequestVerificationToken header).</summary>
        [HttpPost]
        public async Task<IActionResult> Save([FromBody] CompatibilitySaveInput input)
        {
            var result = await _compatibility.SaveAsync(input ?? new CompatibilitySaveInput());
            if (result.Succeeded) return Json(new { message = L["The room compatibilities were saved."].Value });
            if (result.Result.ErrorKind == ServiceErrorKind.Forbidden) return Forbid();
            Response.StatusCode = StatusCodes.Status409Conflict;
            return Json(new
            {
                error = L[result.Result.MessageKey ?? "The operation failed."].Value,
                rows = result.RowErrors.ToDictionary(e => e.Key, e => L[e.Value].Value)
            });
        }

        [HttpGet]
        public async Task<IActionResult> Check(int? subjectId, int? activityTypeId)
        {
            if (!_subjects.Permissions.CanView) return Forbid();
            var model = new RoomCheckFormModel { Input = new RoomCheckInput { SubjectId = subjectId, ActivityTypeId = activityTypeId } };
            return ModalForm(CheckForm, await FillAsync(model));
        }

        [HttpPost]
        public async Task<IActionResult> Check(RoomCheckFormModel model)
        {
            await FillAsync(model);
            if (!ModelState.IsValid) return ModalForm(CheckForm, model);
            var result = await _rooms.CheckAsync(model.Input);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, nameof(RoomCheckFormModel.Input));
                return ModalForm(CheckForm, model);
            }
            model.Result = result.Value;
            return ModalForm(CheckForm, model);
        }

        private async Task<RoomCheckFormModel> FillAsync(RoomCheckFormModel model)
        {
            model.Subjects = (await _subjects.ListAsync(new SubjectFilter())).Value?.Items ?? Array.Empty<SubjectListItem>();
            return model;
        }
    }

    /// <summary>"Add predefined subjects": preview of the usual subjects, then a transactional import.</summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class SubjectCatalogController : AppControllerBase
    {
        private const string Form = "~/Views/Subjects/Forms/_Catalog.cshtml";
        private readonly ISubjectCatalogService _catalog;

        public SubjectCatalogController(ISubjectCatalogService catalog) => _catalog = catalog;

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var preview = await _catalog.PreviewAsync();
            if (!preview.Succeeded) return FatalResult(preview) ?? Forbid();
            var model = new CatalogFormModel { Items = preview.Value! };
            model.Input.Selected = model.Items.Where(i => !i.Exists).Select(i => i.Subject.Code).ToList();
            return ModalForm(Form, model);
        }

        [HttpPost]
        public async Task<IActionResult> Index(CatalogFormModel model)
        {
            var result = await _catalog.ApplyAsync(model.Input.Selected ?? new());
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result);
                model.Items = (await _catalog.PreviewAsync()).Value!;
                return ModalForm(Form, model);
            }
            var message = string.Format(L["{0} subjects were added; {1} already existed and were left unchanged."].Value,
                result.Value!.Created, result.Value.Skipped);
            if (IsAjax) return Json(new { @event = SubjectsController.ChangedEvent, message });
            TempData[SuccessKey] = message;
            return Redirect(SubjectsController.PageUrl(Url, SubjectTabs.Subjects));
        }
    }
}
