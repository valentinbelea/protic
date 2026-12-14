using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Services;
using DocumentPortal.Services.Institutions;
using DocumentPortal.ViewModels.Institutions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>Platform administration of institutions.</summary>
    [Authorize(Policy = InstitutionPolicies.PlatformAdmin)]
    [AutoValidateAntiforgeryToken]
    public class InstitutionsController : AppControllerBase
    {
        private const string FormView = "_InstitutionForm";
        private readonly IInstitutionService _institutions;
        private readonly IInstitutionRequestService _requests;

        public InstitutionsController(IInstitutionService institutions, IInstitutionRequestService requests)
        {
            _institutions = institutions;
            _requests = requests;
        }

        public async Task<IActionResult> Index(string? search, bool? isActive)
        {
            var result = await _institutions.ListAsync(search, isActive);
            if (!result.Succeeded) return Forbid();
            return View(new InstitutionsIndexModel
            {
                Search = search,
                IsActive = isActive,
                Items = result.Value!,
                PendingRequests = await _requests.CountPendingAsync()
            });
        }

        [HttpGet]
        public IActionResult Create() => ModalForm(FormView, new InstitutionFormModel());

        [HttpPost]
        public async Task<IActionResult> Create(InstitutionFormModel model)
        {
            model.Id = null;
            if (!ModelState.IsValid) return ModalForm(FormView, model);

            var result = await _institutions.CreateAsync(model.Input);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, nameof(model.Input));
                return ModalForm(FormView, model);
            }

            // Next step of the flow: designate the institution administrator.
            return ModalSuccess(Url.Action("Index", "InstitutionMembers", new { institutionId = result.Value })!,
                "The institution was created. Designate its administrator.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var result = await _institutions.GetAsync(id);
            if (!result.Succeeded) return FatalResult(result) ?? NotFound();
            return ModalForm(FormView, new InstitutionFormModel { Id = id, Input = result.Value!.ToInput() });
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, InstitutionFormModel model)
        {
            model.Id = id;
            if (!ModelState.IsValid) return ModalForm(FormView, model);

            var result = await _institutions.UpdateAsync(id, model.Input);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, nameof(model.Input));
                return ModalForm(FormView, model);
            }
            return ModalSuccess(Url.Action(nameof(Index))!, "The institution was saved.");
        }

        [HttpPost]
        public async Task<IActionResult> SetActive(int id, bool isActive)
        {
            var result = await _institutions.SetActiveAsync(id, isActive);
            var back = Url.Action(nameof(Index))!;
            if (!result.Succeeded) return ActionFailure(result, back);
            return Success(back, isActive ? "The institution was activated." : "The institution was deactivated.");
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _institutions.DeleteAsync(id);
            var back = Url.Action(nameof(Index))!;
            if (!result.Succeeded) return ActionFailure(result, back);
            return Success(back, "The institution was deleted.");
        }
    }
}
