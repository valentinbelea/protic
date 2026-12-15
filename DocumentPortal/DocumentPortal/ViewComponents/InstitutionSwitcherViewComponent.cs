using System.Threading.Tasks;
using DocumentPortal.Services.Tenancy;
using Microsoft.AspNetCore.Mvc;

namespace DocumentPortal.ViewComponents
{
    /// <summary>Active institution selector in the header (only for users in several institutions).</summary>
    public class InstitutionSwitcherViewComponent : ViewComponent
    {
        private readonly ITenantContext _tenant;

        public InstitutionSwitcherViewComponent(ITenantContext tenant) => _tenant = tenant;

        public async Task<IViewComponentResult> InvokeAsync()
        {
            if (!_tenant.IsInitialized) await _tenant.InitializeAsync(HttpContext.User);
            if (_tenant.Memberships.Count < 2) return Content(string.Empty);
            return View(_tenant);
        }
    }
}
