namespace DocumentPortal.Services.Tenancy
{
    public static class TenantClaimTypes
    {
        /// <summary>
        /// Institution selected by the user. Only a preference: on every request it is checked
        /// against the active memberships in the database before being used.
        /// </summary>
        public const string ActiveInstitutionId = "protic:institution";
    }
}
