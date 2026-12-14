using System.Threading.Tasks;
using DocumentPortal.Services.Tenancy;
using Microsoft.AspNetCore.Authorization;

namespace DocumentPortal.Authorization
{
    /// <summary>The user holds at least one of the roles in the active institution.</summary>
    public class InstitutionRoleRequirement : IAuthorizationRequirement
    {
        public InstitutionRoleRequirement(params string[] roleCodes) => RoleCodes = roleCodes;
        public string[] RoleCodes { get; }
    }

    /// <summary>
    /// Evaluated against ITenantContext, i.e. against the database, never against claims or form data.
    /// Institution roles never satisfy platform policies and the global Admin role does not satisfy
    /// institution policies by itself.
    /// </summary>
    public class InstitutionRoleHandler : AuthorizationHandler<InstitutionRoleRequirement>
    {
        private readonly ITenantContext _tenant;

        public InstitutionRoleHandler(ITenantContext tenant) => _tenant = tenant;

        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, InstitutionRoleRequirement requirement)
        {
            if (!_tenant.IsInitialized)
            {
                await _tenant.InitializeAsync(context.User);
            }

            if (_tenant.InstitutionId != null && _tenant.HasAnyRole(requirement.RoleCodes))
            {
                context.Succeed(requirement);
            }
        }
    }
}
