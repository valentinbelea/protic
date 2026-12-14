using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using DocumentPortal.Data;
using DocumentPortal.Models;
using DocumentPortal.Models.Institutions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace DocumentPortal.Tests
{
    /// <summary>The real application (MVC, cookies, antiforgery, filters) against the test database.</summary>
    public sealed class PortalFactory : WebApplicationFactory<Program>
    {
        private readonly TestDatabase _db;
        public PortalFactory(TestDatabase db) => _db = db;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = _db.ConnectionString
                }));
        }
    }

    [Collection(DatabaseCollection.Name)]
    public class WebTests : IDisposable
    {
        private readonly TestDatabase _db;
        private readonly PortalFactory _factory;

        public WebTests(TestDatabase db)
        {
            _db = db;
            _factory = new PortalFactory(db);
        }

        public void Dispose() => _factory.Dispose();

        private HttpClient NewClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string username, string password = "pass")
        {
            var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["username"] = username,
                ["password"] = password
            }));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            return response;
        }

        private static async Task<string> TokenAsync(HttpClient client, string url)
        {
            var html = await client.GetStringAsync(url);
            var match = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");
            Assert.True(match.Success, "No antiforgery token on " + url);
            return match.Groups[1].Value;
        }

        private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string formUrl, string postUrl,
            Dictionary<string, string> fields, bool ajax = true)
        {
            fields["__RequestVerificationToken"] = await TokenAsync(client, formUrl);
            var request = new HttpRequestMessage(HttpMethod.Post, postUrl) { Content = new FormUrlEncodedContent(fields) };
            if (ajax) request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            return await client.SendAsync(request);
        }

        private static Dictionary<string, string> InstitutionFields(string code, string name) => new()
        {
            ["Input.Name"] = name,
            ["Input.Code"] = code,
            ["Input.Address"] = "Str. Mare 10",
            ["Input.City"] = "Cluj-Napoca",
            ["Input.County"] = "Cluj"
        };

        [Fact]
        public void Tests_use_the_test_database()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var actual = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(db.Database.GetConnectionString());
            var expected = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_db.ConnectionString);
            Assert.Equal(expected.DataSource, actual.DataSource);
            Assert.Equal(expected.InitialCatalog, actual.InitialCatalog);
        }

        [Fact]
        public async Task Existing_pages_still_work_and_default_language_is_romanian()
        {
            var client = NewClient();
            var login = await client.GetStringAsync("/Account/Login");
            Assert.Contains("Autentificare", login);
            Assert.Contains("lang=\"ro\"", login);

            // English is still available through the language selector (culture cookie / query string).
            Assert.Contains("lang=\"en\"", await client.GetStringAsync("/Account/Login?culture=en"));

            var home = await client.GetAsync("/");
            Assert.True(home.StatusCode is HttpStatusCode.OK or HttpStatusCode.Redirect);

            await LoginAsync(client, "admin", "admin");
            foreach (var url in new[] { "/Admin", "/Admin/Menus", "/Admin/Sections", "/Admin/Documents", "/Admin/Quizzes", "/Admin/Users", "/Institutions", "/InstitutionRequests" })
            {
                var response = await client.GetAsync(url);
                Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url}: {response.StatusCode}");
            }

            // Menus keep working without any institution (not institution scoped).
            var menuName = TestData.Unique("Meniu");
            var add = await client.PostAsync("/Admin/AddMenu", new FormUrlEncodedContent(new Dictionary<string, string> { ["Name"] = menuName, ["Order"] = "1" }));
            Assert.Equal(HttpStatusCode.Redirect, add.StatusCode);
            Assert.Contains(menuName, await client.GetStringAsync("/Admin/Menus"));
        }

        [Fact]
        public async Task Request_approval_and_institution_administration_end_to_end()
        {
            var username = TestData.Unique("director");
            await _db.CreateUserAsync(username);
            var code = TestData.Unique("CJ").ToUpperInvariant();
            var name = "Liceul " + code;

            // 1. The user requests the institution (dialog form, AJAX).
            var user = NewClient();
            await LoginAsync(user, username);
            var invalid = await PostAsync(user, "/MyInstitutionRequests/Create", "/MyInstitutionRequests/Create",
                new Dictionary<string, string> { ["Input.Name"] = name });
            Assert.Equal((HttpStatusCode)422, invalid.StatusCode);
            var invalidHtml = await invalid.Content.ReadAsStringAsync();
            Assert.Contains("este obligatoriu", invalidHtml);
            Assert.DoesNotContain("<html", invalidHtml);

            var created = await PostAsync(user, "/MyInstitutionRequests/Create", "/MyInstitutionRequests/Create", InstitutionFields(code, name));
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);
            Assert.Contains("redirect", await created.Content.ReadAsStringAsync());
            Assert.Contains(name, await user.GetStringAsync("/MyInstitutionRequests"));

            // Without an institution the institution administration pages send the user to "My institutions".
            var noInstitution = await user.GetAsync("/InstitutionMembers");
            Assert.Equal(HttpStatusCode.Redirect, noInstitution.StatusCode);
            Assert.Contains("/MyInstitutions", noInstitution.Headers.Location!.ToString());
            // Platform administration is not available to the user.
            var denied = await user.GetAsync("/InstitutionRequests");
            Assert.Contains("AccessDenied", denied.Headers.Location!.ToString());

            // 2. The platform administrator sees the pending counter and approves.
            int requestId;
            await using (var db = _db.CreateContext())
            {
                requestId = (await db.InstitutionRequests.SingleAsync(r => r.Code == code)).Id;
            }
            var admin = NewClient();
            await LoginAsync(admin, "admin", "admin");
            Assert.Contains("pt-count", await admin.GetStringAsync("/Admin"));
            var approve = await PostAsync(admin, $"/InstitutionRequests/Review/{requestId}", "/InstitutionRequests/Approve",
                new Dictionary<string, string> { ["Id"] = requestId.ToString(), ["ReviewNotes"] = "" });
            Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
            using (var json = JsonDocument.Parse(await approve.Content.ReadAsStringAsync()))
            {
                Assert.True(json.RootElement.TryGetProperty("redirect", out _));
            }

            // 3. On the next request the user is institution administrator (roles are read from the database).
            var details = await user.GetAsync("/Institution");
            Assert.Equal(HttpStatusCode.OK, details.StatusCode);
            Assert.Contains(name, await details.Content.ReadAsStringAsync());
            var members = await user.GetStringAsync("/InstitutionMembers");
            Assert.Contains(username, members);
            Assert.Contains("Administrator instituție", members);

            // 4. The administrator edits the institution details; the code stays unchanged.
            var fields = InstitutionFields("CHANGED", name + " modificat");
            var edit = await PostAsync(user, "/Institution/Edit", "/Institution/Edit", fields);
            Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
            await using (var db = _db.CreateContext())
            {
                var institution = await db.Institutions.SingleAsync(i => i.Code == code);
                Assert.Equal(name + " modificat", institution.Name);
            }
        }

        [Fact]
        public async Task User_in_two_institutions_chooses_and_switches_the_active_institution()
        {
            // Two institutions created by the platform administrator; the user is a member of both.
            var username = TestData.Unique("prof");
            var user = await _db.CreateUserAsync(username);
            var other = await _db.CreateUserAsync(TestData.Unique("other"));
            int a, b;
            await using (var db = _db.CreateContext())
            {
                var roleId = await db.InstitutionRoles.Where(r => r.Code == InstitutionRoleCodes.InstitutionAdmin).Select(r => r.Id).SingleAsync();
                var instA = new Institution { Name = "Scoala A " + username, Code = TestData.Unique("A"), Address = "x", City = "x", County = "x", CreatedAt = DateTime.UtcNow };
                var instB = new Institution { Name = "Scoala B " + username, Code = TestData.Unique("B"), Address = "x", City = "x", County = "x", CreatedAt = DateTime.UtcNow };
                db.Institutions.AddRange(instA, instB);
                await db.SaveChangesAsync();
                a = instA.Id; b = instB.Id;
                using (db.BeginPlatformScope())
                {
                    foreach (var (u, i) in new[] { (user.Id, a), (user.Id, b), (other.Id, b) })
                    {
                        var m = new UserInstitution { UserId = u, InstitutionId = i, IsActive = true, CreatedAt = DateTime.UtcNow };
                        m.Roles.Add(new UserInstitutionRole { InstitutionRoleId = roleId, AssignedAt = DateTime.UtcNow });
                        db.UserInstitutions.Add(m);
                    }
                    await db.SaveChangesAsync();
                }
            }

            var client = NewClient();
            var login = await LoginAsync(client, username);
            Assert.Contains("/MyInstitutions/Select", login.Headers.Location!.ToString());
            var select = await client.GetStringAsync("/MyInstitutions/Select");
            Assert.Contains("Scoala A " + username, select);
            Assert.Contains("Scoala B " + username, select);

            // Institution pages ask for the choice first.
            var pending = await client.GetAsync("/Institution");
            Assert.Contains("/MyInstitutions/Select", pending.Headers.Location!.ToString());

            var switchA = await PostAsync(client, "/MyInstitutions/Select", "/MyInstitutions/Switch",
                new Dictionary<string, string> { ["institutionId"] = a.ToString(), ["returnUrl"] = "/Institution" }, ajax: false);
            Assert.Equal(HttpStatusCode.Redirect, switchA.StatusCode);
            var pageA = await client.GetStringAsync("/Institution");
            Assert.Contains("Scoala A " + username, pageA);
            Assert.Contains("navbarInstitution", pageA); // header selector for users with several institutions

            var switchB = await PostAsync(client, "/MyInstitutions", "/MyInstitutions/Switch",
                new Dictionary<string, string> { ["institutionId"] = b.ToString() }, ajax: false);
            Assert.Equal(HttpStatusCode.Redirect, switchB.StatusCode);
            var membersB = await client.GetStringAsync("/InstitutionMembers");
            Assert.Contains(other.Username, membersB);

            // Asking for another institution's members by id shows the active institution only.
            var viaId = await client.GetStringAsync($"/InstitutionMembers?institutionId={a}");
            Assert.Contains("Scoala B " + username, viaId);
            Assert.DoesNotContain("Scoala A " + username + "</p>", viaId);

            // Switching to an institution the user does not belong to is refused.
            int foreign;
            await using (var db = _db.CreateContext())
            {
                var inst = new Institution { Name = "Straina", Code = TestData.Unique("F"), Address = "x", City = "x", County = "x", CreatedAt = DateTime.UtcNow };
                db.Institutions.Add(inst);
                await db.SaveChangesAsync();
                foreign = inst.Id;
            }
            var refused = await PostAsync(client, "/MyInstitutions", "/MyInstitutions/Switch",
                new Dictionary<string, string> { ["institutionId"] = foreign.ToString() }, ajax: false);
            Assert.Equal(HttpStatusCode.Redirect, refused.StatusCode);
            Assert.Contains("Scoala B " + username, await client.GetStringAsync("/Institution"));

            // Revoking the membership removes access immediately, without logging out.
            await using (var db = _db.CreateContext())
            {
                await db.UserInstitutions.IgnoreQueryFilters().Where(m => m.UserId == user.Id && m.InstitutionId == b)
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsActive, false));
            }
            var afterRevoke = await client.GetStringAsync("/Institution");
            Assert.Contains("Scoala A " + username, afterRevoke); // the only remaining institution
        }

        [Fact]
        public async Task Dialog_forms_are_partials_for_ajax_and_pages_without_javascript()
        {
            var client = NewClient();
            await LoginAsync(client, "admin", "admin");

            var ajax = new HttpRequestMessage(HttpMethod.Get, "/Institutions/Create");
            ajax.Headers.Add("X-Requested-With", "XMLHttpRequest");
            var partial = await (await client.SendAsync(ajax)).Content.ReadAsStringAsync();
            Assert.DoesNotContain("<html", partial);
            Assert.Contains("data-pt-ajax", partial);

            var page = await client.GetStringAsync("/Institutions/Create");
            Assert.Contains("<html", page);
            Assert.Contains("pt-modal-page", page);
        }
    }
}
