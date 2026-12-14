using System;
using System.Linq;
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
    /// <summary>Timetable › Configuration › School years of the active institution.</summary>
    [Authorize]
    [RequireInstitution(InstitutionPolicies.InstitutionMember)]
    [AutoValidateAntiforgeryToken]
    public class SchoolYearsController : AppControllerBase
    {
        private readonly ISchoolYearService _years;
        private readonly ISchoolYearSelection _selection;

        public SchoolYearsController(ISchoolYearService years, ISchoolYearSelection selection)
        {
            _years = years;
            _selection = selection;
        }

        private string IndexUrl => Url.Action(nameof(Index))!;

        public async Task<IActionResult> Index(int? year)
        {
            var items = await _years.ListAsync();
            if (!items.Succeeded) return FatalResult(items) ?? Forbid();
            return View(new SchoolYearsIndexModel
            {
                Items = items.Value!,
                Permissions = _years.Permissions,
                Selection = await _selection.ResolveAsync(year)
            });
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            if (!_years.Permissions.CanManage) return Forbid();
            var items = (await _years.ListAsync()).Value!;

            // Proposal: the year after the latest one, otherwise the school year of today.
            var today = DateOnly.FromDateTime(DateTime.Today);
            var startYear = items.Count > 0 ? items.Max(i => i.EndDate).Year : (today.Month >= 9 ? today.Year : today.Year - 1);
            var start = new DateOnly(startYear, 9, 1);
            var end = new DateOnly(startYear + 1, 8, 31);
            var input = new SchoolYearInput { StartDate = start, EndDate = end, Name = SchoolYearInput.ProposeName(start, end) };
            return ModalForm("_SchoolYearForm", new SchoolYearFormModel { Input = input });
        }

        [HttpPost]
        public async Task<IActionResult> Create(SchoolYearFormModel model)
        {
            if (!ModelState.IsValid) return ModalForm("_SchoolYearForm", model);
            var result = await _years.CreateAsync(model.Input);
            if (!result.Succeeded) return FormError(result, model);
            return ModalSuccess(IndexUrl, "The school year was added.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var year = await _years.GetAsync(id);
            if (!year.Succeeded) return FatalResult(year) ?? NotFound();
            if (!_years.Permissions.CanManage) return Forbid();
            var y = year.Value!;
            return ModalForm("_SchoolYearForm", new SchoolYearFormModel
            {
                Id = y.Id,
                RowVersion = Convert.ToBase64String(y.RowVersion),
                Input = new SchoolYearInput
                {
                    Name = y.Name,
                    StartDate = y.StartDate,
                    EndDate = y.EndDate,
                    WorkingDays = SchoolYearInput.FromMask(y.WorkingDaysMask),
                    WeekMode = y.WeekMode,
                    WeekAReferenceDate = y.WeekAReferenceDate
                }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, SchoolYearFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm("_SchoolYearForm", model);
            var result = await _years.UpdateAsync(id, model.Input, DecodeRowVersion(model.RowVersion));
            if (!result.Succeeded) return FormError(result, model);
            return ModalSuccess(IndexUrl, "The school year was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> SetCurrent(int id) =>
            Done(await _years.SetCurrentAsync(id), "The current school year was changed.");

        [HttpPost]
        public async Task<IActionResult> Activate(int id) =>
            Done(await _years.ActivateAsync(id), "The school year was activated.");

        [HttpPost]
        public async Task<IActionResult> Close(int id) =>
            Done(await _years.CloseAsync(id), "The school year was closed.");

        [HttpPost]
        public async Task<IActionResult> Reopen(int id) =>
            Done(await _years.ReopenAsync(id), "The school year was reopened.");

        [HttpPost]
        public async Task<IActionResult> Delete(int id) =>
            Done(await _years.DeleteAsync(id), "The school year was deleted.");

        private IActionResult Done(ServiceResult result, string messageKey) =>
            result.Succeeded ? Success(IndexUrl, messageKey) : ActionFailure(result, IndexUrl);

        private IActionResult FormError(ServiceResult result, SchoolYearFormModel model)
        {
            var fatal = FatalResult(result);
            if (fatal != null) return fatal;
            AddError(result, nameof(SchoolYearFormModel.Input));
            return ModalForm("_SchoolYearForm", model);
        }

        internal static byte[]? DecodeRowVersion(string? value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            try { return Convert.FromBase64String(value); }
            catch (FormatException) { return Array.Empty<byte>(); }
        }
    }
}
