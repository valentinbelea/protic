using System.Threading.Tasks;
using DocumentPortal.Services.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace DocumentPortal.Authorization
{
    /// <summary>
    /// Requires an active institution and the given policy in it. Users who belong to several
    /// institutions and have not chosen one are sent to the selection page instead of "access denied".
    /// </summary>
    public class RequireInstitutionAttribute : TypeFilterAttribute
    {
        public RequireInstitutionAttribute(string policy) : base(typeof(RequireInstitutionFilter))
        {
            Arguments = new object[] { policy };
        }

        private sealed class RequireInstitutionFilter : IAsyncAuthorizationFilter
        {
            private readonly string _policy;

            public RequireInstitutionFilter(string policy) => _policy = policy;

            public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
            {
                var http = context.HttpContext;
                if (http.User.Identity?.IsAuthenticated != true)
                {
                    context.Result = new ChallengeResult();
                    return;
                }

                var tenant = http.RequestServices.GetRequiredService<ITenantContext>();
                if (!tenant.IsInitialized) await tenant.InitializeAsync(http.User);

                if (tenant.InstitutionId == null)
                {
                    var returnUrl = http.Request.Path + http.Request.QueryString;
                    context.Result = tenant.RequiresSelection
                        ? new RedirectToActionResult("Select", "MyInstitutions", new { returnUrl })
                        : new RedirectToActionResult("Index", "MyInstitutions", null);
                    return;
                }

                var auth = http.RequestServices.GetRequiredService<IAuthorizationService>();
                var result = await auth.AuthorizeAsync(http.User, null, _policy);
                if (!result.Succeeded)
                {
                    context.Result = new ForbidResult();
                }
            }
        }
    }
}
