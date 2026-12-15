using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace DocumentPortal.Services.Tenancy
{
    /// <summary>Resolves the active institution once per MVC request, after authentication
    /// and before authorization (institution policies depend on it).</summary>
    public class TenantResolutionMiddleware
    {
        private readonly RequestDelegate _next;

        public TenantResolutionMiddleware(RequestDelegate next) => _next = next;

        public async Task InvokeAsync(HttpContext context, ITenantContext tenant)
        {
            // Only MVC actions need it; static assets are served without touching the database.
            var isMvcAction = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() != null;
            if (isMvcAction && !tenant.IsInitialized)
            {
                await tenant.InitializeAsync(context.User);
            }
            await _next(context);
        }
    }
}
