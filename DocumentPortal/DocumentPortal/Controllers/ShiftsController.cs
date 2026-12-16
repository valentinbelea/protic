using System;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Services;
using DocumentPortal.Services.SchoolYears;
using DocumentPortal.Services.Shifts;
using DocumentPortal.ViewModels.Shifts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Controllers
{
    /// <summary>
    /// Timetable › Configuration › Shifts and time slots: tabs Shifts (cards), Time slot editor (timeline), Levels (default
    /// shift of every level), for the school year chosen in the timetable area. The tab content is also served alone (Content).
    /// </summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class ShiftsController : AppControllerBase
    {
        public const string ChangedEvent = InfrastructureController.ChangedEvent;
        private const string Form = "~/Views/Shifts/Forms/_ShiftForm.cshtml";
        private const string RegenerateForm = "~/Views/Shifts/Forms/_Regenerate.cshtml";
        private const string CopyForm = "~/Views/Shifts/Forms/_CopyShifts.cshtml";

        private readonly IShiftService _shifts;
        private readonly IShiftCopyService _copy;
        private readonly ISchoolYearSelection _selection;
        private readonly Data.ApplicationDbContext _db;

        public ShiftsController(IShiftService shifts, IShiftCopyService copy, ISchoolYearSelection selection, Data.ApplicationDbContext db)
        {
            _shifts = shifts;
            _copy = copy;
            _selection = selection;
            _db = db;
        }

        public async Task<IActionResult> Index(string? tab, int? year, int? shift)
        {
            var model = await BuildAsync(tab, year, shift);
            return model == null ? Forbid() : View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Content(string? tab, int? year, int? shift)
        {
            var model = await BuildAsync(tab, year, shift);
            return model == null ? Forbid() : PartialView("_TabContent", model);
        }

        internal static string PageUrl(IUrlHelper url, string tab, int? year) => url.Action("Index", "Shifts", new { tab, year })!;

        private async Task<ShiftPageModel?> BuildAsync(string? tab, int? year, int? shift)
        {
            var p = _shifts.Permissions;
            if (!p.CanView) return null;
            var selection = await _selection.ResolveAsync(year);
            var model = new ShiftPageModel
            {
                Tab = ShiftTabs.Normalize(tab), Permissions = p, Selection = selection,
                Year = await _shifts.GetYearAsync(selection.Selected?.Id), SelectedShiftId = shift
            };
            if (model.Year == null) return model;
            switch (model.Tab)
            {
                case ShiftTabs.Editor:
                    model.Shifts = await _db.Shifts.AsNoTracking().Where(s => s.SchoolYearId == model.Year.Id)
                        .Include(s => s.Breaks).Include(s => s.TimeSlots).AsSplitQuery().ToListAsync();
                    break;
                case ShiftTabs.Levels:
                    model.Matrix = (await _shifts.GetLevelMatrixAsync(model.Year.Id)).Value;
                    break;
                default:
                    model.Cards = (await _shifts.ListAsync(model.Year.Id)).Value ?? Array.Empty<ShiftCard>();
                    break;
            }
            return model;
        }

        // ---- Shift dialog ----

        private IActionResult Changed(string messageKey, int? year) => ModalEvent(ChangedEvent, messageKey, PageUrl(Url, ShiftTabs.Shifts, year));

        private async Task<ShiftFormModel> FillAsync(ShiftFormModel model)
        {
            model.Year = await _shifts.GetYearAsync(model.YearId);
            if (model.Id != null) model.Current = (await _shifts.GetAsync(model.Id.Value)).Value;
            if (model.SourceId != null)
            {
                model.Source = (await _shifts.GetAsync(model.SourceId.Value)).Value;
                model.SourceName = model.Source?.Name;
            }
            return model;
        }

        private static ShiftInput ToInput(Models.Shifts.Shift s) => new()
        {
            Code = s.Code, Name = s.Name, Color = s.Color, StartTime = s.StartTime, LessonDurationMinutes = s.LessonDurationMinutes,
            BreakDurationMinutes = s.BreakDurationMinutes, MaxLessonsPerDay = s.MaxLessonsPerDay, DisplayOrder = s.DisplayOrder, Notes = s.Notes,
            SpecialBreaks = s.Breaks.OrderBy(b => b.AfterLessonNo)
                .Select(b => new ShiftBreakInput { AfterLessonNo = b.AfterLessonNo, DurationMinutes = b.DurationMinutes, Name = b.Name }).ToList()
        };

        [HttpGet]
        public async Task<IActionResult> Create(int? year)
        {
            if (!_shifts.Permissions.CanManage) return Forbid();
            var yearId = (await _selection.ResolveAsync(year)).Selected?.Id;
            if (yearId == null) return NotFound();
            var model = await FillAsync(new ShiftFormModel { YearId = yearId.Value });
            model.Input.Color = await _shifts.SuggestColorAsync(yearId.Value);
            model.Input.SpecialBreaks.Add(new ShiftBreakInput { AfterLessonNo = 3, DurationMinutes = 20, Name = L["Long break"].Value });
            return ModalForm(Form, model);
        }

        /// <summary>New shift with the configuration, breaks, slots and custom days of another one (code and name left empty).</summary>
        [HttpGet]
        public async Task<IActionResult> Duplicate(int id)
        {
            if (!_shifts.Permissions.CanManage) return Forbid();
            var source = await _shifts.GetAsync(id);
            if (!source.Succeeded) return FatalResult(source) ?? NotFound();
            var input = ToInput(source.Value!);
            input.Code = string.Empty;
            input.Name = string.Empty;
            input.DisplayOrder = null;
            input.Color = await _shifts.SuggestColorAsync(source.Value!.SchoolYearId);
            return ModalForm(Form, await FillAsync(new ShiftFormModel { YearId = source.Value.SchoolYearId, SourceId = id, Input = input }));
        }

        [HttpPost]
        public async Task<IActionResult> Create(ShiftFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _shifts.CreateAsync(model.YearId, model.Input, model.SourceId);
            if (!result.Succeeded) return await FormErrorAsync(result, model);
            return Changed(model.SourceId == null ? "The shift was added and its time slots were generated." : "The shift was duplicated with its breaks, time slots and custom days.", model.YearId);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!_shifts.Permissions.CanManage) return Forbid();
            var shift = await _shifts.GetAsync(id);
            if (!shift.Succeeded) return FatalResult(shift) ?? NotFound();
            var s = shift.Value!;
            return ModalForm(Form, await FillAsync(new ShiftFormModel
            {
                Id = id, YearId = s.SchoolYearId, RowVersion = Convert.ToBase64String(s.RowVersion), Input = ToInput(s)
            }));
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, ShiftFormModel model)
        {
            model.Id = id;
            model.SourceId = null;
            if (!ModelState.IsValid) return ModalForm(Form, await FillAsync(model));
            var result = await _shifts.UpdateAsync(id, model.Input, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return await FormErrorAsync(result, model);
            return Changed("The shift was saved.", model.YearId);
        }

        private async Task<IActionResult> FormErrorAsync(ServiceResult result, ShiftFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(ShiftFormModel.Input));
            return ModalForm(Form, await FillAsync(model));
        }

        // ---- Regeneration ----

        [HttpGet]
        public async Task<IActionResult> Regenerate(int id, RegenerationMode mode = RegenerationMode.KeepManual, bool reset = false)
        {
            var preview = await _shifts.PreviewRegenerationAsync(id, mode);
            if (!preview.Succeeded) return FatalResult(preview) ?? NotFound();
            var shift = (await _shifts.GetAsync(id)).Value!;
            return ModalForm(RegenerateForm, new ShiftRegenerateFormModel
            {
                Id = id, Mode = mode, ResetCustomDays = reset, Preview = preview.Value, RowVersion = Convert.ToBase64String(shift.RowVersion)
            });
        }

        [HttpPost]
        public async Task<IActionResult> Regenerate(ShiftRegenerateFormModel model)
        {
            var result = await _shifts.RegenerateAsync(model.Id, model.Mode, model.ResetCustomDays, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (result.Succeeded)
            {
                var shift = (await _shifts.GetAsync(model.Id)).Value;
                return Changed("The time slots were regenerated.", shift?.SchoolYearId);
            }
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result);
            model.Preview = (await _shifts.PreviewRegenerationAsync(model.Id, model.Mode)).Value;
            return ModalForm(RegenerateForm, model);
        }

        // ---- Buttons ----

        [HttpPost]
        public async Task<IActionResult> Activate(int id, int? year) => Live(await _shifts.SetActiveAsync(id, true), "The shift was activated.", year);

        [HttpPost]
        public async Task<IActionResult> Deactivate(int id, int? year) => Live(await _shifts.SetActiveAsync(id, false), "The shift was deactivated.", year);

        [HttpPost]
        public async Task<IActionResult> Delete(int id, int? year) => Live(await _shifts.DeleteAsync(id), "The shift was deleted.", year);

        private IActionResult Live(ServiceResult result, string messageKey, int? year) =>
            LiveResult(result, ChangedEvent, messageKey, PageUrl(Url, ShiftTabs.Shifts, year));

        // ---- Editor and levels (JSON) ----

        [HttpPost]
        public async Task<IActionResult> SavePrograms([FromBody] ShiftProgramsSaveInput input)
        {
            var result = await _shifts.SaveProgramsAsync(input ?? new ShiftProgramsSaveInput());
            if (result.Succeeded) return Json(new { message = L["The time slots were saved."].Value });
            if (result.Result.ErrorKind == ServiceErrorKind.Forbidden) return Forbid();
            if (result.Result.ErrorKind == ServiceErrorKind.NotFound) return NotFound();
            Response.StatusCode = StatusCodes.Status409Conflict;
            return Json(new
            {
                error = Message(result.Result),
                problems = result.Problems.Select(p => new { shiftId = p.ShiftId, day = p.Day, lessonNo = p.LessonNo, message = Format(new ServiceMessage(p.MessageKey, p.Args)) })
            });
        }

        [HttpPost]
        public async Task<IActionResult> SaveLevels([FromBody] LevelShiftsSaveInput input)
        {
            var result = await _shifts.SaveLevelsAsync(input ?? new LevelShiftsSaveInput());
            if (result.Succeeded)
                return Json(new { message = result.Value > 0
                    ? string.Format(L["The default shifts of the levels were saved; {0} class(es) following the default shift were moved."].Value, result.Value)
                    : L["The default shifts of the levels were saved."].Value });
            if (result.ErrorKind == ServiceErrorKind.Forbidden) return Forbid();
            if (result.ErrorKind == ServiceErrorKind.NotFound) return NotFound();
            Response.StatusCode = StatusCodes.Status409Conflict;
            return Json(new { error = Message(result) });
        }

        // ---- Copy from another year ----

        [HttpGet]
        public async Task<IActionResult> Copy(int year, int? source)
        {
            var preview = await _copy.PreviewAsync(year, source);
            if (!preview.Succeeded) return FatalResult(preview) ?? NotFound();
            var model = new ShiftCopyFormModel { YearId = year, Preview = preview.Value };
            model.Input.SourceYearId = preview.Value!.Source?.Id ?? 0;
            model.Input.Selected = preview.Value.Rows.Where(r => r.State == ShiftCopyState.New).Select(r => r.SourceId).ToList();
            return ModalForm(CopyForm, model);
        }

        [HttpPost]
        public async Task<IActionResult> Copy(ShiftCopyFormModel model)
        {
            var result = await _copy.ApplyAsync(model.YearId, model.Input);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, nameof(ShiftCopyFormModel.Input));
                model.Preview = (await _copy.PreviewAsync(model.YearId, model.Input.SourceYearId)).Value;
                return ModalForm(CopyForm, model);
            }
            var o = result.Value!;
            var message = string.Format(L["Shifts copied: {0} created, {1} replaced, {2} skipped; {3} levels received a default shift."].Value,
                o.Created, o.Overwritten, o.Skipped, o.LevelsAssigned);
            if (IsAjax) return Json(new { @event = ChangedEvent, message });
            TempData[SuccessKey] = message;
            return Redirect(PageUrl(Url, ShiftTabs.Shifts, model.YearId));
        }
    }
}
