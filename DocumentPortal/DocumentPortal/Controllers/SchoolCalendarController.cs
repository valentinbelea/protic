using System;
using System.Globalization;
using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Services;
using DocumentPortal.Services.SchoolYears;
using DocumentPortal.ViewModels.SchoolYears;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>Timetable › Configuration › School calendar of the selected school year.</summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class SchoolCalendarController : AppControllerBase
    {
        public const string ChangedEvent = "pt:calendar-changed";

        private readonly ISchoolYearService _years;
        private readonly ICalendarPeriodService _periods;
        private readonly ISchoolCalendarService _calendar;
        private readonly ISchoolYearSelection _selection;

        public SchoolCalendarController(ISchoolYearService years, ICalendarPeriodService periods,
            ISchoolCalendarService calendar, ISchoolYearSelection selection)
        {
            _years = years;
            _periods = periods;
            _calendar = calendar;
            _selection = selection;
        }

        private string IndexUrl(int yearId) => Url.Action(nameof(Index), new { year = yearId })!;

        public async Task<IActionResult> Index(int? year)
        {
            if (!_years.Permissions.CanView) return Forbid();
            var selection = await _selection.ResolveAsync(year);
            var model = await BuildAsync(selection.Selected?.Id);
            model.Selection = selection;
            return View(model);
        }

        /// <summary>Summary, calendar and period list, reloaded after every change.</summary>
        [HttpGet]
        public async Task<IActionResult> Body(int year)
        {
            if (!_years.Permissions.CanView) return Forbid();
            var model = await BuildAsync(year);
            if (model.Year == null) return NotFound();
            return PartialView("_CalendarBody", model);
        }

        [HttpGet]
        public async Task<IActionResult> Day(int year, string date)
        {
            if (!TryParseDate(date, out var day)) return BadRequest();
            var model = await BuildAsync(year);
            if (model.Year == null) return NotFound();
            return ModalForm("_DayDetails", new CalendarDayModel
            {
                Year = model.Year,
                Day = model.Calendar!.GetDay(day),
                CanEdit = model.CanEdit
            });
        }

        [HttpGet]
        public async Task<IActionResult> CreatePeriod(int year, string? start, string? end, CalendarPeriodType? type)
        {
            var yearResult = await _years.GetAsync(year);
            if (!yearResult.Succeeded) return FatalResult(yearResult) ?? NotFound();
            if (!_years.Permissions.CanManage) return Forbid();

            var y = yearResult.Value!;
            var from = TryParseDate(start, out var s) ? s : y.StartDate;
            var to = TryParseDate(end, out var e) ? e : from;
            if (to < from) (from, to) = (to, from);
            var input = new CalendarPeriodInput { StartDate = from, EndDate = to, Type = type };
            if (type != null) input.HasRegularClasses = SchoolCalendar.DefaultHasRegularClasses(type.Value);
            return ModalForm("_PeriodForm", new CalendarPeriodFormModel { SchoolYearId = y.Id, Year = y, Input = input });
        }

        [HttpPost]
        public async Task<IActionResult> CreatePeriod(CalendarPeriodFormModel model)
        {
            if (!ModelState.IsValid) return await PeriodFormAsync(model);
            var result = await _periods.CreateAsync(model.SchoolYearId, model.Input);
            if (!result.Succeeded) return await FormErrorAsync(result, model);
            return ModalEvent(ChangedEvent, "The period was added.", IndexUrl(model.SchoolYearId));
        }

        [HttpGet]
        public async Task<IActionResult> EditPeriod(int id)
        {
            var period = await _periods.GetAsync(id);
            if (!period.Succeeded) return FatalResult(period) ?? NotFound();
            var p = period.Value!;
            var model = new CalendarPeriodFormModel
            {
                Id = p.Id,
                SchoolYearId = p.SchoolYearId,
                RowVersion = Convert.ToBase64String(p.RowVersion),
                Input = new CalendarPeriodInput
                {
                    Type = p.Type,
                    Name = p.Name,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
                    HasRegularClasses = p.HasRegularClasses,
                    ActsAsDayOfWeek = p.ActsAsDayOfWeek,
                    Notes = p.Notes
                }
            };
            return await PeriodFormAsync(model);
        }

        [HttpPost]
        public async Task<IActionResult> EditPeriod(int id, CalendarPeriodFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return await PeriodFormAsync(model);
            var result = await _periods.UpdateAsync(id, model.Input, SchoolYearsController.DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return await FormErrorAsync(result, model);
            return ModalEvent(ChangedEvent, "The period was saved.", IndexUrl(model.SchoolYearId));
        }

        [HttpPost]
        public async Task<IActionResult> DeletePeriod(int id)
        {
            var period = await _periods.GetAsync(id);
            if (!period.Succeeded) return FatalResult(period) ?? NotFound();
            var yearId = period.Value!.SchoolYearId;

            var result = await _periods.DeleteAsync(id);
            if (!result.Succeeded)
            {
                if (IsAjax && result.ErrorKind is ServiceErrorKind.Conflict or ServiceErrorKind.Validation)
                {
                    Response.StatusCode = StatusCodes.Status409Conflict;
                    return Json(new { error = L[result.MessageKey!].Value });
                }
                return ActionFailure(result, IndexUrl(yearId));
            }
            return ModalEvent(ChangedEvent, "The period was deleted.", IndexUrl(yearId));
        }

        private async Task<SchoolCalendarPageModel> BuildAsync(int? yearId)
        {
            var model = new SchoolCalendarPageModel
            {
                Permissions = _years.Permissions,
                Today = DateOnly.FromDateTime(DateTime.Today)
            };
            if (yearId == null) return model;

            var year = await _years.GetAsync(yearId.Value);
            if (!year.Succeeded) return model;
            model.Year = year.Value;
            model.Calendar = await _calendar.GetCalendarAsync(yearId.Value);
            return model;
        }

        private async Task<IActionResult> PeriodFormAsync(CalendarPeriodFormModel model)
        {
            var year = await _years.GetAsync(model.SchoolYearId);
            if (!year.Succeeded) return FatalResult(year) ?? NotFound();
            model.Year = year.Value;
            return ModalForm("_PeriodForm", model);
        }

        private async Task<IActionResult> FormErrorAsync(ServiceResult result, CalendarPeriodFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(CalendarPeriodFormModel.Input));
            return await PeriodFormAsync(model);
        }

        private static bool TryParseDate(string? value, out DateOnly date) =>
            DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}
