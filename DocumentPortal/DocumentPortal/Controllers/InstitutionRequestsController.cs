using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services;
using DocumentPortal.Services.Institutions;
using DocumentPortal.ViewModels.Institutions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>Platform administration of institution registration requests.</summary>
    [Authorize(Policy = InstitutionPolicies.PlatformAdmin)]
    [AutoValidateAntiforgeryToken]
    public class InstitutionRequestsController : AppControllerBase
    {
        private const string ReviewView = "_ReviewForm";
        private readonly IInstitutionRequestService _requests;

        public InstitutionRequestsController(IInstitutionRequestService requests) => _requests = requests;

        public async Task<IActionResult> Index(InstitutionRequestStatus? status = InstitutionRequestStatus.Pending, bool all = false)
        {
            if (all) status = null;
            var result = await _requests.ListAsync(status);
            if (!result.Succeeded) return Forbid();
            return View(new InstitutionRequestsIndexModel
            {
                Status = status,
                Items = result.Value!,
                Counts = await _requests.CountByStatusAsync()
            });
        }

        [HttpGet]
        public async Task<IActionResult> Review(int id)
        {
            var model = new InstitutionRequestReviewModel { Id = id };
            var fatal = await LoadAsync(model);
            return fatal ?? ModalForm(ReviewView, model);
        }

        [HttpPost]
        public async Task<IActionResult> Approve(InstitutionRequestReviewModel model)
        {
            if (!ModelState.IsValid) return await RedisplayAsync(model);

            var result = await _requests.ApproveAsync(model.Id, model.ReviewNotes);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result);
                return await RedisplayAsync(model);
            }
            return ModalSuccess(Url.Action(nameof(Index))!, "The request was approved and the institution was created.");
        }

        [HttpPost]
        public async Task<IActionResult> Reject(InstitutionRequestReviewModel model)
        {
            if (string.IsNullOrWhiteSpace(model.ReviewNotes))
            {
                ModelState.AddModelError(nameof(model.ReviewNotes), L["The reason for rejection is required."]);
            }
            if (!ModelState.IsValid) return await RedisplayAsync(model);

            var result = await _requests.RejectAsync(model.Id, model.ReviewNotes!);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result);
                return await RedisplayAsync(model);
            }
            return ModalSuccess(Url.Action(nameof(Index))!, "The request was rejected.");
        }

        private async Task<IActionResult> RedisplayAsync(InstitutionRequestReviewModel model)
        {
            var fatal = await LoadAsync(model);
            if (fatal != null) return fatal;
            return ModalForm(ReviewView, model);
        }

        private async Task<IActionResult?> LoadAsync(InstitutionRequestReviewModel model)
        {
            var result = await _requests.GetAsync(model.Id);
            if (!result.Succeeded) return FatalResult(result) ?? NotFound();
            model.Request = result.Value;
            model.CodeAlreadyRegistered = model.Request!.Status == InstitutionRequestStatus.Pending
                                          && await _requests.IsCodeRegisteredAsync(model.Request.Code);
            return null;
        }
    }
}
