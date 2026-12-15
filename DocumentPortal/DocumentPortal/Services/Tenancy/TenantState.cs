using System;

namespace DocumentPortal.Services.Tenancy
{
    /// <summary>
    /// Scoped holder of the active institution for the current request. ApplicationDbContext reads it
    /// for the global query filter and the write guard; TenantContext fills it after validating the
    /// user's membership against the database. Kept separate from ITenantContext to avoid a DI cycle
    /// (TenantContext needs the DbContext, the DbContext needs the active institution).
    /// </summary>
    public class TenantState
    {
        public int? InstitutionId { get; set; }

        private int _platformScopeDepth;

        /// <summary>
        /// True inside a platform scope: writes may target any institution. Only services that have
        /// already verified platform-level rights (platform administrator, approval workflow) open one.
        /// </summary>
        public bool IsPlatformScope => _platformScopeDepth > 0;

        public IDisposable BeginPlatformScope()
        {
            _platformScopeDepth++;
            return new Scope(this);
        }

        private sealed class Scope : IDisposable
        {
            private TenantState? _owner;
            public Scope(TenantState owner) => _owner = owner;
            public void Dispose()
            {
                if (_owner != null)
                {
                    _owner._platformScopeDepth--;
                    _owner = null;
                }
            }
        }
    }
}
