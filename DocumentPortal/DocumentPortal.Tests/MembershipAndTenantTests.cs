using DocumentPortal.Data;
using DocumentPortal.Models;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services;
using DocumentPortal.Services.Institutions;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    [Collection(DatabaseCollection.Name)]
    public class MembershipAndTenantTests
    {
        private readonly TestDatabase _db;
        public MembershipAndTenantTests(TestDatabase db) => _db = db;

        /// <summary>Institution created through an approved request: the requester is its administrator.</summary>
        private async Task<int> InstitutionWithAdminAsync(ServiceProvider sp, User platformAdmin, User institutionAdmin)
        {
            int requestId;
            await using (var scope = await UserScope.CreateAsync(sp, institutionAdmin))
            {
                requestId = (await scope.Requests.CreateAsync(TestData.Institution())).Value;
            }
            await using var adminScope = await UserScope.CreateAsync(sp, platformAdmin);
            var approved = await adminScope.Requests.ApproveAsync(requestId, null);
            Assert.True(approved.Succeeded, approved.MessageKey);
            return approved.Value;
        }

        [Fact]
        public async Task Institution_admin_manages_members_and_roles_of_own_institution()
        {
            var sp = _db.BuildServices();
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var instAdmin = await _db.CreateUserAsync(TestData.Unique("iadmin"));
            var teacher = await _db.CreateUserAsync(TestData.Unique("teacher"));
            var institutionId = await InstitutionWithAdminAsync(sp, platformAdmin, instAdmin);

            await using (var scope = await UserScope.CreateAsync(sp, instAdmin))
            {
                Assert.Equal(institutionId, scope.Tenant.InstitutionId);

                // Several roles in the same institution.
                var add = await scope.Members.AddMemberAsync(institutionId, teacher.Username,
                    new[] { InstitutionRoleCodes.Teacher, InstitutionRoleCodes.TimetableManager });
                Assert.True(add.Succeeded, add.MessageKey);

                // Duplicate membership refused.
                Assert.Equal("Username", (await scope.Members.AddMemberAsync(institutionId, teacher.Username, new[] { InstitutionRoleCodes.Viewer })).Field);

                // The global role "Admin" is not an institution role and cannot be granted.
                var membership = (await scope.Members.GetMembersAsync(institutionId)).Value!.Single(m => m.UserId == teacher.Id);
                var adminGrant = await scope.Members.UpdateRolesAsync(institutionId, membership.MembershipId, new[] { "Admin" });
                Assert.Equal("Roles", adminGrant.Field);
            }

            await using (var check = _db.CreateContext())
            {
                Assert.Equal("User", (await check.Users.SingleAsync(u => u.Id == teacher.Id)).Role);
            }

            await using (var teacherScope = await UserScope.CreateAsync(sp, teacher))
            {
                Assert.Equal(institutionId, teacherScope.Tenant.InstitutionId);
                Assert.True(teacherScope.Tenant.HasRole(InstitutionRoleCodes.Teacher));
                Assert.True(teacherScope.Tenant.HasRole(InstitutionRoleCodes.TimetableManager));
                Assert.False(teacherScope.Tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin));
                Assert.False(teacherScope.Tenant.IsPlatformAdmin);

                // Without the administrator role the teacher cannot manage members.
                Assert.Equal(ServiceErrorKind.Forbidden, (await teacherScope.Members.GetMembersAsync(institutionId)).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden,
                    (await teacherScope.Members.AddMemberAsync(institutionId, platformAdmin.Username, new[] { InstitutionRoleCodes.InstitutionAdmin })).ErrorKind);
            }
        }

        [Fact]
        public async Task Last_active_administrator_cannot_be_removed_or_deactivated()
        {
            var sp = _db.BuildServices();
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var instAdmin = await _db.CreateUserAsync(TestData.Unique("iadmin"));
            var second = await _db.CreateUserAsync(TestData.Unique("second"));
            var institutionId = await InstitutionWithAdminAsync(sp, platformAdmin, instAdmin);

            await using var scope = await UserScope.CreateAsync(sp, instAdmin);
            var own = (await scope.Members.GetMembersAsync(institutionId)).Value!.Single();

            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Members.RemoveAsync(institutionId, own.MembershipId)).ErrorKind);
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Members.SetActiveAsync(institutionId, own.MembershipId, false)).ErrorKind);
            Assert.Equal(ServiceErrorKind.Conflict,
                (await scope.Members.UpdateRolesAsync(institutionId, own.MembershipId, new[] { InstitutionRoleCodes.Teacher })).ErrorKind);
            Assert.True(await scope.Members.IsLastActiveAdminAsync(instAdmin.Id));

            // Nothing was changed by the refused operations.
            var unchanged = (await scope.Members.GetMembersAsync(institutionId)).Value!.Single();
            Assert.True(unchanged.IsActive);
            Assert.Contains(InstitutionRoleCodes.InstitutionAdmin, unchanged.Roles);

            // With a second administrator the first one can step down.
            Assert.True((await scope.Members.AddMemberAsync(institutionId, second.Username, new[] { InstitutionRoleCodes.InstitutionAdmin })).Succeeded);
            Assert.False(await scope.Members.IsLastActiveAdminAsync(instAdmin.Id));
            Assert.True((await scope.Members.UpdateRolesAsync(institutionId, own.MembershipId, new[] { InstitutionRoleCodes.Teacher })).Succeeded);
        }

        [Fact]
        public async Task Concurrent_removal_of_two_administrators_keeps_one()
        {
            var sp = _db.BuildServices();
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var a = await _db.CreateUserAsync(TestData.Unique("a"));
            var b = await _db.CreateUserAsync(TestData.Unique("b"));
            var institutionId = await InstitutionWithAdminAsync(sp, platformAdmin, a);
            await using (var scope = await UserScope.CreateAsync(sp, a))
            {
                Assert.True((await scope.Members.AddMemberAsync(institutionId, b.Username, new[] { InstitutionRoleCodes.InstitutionAdmin })).Succeeded);
            }

            int membershipA, membershipB;
            await using (var scope = await UserScope.CreateAsync(sp, a))
            {
                var members = (await scope.Members.GetMembersAsync(institutionId)).Value!;
                membershipA = members.Single(m => m.UserId == a.Id).MembershipId;
                membershipB = members.Single(m => m.UserId == b.Id).MembershipId;
            }

            async Task<ServiceResult> Deactivate(User actor, int target)
            {
                await using var scope = await UserScope.CreateAsync(sp, actor);
                return await scope.Members.SetActiveAsync(institutionId, target, false);
            }

            // Each administrator deactivates the other one at the same time.
            var results = await Task.WhenAll(Task.Run(() => Deactivate(a, membershipB)), Task.Run(() => Deactivate(b, membershipA)));
            Assert.True(results.Count(r => r.Succeeded) <= 1);

            await using var check = _db.CreateContext();
            var activeAdmins = await check.UserInstitutions.IgnoreQueryFilters()
                .CountAsync(m => m.InstitutionId == institutionId && m.IsActive
                                 && m.Roles.Any(r => r.InstitutionRole!.Code == InstitutionRoleCodes.InstitutionAdmin));
            Assert.True(activeAdmins >= 1);
        }

        [Fact]
        public async Task Revoked_membership_or_role_takes_effect_on_next_request()
        {
            var sp = _db.BuildServices();
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var instAdmin = await _db.CreateUserAsync(TestData.Unique("iadmin"));
            var member = await _db.CreateUserAsync(TestData.Unique("member"));
            var institutionId = await InstitutionWithAdminAsync(sp, platformAdmin, instAdmin);

            int membershipId;
            await using (var scope = await UserScope.CreateAsync(sp, instAdmin))
            {
                await scope.Members.AddMemberAsync(institutionId, member.Username, new[] { InstitutionRoleCodes.InstitutionAdmin, InstitutionRoleCodes.Director });
                membershipId = (await scope.Members.GetMembersAsync(institutionId)).Value!.Single(m => m.UserId == member.Id).MembershipId;
            }

            // The member's cookie still names the institution; roles come from the database.
            await using (var memberScope = await UserScope.CreateAsync(sp, member, institutionId))
            {
                Assert.True(memberScope.Tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin));
            }

            await using (var scope = await UserScope.CreateAsync(sp, instAdmin))
            {
                Assert.True((await scope.Members.UpdateRolesAsync(institutionId, membershipId, new[] { InstitutionRoleCodes.Director })).Succeeded);
            }
            await using (var memberScope = await UserScope.CreateAsync(sp, member, institutionId))
            {
                Assert.False(memberScope.Tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin));
                Assert.True(memberScope.Tenant.HasRole(InstitutionRoleCodes.Director));
                Assert.Equal(ServiceErrorKind.Forbidden, (await memberScope.Members.GetMembersAsync(institutionId)).ErrorKind);
            }

            await using (var scope = await UserScope.CreateAsync(sp, instAdmin))
            {
                Assert.True((await scope.Members.SetActiveAsync(institutionId, membershipId, false)).Succeeded);
            }
            await using (var memberScope = await UserScope.CreateAsync(sp, member, institutionId))
            {
                Assert.Null(memberScope.Tenant.InstitutionId);
                Assert.Empty(memberScope.Tenant.Roles);
            }
        }

        [Fact]
        public async Task Active_institution_is_selected_automatically_by_default_or_by_choice()
        {
            var sp = _db.BuildServices();
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var adminA = await _db.CreateUserAsync(TestData.Unique("adminA"));
            var adminB = await _db.CreateUserAsync(TestData.Unique("adminB"));
            var user = await _db.CreateUserAsync(TestData.Unique("multi"));
            var institutionA = await InstitutionWithAdminAsync(sp, platformAdmin, adminA);
            var institutionB = await InstitutionWithAdminAsync(sp, platformAdmin, adminB);

            // No institution: existing features only, no selection needed.
            await using (var scope = await UserScope.CreateAsync(sp, user))
            {
                Assert.Null(scope.Tenant.InstitutionId);
                Assert.False(scope.Tenant.RequiresSelection);
            }

            await using (var scope = await UserScope.CreateAsync(sp, adminA))
            {
                await scope.Members.AddMemberAsync(institutionA, user.Username, new[] { InstitutionRoleCodes.Teacher });
            }

            // One institution: selected automatically.
            await using (var scope = await UserScope.CreateAsync(sp, user))
            {
                Assert.Equal(institutionA, scope.Tenant.InstitutionId);
            }

            await using (var scope = await UserScope.CreateAsync(sp, adminB))
            {
                await scope.Members.AddMemberAsync(institutionB, user.Username, new[] { InstitutionRoleCodes.Viewer });
            }

            // Two institutions, no default: the user must choose.
            await using (var scope = await UserScope.CreateAsync(sp, user))
            {
                Assert.Null(scope.Tenant.InstitutionId);
                Assert.True(scope.Tenant.RequiresSelection);
                Assert.Equal(2, scope.Tenant.Memberships.Count);
            }

            // Explicit choice (cookie claim) wins; roles follow the chosen institution.
            await using (var scope = await UserScope.CreateAsync(sp, user, institutionB))
            {
                Assert.Equal(institutionB, scope.Tenant.InstitutionId);
                Assert.True(scope.Tenant.HasRole(InstitutionRoleCodes.Viewer));
                Assert.False(scope.Tenant.HasRole(InstitutionRoleCodes.Teacher));

                Assert.True((await scope.Session.SetDefaultAsync(institutionB)).Succeeded);
                Assert.True((await scope.Session.SetDefaultAsync(institutionA)).Succeeded); // switching the default keeps one
            }

            await using (var scope = await UserScope.CreateAsync(sp, user))
            {
                Assert.Equal(institutionA, scope.Tenant.InstitutionId);
                Assert.Single(scope.Tenant.Memberships, m => m.IsDefault);
            }

            // A claim naming an institution the user does not belong to is ignored.
            var foreign = await _db.CreateUserAsync(TestData.Unique("foreign"));
            await using (var scope = await UserScope.CreateAsync(sp, foreign, institutionA))
            {
                Assert.Null(scope.Tenant.InstitutionId);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Session.SetDefaultAsync(institutionA)).ErrorKind);
            }
        }

        [Fact]
        public async Task Data_of_one_institution_is_isolated_from_another()
        {
            var sp = _db.BuildServices();
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var adminA = await _db.CreateUserAsync(TestData.Unique("adminA"));
            var adminB = await _db.CreateUserAsync(TestData.Unique("adminB"));
            var institutionA = await InstitutionWithAdminAsync(sp, platformAdmin, adminA);
            var institutionB = await InstitutionWithAdminAsync(sp, platformAdmin, adminB);

            await using var scope = await UserScope.CreateAsync(sp, adminA);
            Assert.Equal(institutionA, scope.Tenant.InstitutionId);

            // Global query filter: only rows of the active institution.
            var visible = await scope.Db.UserInstitutions.Select(m => m.InstitutionId).Distinct().ToListAsync();
            Assert.Equal(new[] { institutionA }, visible);
            Assert.DoesNotContain(await scope.Db.UserInstitutionRoles.Select(r => r.UserInstitution!.InstitutionId).ToListAsync(), id => id != institutionA);

            // Services refuse another institution even if its id is posted.
            Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Members.GetMembersAsync(institutionB)).ErrorKind);
            Assert.Equal(ServiceErrorKind.Forbidden,
                (await scope.Members.AddMemberAsync(institutionB, adminA.Username, new[] { InstitutionRoleCodes.InstitutionAdmin })).ErrorKind);
            Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Institutions.UpdateAsync(institutionB, TestData.Institution())).ErrorKind);
            Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Institutions.GetAsync(institutionB)).ErrorKind);

            // Write guard: even a direct write for another institution is blocked.
            scope.Db.UserInstitutions.Add(new UserInstitution
            {
                UserId = adminA.Id, InstitutionId = institutionB, IsActive = true, CreatedAt = DateTime.UtcNow
            });
            await Assert.ThrowsAsync<InstitutionAccessException>(() => scope.Db.SaveChangesAsync());

            await using var check = _db.CreateContext();
            Assert.False(await check.UserInstitutions.IgnoreQueryFilters().AnyAsync(m => m.UserId == adminA.Id && m.InstitutionId == institutionB));
        }

        [Fact]
        public async Task Institution_admin_edits_details_but_not_code_or_status()
        {
            var sp = _db.BuildServices();
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var instAdmin = await _db.CreateUserAsync(TestData.Unique("iadmin"));
            var institutionId = await InstitutionWithAdminAsync(sp, platformAdmin, instAdmin);

            await using var scope = await UserScope.CreateAsync(sp, instAdmin);
            var before = (await scope.Institutions.GetAsync(institutionId)).Value!;
            var input = before.ToInput();
            input.Name = "Nume nou";
            input.Code = "HACKED";
            Assert.True((await scope.Institutions.UpdateAsync(institutionId, input)).Succeeded);
            Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Institutions.SetActiveAsync(institutionId, false)).ErrorKind);

            var after = (await scope.Institutions.GetAsync(institutionId)).Value!;
            Assert.Equal("Nume nou", after.Name);
            Assert.Equal(before.Code, after.Code);
            Assert.True(after.IsActive);
            Assert.Equal(instAdmin.Id, after.UpdatedByUserId);
        }
    }
}
