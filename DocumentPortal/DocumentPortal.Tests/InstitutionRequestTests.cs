using DocumentPortal.Models;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services;
using DocumentPortal.Services.Institutions;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    [Collection(DatabaseCollection.Name)]
    public class InstitutionRequestTests
    {
        private readonly TestDatabase _db;
        public InstitutionRequestTests(TestDatabase db) => _db = db;

        private async Task<(ServiceProvider sp, User admin, User requester)> SetupAsync()
        {
            var sp = _db.BuildServices();
            var admin = await _db.CreateUserAsync(TestData.Unique("admin"), "Admin");
            var requester = await _db.CreateUserAsync(TestData.Unique("user"));
            return (sp, admin, requester);
        }

        private static async Task<int> CreateRequestAsync(ServiceProvider sp, User user, string? code = null)
        {
            await using var scope = await UserScope.CreateAsync(sp, user);
            var result = await scope.Requests.CreateAsync(TestData.Institution(code));
            Assert.True(result.Succeeded, result.MessageKey);
            return result.Value;
        }

        [Fact]
        public async Task Approve_creates_institution_and_makes_requester_institution_admin()
        {
            var (sp, admin, requester) = await SetupAsync();
            var requestId = await CreateRequestAsync(sp, requester);

            await using (var adminScope = await UserScope.CreateAsync(sp, admin))
            {
                var approve = await adminScope.Requests.ApproveAsync(requestId, "ok");
                Assert.True(approve.Succeeded, approve.MessageKey);
            }

            await using var check = _db.CreateContext();
            var request = await check.InstitutionRequests.SingleAsync(r => r.Id == requestId);
            Assert.Equal(InstitutionRequestStatus.Approved, request.Status);
            Assert.NotNull(request.InstitutionId);
            Assert.Equal(admin.Id, request.ReviewedByUserId);

            var institution = await check.Institutions.SingleAsync(i => i.Id == request.InstitutionId);
            Assert.Equal(request.Code, institution.Code);
            Assert.True(institution.IsActive);

            var membership = await check.UserInstitutions.IgnoreQueryFilters()
                .Include(m => m.Roles).ThenInclude(r => r.InstitutionRole)
                .SingleAsync(m => m.UserId == requester.Id && m.InstitutionId == institution.Id);
            Assert.True(membership.IsActive);
            Assert.True(membership.IsDefault); // first institution of the user
            Assert.Equal(new[] { InstitutionRoleCodes.InstitutionAdmin }, membership.Roles.Select(r => r.InstitutionRole!.Code));

            // The requester now works in the new institution with the administrator role.
            await using var requesterScope = await UserScope.CreateAsync(sp, requester);
            Assert.Equal(institution.Id, requesterScope.Tenant.InstitutionId);
            Assert.True(requesterScope.Tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin));
            Assert.False(requesterScope.Tenant.IsPlatformAdmin);
        }

        [Fact]
        public async Task Concurrent_approvals_create_a_single_institution()
        {
            var (sp, admin, requester) = await SetupAsync();
            var requestId = await CreateRequestAsync(sp, requester);

            async Task<ServiceResult<int>> Approve()
            {
                await using var scope = await UserScope.CreateAsync(sp, admin);
                return await scope.Requests.ApproveAsync(requestId, null);
            }

            var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(Approve)));

            Assert.Equal(1, results.Count(r => r.Succeeded));
            Assert.All(results.Where(r => !r.Succeeded), r => Assert.Equal(ServiceErrorKind.Conflict, r.ErrorKind));

            await using var check = _db.CreateContext();
            var code = (await check.InstitutionRequests.SingleAsync(r => r.Id == requestId)).Code;
            Assert.Equal(1, await check.Institutions.CountAsync(i => i.Code == code));
            Assert.Equal(1, await check.UserInstitutions.IgnoreQueryFilters().CountAsync(m => m.UserId == requester.Id));
        }

        [Fact]
        public async Task Approve_is_refused_when_code_exists_and_grants_no_access()
        {
            var (sp, admin, requester) = await SetupAsync();
            var code = TestData.Unique("DUP").ToUpperInvariant();
            var requestId = await CreateRequestAsync(sp, requester, code);

            // Meanwhile the platform administrator registers an institution with the same code.
            await using (var adminScope = await UserScope.CreateAsync(sp, admin))
            {
                var created = await adminScope.Institutions.CreateAsync(TestData.Institution(code));
                Assert.True(created.Succeeded);

                var approve = await adminScope.Requests.ApproveAsync(requestId, null);
                Assert.False(approve.Succeeded);
                Assert.Equal(ServiceErrorKind.Conflict, approve.ErrorKind);
            }

            await using var check = _db.CreateContext();
            Assert.Equal(InstitutionRequestStatus.Pending, (await check.InstitutionRequests.SingleAsync(r => r.Id == requestId)).Status);
            Assert.False(await check.UserInstitutions.IgnoreQueryFilters().AnyAsync(m => m.UserId == requester.Id));
        }

        [Fact]
        public async Task Request_for_an_already_registered_code_is_refused()
        {
            var (sp, admin, requester) = await SetupAsync();
            var code = TestData.Unique("REG").ToUpperInvariant();
            await using (var adminScope = await UserScope.CreateAsync(sp, admin))
            {
                Assert.True((await adminScope.Institutions.CreateAsync(TestData.Institution(code))).Succeeded);
            }

            await using var scope = await UserScope.CreateAsync(sp, requester);
            var result = await scope.Requests.CreateAsync(TestData.Institution(code.ToLowerInvariant()));
            Assert.False(result.Succeeded);
            Assert.Equal("Code", result.Field);
        }

        [Fact]
        public async Task Reject_requires_reason_and_rejected_request_can_be_resubmitted()
        {
            var (sp, admin, requester) = await SetupAsync();
            var requestId = await CreateRequestAsync(sp, requester);

            await using (var adminScope = await UserScope.CreateAsync(sp, admin))
            {
                var noReason = await adminScope.Requests.RejectAsync(requestId, "   ");
                Assert.False(noReason.Succeeded);
                Assert.Equal("ReviewNotes", noReason.Field);

                Assert.True((await adminScope.Requests.RejectAsync(requestId, "Codul SIIIR este greșit.")).Succeeded);
                // Already processed: neither a second rejection nor an approval is possible.
                Assert.Equal(ServiceErrorKind.Conflict, (await adminScope.Requests.RejectAsync(requestId, "x")).ErrorKind);
                Assert.Equal(ServiceErrorKind.Conflict, (await adminScope.Requests.ApproveAsync(requestId, null)).ErrorKind);
            }

            await using var scope = await UserScope.CreateAsync(sp, requester);
            var mine = await scope.Requests.GetMineAsync();
            var rejected = Assert.Single(mine);
            Assert.Equal(InstitutionRequestStatus.Rejected, rejected.Status);
            Assert.Equal("Codul SIIIR este greșit.", rejected.ReviewNotes);

            var prefill = await scope.Requests.GetResubmitInputAsync(requestId);
            Assert.True(prefill.Succeeded);
            prefill.Value!.Code = TestData.Unique("FIX");
            var again = await scope.Requests.CreateAsync(prefill.Value, requestId);
            Assert.True(again.Succeeded);

            var created = await scope.Db.InstitutionRequests.SingleAsync(r => r.Id == again.Value);
            Assert.Equal(requestId, created.PreviousRequestId);
            Assert.Equal(InstitutionRequestStatus.Pending, created.Status);
        }

        [Fact]
        public async Task Requester_can_edit_and_cancel_only_pending_requests()
        {
            var (sp, admin, requester) = await SetupAsync();
            var requestId = await CreateRequestAsync(sp, requester);
            var other = await _db.CreateUserAsync(TestData.Unique("other"));

            byte[] rowVersion;
            await using (var scope = await UserScope.CreateAsync(sp, requester))
            {
                var loaded = await scope.Requests.GetAsync(requestId);
                rowVersion = loaded.Value!.RowVersion;
                var input = loaded.Value.ToInput();
                input.Name = "Liceul Teoretic Nou";
                Assert.True((await scope.Requests.UpdateAsync(requestId, input, rowVersion)).Succeeded);
                rowVersion = (await scope.Requests.GetAsync(requestId)).Value!.RowVersion;
            }

            // Another user can neither see nor change it.
            await using (var otherScope = await UserScope.CreateAsync(sp, other))
            {
                Assert.Equal(ServiceErrorKind.NotFound, (await otherScope.Requests.GetAsync(requestId)).ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, (await otherScope.Requests.CancelAsync(requestId)).ErrorKind);
            }

            // The administrator approves while the requester still has the edit form open.
            await using (var adminScope = await UserScope.CreateAsync(sp, admin))
            {
                Assert.True((await adminScope.Requests.ApproveAsync(requestId, null)).Succeeded);
            }

            await using (var scope = await UserScope.CreateAsync(sp, requester))
            {
                var input = TestData.Institution();
                var update = await scope.Requests.UpdateAsync(requestId, input, rowVersion);
                Assert.False(update.Succeeded);
                Assert.Equal(ServiceErrorKind.Conflict, update.ErrorKind);
                Assert.Equal(ServiceErrorKind.Conflict, (await scope.Requests.CancelAsync(requestId)).ErrorKind);
            }

            // A fresh pending request can be cancelled.
            var second = await CreateRequestAsync(sp, requester);
            await using (var scope = await UserScope.CreateAsync(sp, requester))
            {
                Assert.True((await scope.Requests.CancelAsync(second)).Succeeded);
                Assert.Equal(InstitutionRequestStatus.Cancelled, (await scope.Requests.GetAsync(second)).Value!.Status);
            }
        }

        [Fact]
        public async Task Stale_edit_is_rejected_by_row_version()
        {
            var (sp, _, requester) = await SetupAsync();
            var requestId = await CreateRequestAsync(sp, requester);

            await using var scope = await UserScope.CreateAsync(sp, requester);
            var original = (await scope.Requests.GetAsync(requestId)).Value!;
            Assert.True((await scope.Requests.UpdateAsync(requestId, original.ToInput(), original.RowVersion)).Succeeded);

            await using var second = await UserScope.CreateAsync(sp, requester);
            var stale = await second.Requests.UpdateAsync(requestId, original.ToInput(), original.RowVersion);
            Assert.Equal(ServiceErrorKind.Conflict, stale.ErrorKind);
        }

        [Fact]
        public async Task Only_platform_admin_reviews_requests_and_creates_institutions()
        {
            var (sp, _, requester) = await SetupAsync();
            var requestId = await CreateRequestAsync(sp, requester);

            await using var scope = await UserScope.CreateAsync(sp, requester);
            Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Requests.ApproveAsync(requestId, null)).ErrorKind);
            Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Requests.RejectAsync(requestId, "no")).ErrorKind);
            Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Requests.ListAsync(null)).ErrorKind);
            Assert.Equal(0, await scope.Requests.CountPendingAsync());
            Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Institutions.CreateAsync(TestData.Institution())).ErrorKind);
            Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Institutions.ListAsync(null, null)).ErrorKind);
        }

        [Fact]
        public async Task Institution_with_data_is_not_deleted_but_can_be_deactivated()
        {
            var (sp, admin, requester) = await SetupAsync();
            var requestId = await CreateRequestAsync(sp, requester);

            await using var adminScope = await UserScope.CreateAsync(sp, admin);
            var institutionId = (await adminScope.Requests.ApproveAsync(requestId, null)).Value;

            var delete = await adminScope.Institutions.DeleteAsync(institutionId);
            Assert.Equal(ServiceErrorKind.Conflict, delete.ErrorKind);
            Assert.True((await adminScope.Institutions.SetActiveAsync(institutionId, false)).Succeeded);

            // Deactivated institution: the member loses it as active institution.
            await using (var requesterScope = await UserScope.CreateAsync(sp, requester, institutionId))
            {
                Assert.Null(requesterScope.Tenant.InstitutionId);
                Assert.Empty(requesterScope.Tenant.Memberships);
            }

            // An institution without data can be deleted.
            var empty = await adminScope.Institutions.CreateAsync(TestData.Institution());
            Assert.True((await adminScope.Institutions.DeleteAsync(empty.Value)).Succeeded);
        }
    }
}
