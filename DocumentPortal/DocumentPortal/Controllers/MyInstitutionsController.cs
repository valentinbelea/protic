using System.Threading.Tasks;
using DocumentPortal.Services.Institutions;
using DocumentPortal.Services.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.Controllers
{
    /// <summary>Institutions of the signed-in user: list, active institution, default institution.</summary>
    [Authorize]
    [AutoValidateAntiforgeryToken]
    public class MyInstitutionsController : AppControllerBase
    {
        private readonly ITenantContext _tenant;
        private readonly IInstitutionSessionService _session;

        public MyInstitutionsController(ITenantContext tenant, IInstitutionSessionService session)
        {
            _tenant = tenant;
            _session = session;
        }

        public IActionResult Index() => View(_tenant);

        /// <summary>Shown after login (or when an institution page is opened) if the user must choose.</summary>
        public IActionResult Select(string? returnUrl)
        {
            if (_tenant.Memberships.Count == 0) return RedirectToAction(nameof(Index));
            ViewData["ReturnUrl"] = returnUrl != null && Url.IsLocalUrl(returnUrl) ? returnUrl : null;
            return View(_tenant);
        }

        [HttpPost]
        public async Task<IActionResult> Switch(int institutionId, string? returnUrl, bool makeDefault = false)
        {
            var back = returnUrl != null && Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Action(nameof(Index))!;

            var result = await _session.SwitchAsync(institutionId);
            if (!result.Succeeded) return ActionFailure(result, Url.Action(nameof(Index))!);

            if (makeDefault)
            {
                await _session.SetDefaultAsync(institutionId);
            }
            return LocalRedirect(back);
        }

        [HttpPost]
        public async Task<IActionResult> SetDefault(int institutionId)
        {
            var back = Url.Action(nameof(Index))!;
            var result = await _session.SetDefaultAsync(institutionId);
            if (!result.Succeeded) return ActionFailure(result, back);
            return Success(back, "The default institution was saved.");
        }
    }
}
