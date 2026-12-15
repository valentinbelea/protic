using System;
using System.Threading.Tasks;
using DocumentPortal.Services.Institutions;
using DocumentPortal.ViewModels.Institutions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>Institution registration requests of the signed-in user.</summary>
    [Authorize]
    [AutoValidateAntiforgeryToken]
    public class MyInstitutionRequestsController : AppControllerBase
    {
        private const string FormView = "_RequestForm";
        private readonly IInstitutionRequestService _requests;

        public MyInstitutionRequestsController(IInstitutionRequestService requests) => _requests = requests;

        /// <param name="new">Opens the request dialog when the page loads (link "Request an institution").</param>
        public async Task<IActionResult> Index(bool @new = false)
        {
            ViewData["OpenNew"] = @new;
            return View(await _requests.GetMineAsync());
        }

        /// <param name="fromRequestId">A rejected request to start from.</param>
        [HttpGet]
        public async Task<IActionResult> Create(int? fromRequestId)
        {
            var model = new InstitutionRequestFormModel();
            if (fromRequestId != null)
            {
                var previous = await _requests.GetAsync(fromRequestId.Value);
                var input = await _requests.GetResubmitInputAsync(fromRequestId.Value);
                if (!input.Succeeded) return FatalResult(input) ?? ActionFailure(input, Url.Action(nameof(Index))!);
                model.Input = input.Value!;
                model.PreviousRequestId = fromRequestId;
                model.PreviousReviewNotes = previous.Value?.ReviewNotes;
            }
            return ModalForm(FormView, model);
        }

        [HttpPost]
        public async Task<IActionResult> Create(InstitutionRequestFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(FormView, model);

            var result = await _requests.CreateAsync(model.Input, model.PreviousRequestId);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, nameof(model.Input));
                return ModalForm(FormView, model);
            }
            return ModalSuccess(Url.Action(nameof(Index))!, "Your request was sent. A platform administrator will review it.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var result = await _requests.GetAsync(id);
            if (!result.Succeeded) return FatalResult(result) ?? NotFound();
            var request = result.Value!;
            if (request.Status != Models.Institutions.InstitutionRequestStatus.Pending)
            {
                TempData[ErrorKey] = L["Only pending requests can be changed."].Value;
                return IsAjax ? Json(new { redirect = Url.Action(nameof(Index)) }) : RedirectToAction(nameof(Index));
            }
            return ModalForm(FormView, new InstitutionRequestFormModel
            {
                Id = id,
                RowVersion = Convert.ToBase64String(request.RowVersion),
                Input = request.ToInput()
            });
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, InstitutionRequestFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm(FormView, model);

            byte[] rowVersion;
            try
            {
                rowVersion = Convert.FromBase64String(model.RowVersion ?? string.Empty);
            }
            catch (FormatException)
            {
                return BadRequest();
            }

            var result = await _requests.UpdateAsync(id, model.Input, rowVersion);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, nameof(model.Input));
                return ModalForm(FormView, model);
            }
            return ModalSuccess(Url.Action(nameof(Index))!, "The request was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> Cancel(int id)
        {
            var back = Url.Action(nameof(Index))!;
            var result = await _requests.CancelAsync(id);
            if (!result.Succeeded) return ActionFailure(result, back);
            return Success(back, "The request was cancelled.");
        }
    }
}
