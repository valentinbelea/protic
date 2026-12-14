using System.Threading.Tasks;
using DocumentPortal.Authorization;
using DocumentPortal.Services.Institutions;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Institutions;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>"Institution details" for the administrator of the active institution.</summary>
    [RequireInstitution(InstitutionPolicies.InstitutionAdmin)]
    [AutoValidateAntiforgeryToken]
    public class InstitutionController : AppControllerBase
    {
        private const string FormView = "~/Views/Institutions/_InstitutionForm.cshtml";
        private readonly IInstitutionService _institutions;
        private readonly ITenantContext _tenant;

        public InstitutionController(IInstitutionService institutions, ITenantContext tenant)
        {
            _institutions = institutions;
            _tenant = tenant;
        }

        public async Task<IActionResult> Index()
        {
            var result = await _institutions.GetAsync(_tenant.InstitutionId!.Value);
            if (!result.Succeeded) return FatalResult(result) ?? NotFound();
            return View(result.Value);
        }

        [HttpGet]
        public async Task<IActionResult> Edit()
        {
            var result = await _institutions.GetAsync(_tenant.InstitutionId!.Value);
            if (!result.Succeeded) return FatalResult(result) ?? NotFound();
            return ModalForm(FormView, NewForm(result.Value!.ToInput()));
        }

        // The institution is always the active one: no institution id is accepted from the form.
        [HttpPost]
        public async Task<IActionResult> Edit(InstitutionFormModel model)
        {
            var form = NewForm(model.Input);
            if (!ModelState.IsValid) return ModalForm(FormView, form);

            var result = await _institutions.UpdateAsync(_tenant.InstitutionId!.Value, model.Input);
            if (!result.Succeeded)
            {
                var fatal = FatalResult(result);
                if (fatal != null) return fatal;
                AddError(result, nameof(model.Input));
                return ModalForm(FormView, form);
            }
            return ModalSuccess(Url.Action(nameof(Index))!, "The institution was saved.");
        }

        private InstitutionFormModel NewForm(InstitutionInput input) => new()
        {
            Id = _tenant.InstitutionId,
            Input = input,
            CodeReadOnly = true,
            FormController = "Institution"
        };
    }
}
