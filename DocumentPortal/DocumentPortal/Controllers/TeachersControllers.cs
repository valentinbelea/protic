using System;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Services;
using DocumentPortal.Services.SchoolYears;
using DocumentPortal.Services.Teachers;
using DocumentPortal.ViewModels.Subjects;
using DocumentPortal.ViewModels.Teachers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Controllers
{
    /// <summary>
    /// Timetable › Configuration › Teachers: tabs Teachers (default), Subjects taught, Teaching norms, for the school
    /// year chosen in the timetable area. The tab content is also served alone (Content) and refreshed after every change.
    /// </summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class TeachersController : AppControllerBase
    {
        public const string ChangedEvent = InfrastructureController.ChangedEvent;
        private const string Form = "~/Views/Teachers/Forms/_TeacherForm.cshtml";

        private readonly ITeacherService _teachers;
        private readonly ITeacherSubjectsService _matrix;
        private readonly ITeacherNormService _norms;
        private readonly ISchoolYearSelection _selection;
        private readonly Data.ApplicationDbContext _db;

        public TeachersController(ITeacherService teachers, ITeacherSubjectsService matrix, ITeacherNormService norms,
            ISchoolYearSelection selection, Data.ApplicationDbContext db)
        {
            _teachers = teachers;
            _matrix = matrix;
            _norms = norms;
            _selection = selection;
            _db = db;
        }

        public async Task<IActionResult> Index(string? tab, TeacherFilter filter, int? year)
        {
            var model = await BuildAsync(tab, filter, year);
            return model == null ? Forbid() : View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Content(string? tab, TeacherFilter filter, int? year)
        {
            var model = await BuildAsync(tab, filter, year);
            return model == null ? Forbid() : PartialView("_TabContent", model);
        }

        internal static string PageUrl(IUrlHelper url, string tab, int? year) => url.Action("Index", "Teachers", new { tab, year })!;

        private async Task<TeacherPageModel?> BuildAsync(string? tab, TeacherFilter filter, int? year)
        {
            var p = _teachers.Permissions;
            if (!p.CanView) return null;
            var selection = await _selection.ResolveAsync(year);
            var model = new TeacherPageModel
            {
                Tab = TeacherTabs.Normalize(tab), Permissions = p, Filter = filter, Selection = selection,
                Year = await _teachers.GetYearAsync(selection.Selected?.Id)
            };
            switch (model.Tab)
            {
                case TeacherTabs.Subjects:
                    model.Matrix = (await _matrix.GetMatrixAsync()).Value;
                    break;
                case TeacherTabs.Norms:
                    if (model.Year != null)
                    {
                        var grid = await _norms.GetGridAsync(model.Year.Id);
                        model.Norms = grid.Value;
                        model.NormsUnavailable = !grid.Succeeded;
                    }
                    break;
                default:
                    model.Teachers = (await _teachers.ListAsync(filter, model.Year?.Id)).Value;
                    model.Subjects = await _db.Subjects.AsNoTracking().OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name).ToListAsync();
                    break;
            }
            return model;
        }

        // ---- Dialog: general data, subjects, norm of the year ----

        private IActionResult Changed(string messageKey, int? year) => ModalEvent(ChangedEvent, messageKey, PageUrl(Url, TeacherTabs.Teachers, year));

        private async Task<TeacherFormModel> FillAsync(TeacherFormModel model)
        {
            model.Year = await _teachers.GetYearAsync(model.YearId);
            model.Subjects = await _db.Subjects.AsNoTracking().OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name).ToListAsync();
            model.CanLinkAccounts = _teachers.Permissions.CanLinkAccounts;
            if (model.CanLinkAccounts) model.Users = (await _teachers.ListLinkableUsersAsync()).Value ?? Array.Empty<LinkableUser>();
            if (model.Id != null)
            {
                var details = (await _teachers.GetAsync(model.Id.Value, model.YearId)).Value;
                model.IdentityLocked = details is { IsShared: true } && !_teachers.Permissions.CanEditShared;
                model.Username = details?.Username;
            }
            return model;
        }

        private async Task<int?> YearAsync(int? year) => (await _selection.ResolveAsync(year)).Selected?.Id;

        [HttpGet]
        public async Task<IActionResult> Create(int? year)
        {
            if (!_teachers.Permissions.CanManage) return Forbid();
            var model = await FillAsync(new TeacherFormModel { YearId = await YearAsync(year) });
            model.Input.Color = await _teachers.SuggestColorAsync();
            return ModalForm(Form, model);
        }

        [HttpPost]
        public async Task<IActionResult> Create(TeacherFormModel model)
        {
            model.Id = null;
            if (!_teachers.Permissions.CanLinkAccounts) model.Input.UserId = null;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _teachers.CreateAsync(model.Input, model.YearId);
            if (!result.Succeeded) return await FormErrorAsync(result, model);
            return Changed(result.Value!.IdentityKept
                ? "The teacher was added. The account already had a teacher identity used by other institutions; its common data was kept."
                : result.Value.ReusedIdentity ? "The teacher was added with the existing identity of the account." : "The teacher was added.", model.YearId);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id, int? year, string? section)
        {
            if (!_teachers.Permissions.CanManage) return Forbid();
            var yearId = await YearAsync(year);
            var details = await _teachers.GetAsync(id, yearId);
            if (!details.Succeeded) return FatalResult(details) ?? NotFound();
            var d = details.Value!;
            var primary = d.Subjects.FirstOrDefault(s => s.IsPrimary && s.IsActive);
            var model = new TeacherFormModel
            {
                Id = id, YearId = yearId, Section = section, RowVersion = Convert.ToBase64String(d.Membership.RowVersion),
                Input = new TeacherInput
                {
                    LastName = d.Teacher.LastName, FirstName = d.Teacher.FirstName, Title = d.Teacher.Title, Email = d.Teacher.Email,
                    Phone = d.Teacher.Phone, UserId = d.Teacher.UserId, ShortCode = d.Membership.ShortCode, DisplayName = d.Membership.DisplayName,
                    Color = d.Membership.Color, Notes = d.Membership.Notes,
                    SubjectIds = d.Subjects.Where(s => s.IsActive).Select(s => s.SubjectId).ToList(), PrimarySubjectId = primary?.SubjectId,
                    Year = TeacherYearRules.ToInput(d.Setting)
                }
            };
            return ModalForm(Form, await FillAsync(model));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, TeacherFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _teachers.UpdateAsync(id, model.Input, model.YearId, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return await FormErrorAsync(result, model);
            return Changed("The teacher was saved.", model.YearId);
        }

        private async Task<IActionResult> FormErrorAsync(ServiceResult result, TeacherFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(TeacherFormModel.Input));
            // The dialog reopens on the tab of the error.
            model.Section = result.Field switch
            {
                null => model.Section,
                "SubjectIds" => "subjects",
                _ when result.Field.StartsWith("Year.") => "norm",
                _ => "general"
            };
            return ModalForm(Form, await FillAsync(model));
        }

        /// <summary>Code and compact name proposed from the names (JSON).</summary>
        [HttpGet]
        public async Task<IActionResult> Suggest(string? lastName, string? firstName, int? id)
        {
            if (!_teachers.Permissions.CanManage) return Forbid();
            var (code, displayName) = await _teachers.SuggestAsync(lastName, firstName, id);
            return Json(new { code, displayName });
        }

        /// <summary>Data proposed when a user account is chosen (JSON, InstitutionAdmin only).</summary>
        [HttpGet]
        public async Task<IActionResult> UserInfo(int userId)
        {
            var result = await _teachers.GetUserPrefillAsync(userId);
            if (!result.Succeeded) return result.ErrorKind == ServiceErrorKind.Forbidden ? Forbid() : NotFound();
            var u = result.Value!;
            return Json(new
            {
                u.LastName, u.FirstName, u.Title, u.Email, u.Phone, u.HasIdentity, u.IdentityShared, u.AlreadyInInstitution,
                message = u.AlreadyInInstitution ? L["This account is already associated with a teacher of the institution."].Value
                    : u.IdentityShared ? L["The account already has a teacher identity used by other institutions: it is reused and its common data is kept."].Value
                    : u.HasIdentity ? L["The account already has a teacher identity: it is reused."].Value : null
            });
        }

        [HttpPost]
        public async Task<IActionResult> Activate(int id, int? year) => Live(await _teachers.SetActiveAsync(id, true), "The teacher was activated in the institution.", year);

        [HttpPost]
        public async Task<IActionResult> Deactivate(int id, int? year) => Live(await _teachers.SetActiveAsync(id, false), "The teacher was deactivated in the institution.", year);

        [HttpPost]
        public async Task<IActionResult> Remove(int id, int? year) => Live(await _teachers.RemoveAsync(id), "The teacher was removed from the institution.", year);

        private IActionResult Live(ServiceResult result, string messageKey, int? year) =>
            LiveResult(result, ChangedEvent, messageKey, PageUrl(Url, TeacherTabs.Teachers, year));
    }

    /// <summary>Teacher × subject matrix (JSON save).</summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class TeacherSubjectsController : AppControllerBase
    {
        private readonly ITeacherSubjectsService _matrix;

        public TeacherSubjectsController(ITeacherSubjectsService matrix) => _matrix = matrix;

        [HttpPost]
        public async Task<IActionResult> Save([FromBody] TeacherSubjectsSaveInput input)
        {
            var result = await _matrix.SaveAsync(input ?? new TeacherSubjectsSaveInput());
            if (result.Succeeded) return Json(new { message = L["The subjects of the teachers were saved."].Value });
            if (result.Result.ErrorKind == ServiceErrorKind.Forbidden) return Forbid();
            Response.StatusCode = StatusCodes.Status409Conflict;
            return Json(new
            {
                error = L[result.Result.MessageKey ?? "The operation failed."].Value,
                rows = result.RowErrors.ToDictionary(e => e.Key, e => L[e.Value].Value)
            });
        }
    }

    /// <summary>Teaching norms grid (JSON save) and the copy from another school year.</summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class TeacherNormsController : AppControllerBase
    {
        private const string CopyForm = "~/Views/Teachers/Forms/_CopyNorms.cshtml";
        private readonly ITeacherNormService _norms;

        public TeacherNormsController(ITeacherNormService norms) => _norms = norms;

        [HttpPost]
        public async Task<IActionResult> Save([FromBody] TeacherNormsSaveInput input)
        {
            var result = await _norms.SaveGridAsync(input ?? new TeacherNormsSaveInput());
            if (result.Succeeded) return Json(new { message = L["The teaching norms were saved."].Value });
            if (result.Result.ErrorKind == ServiceErrorKind.Forbidden) return Forbid();
            if (result.Result.ErrorKind == ServiceErrorKind.NotFound && result.RowErrors.Count == 0) return NotFound();
            Response.StatusCode = StatusCodes.Status409Conflict;
            return Json(new
            {
                error = L[result.Result.MessageKey ?? "The operation failed."].Value,
                rows = result.RowErrors.ToDictionary(e => e.Key, e => e.Value.ToDictionary(f => f.Key, f => L[f.Value].Value))
            });
        }

        [HttpGet]
        public async Task<IActionResult> Copy(int year, int? source)
        {
            var preview = await _norms.PreviewCopyAsync(year, source);
            if (!preview.Succeeded) return FatalResult(preview) ?? NotFound();
            var model = new TeacherCopyFormModel { YearId = year, Preview = preview.Value };
            model.Input.SourceYearId = preview.Value!.Source?.Id ?? 0;
            // Proposed: the teachers without settings in the target year.
            model.Input.Selected = preview.Value.Rows.Where(r => r.State == CopyState.New && r.Problem == null).Select(r => r.TeacherInstitutionId).ToList();
            return ModalForm(CopyForm, model);
        }

        [HttpPost]
        public async Task<IActionResult> Copy(TeacherCopyFormModel model)
        {
            var result = await _norms.ApplyCopyAsync(model.YearId, model.Input);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, nameof(TeacherCopyFormModel.Input));
                model.Preview = (await _norms.PreviewCopyAsync(model.YearId, model.Input.SourceYearId)).Value;
                return ModalForm(CopyForm, model);
            }
            var o = result.Value!;
            var message = string.Format(L["Settings copied: {0} created, {1} overwritten, {2} left unchanged, {3} not valid for the target year."].Value,
                o.Created, o.Overwritten, o.Skipped, o.Invalid);
            if (IsAjax) return Json(new { @event = TeachersController.ChangedEvent, message });
            TempData[SuccessKey] = message;
            return Redirect(TeachersController.PageUrl(Url, TeacherTabs.Norms, model.YearId));
        }
    }
}
