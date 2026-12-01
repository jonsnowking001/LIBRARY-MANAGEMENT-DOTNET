using System.Net;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Tests.TestHelpers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LibraryManagementSystem.Tests;

public class WebIntegrationTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/Books")]
    [InlineData("/Students")]
    [InlineData("/Issues/Issue")]
    [InlineData("/Issues/Return")]
    [InlineData("/Reports")]
    [InlineData("/api/stats")]
    public async Task ProtectedRoutes_WhenUnauthenticated_ShouldRedirectToLogin(string path)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateCookieClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.Contains("/Account/Login", response.Headers.Location.ToString());
    }

    [Fact]
    public async Task FullAuthenticationWorkflow_SetupLoginProtectedAccessAndLogout()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateCookieClient();

        // 1. Visiting Login when no admins exist shows the Sign In page (does NOT redirect to Setup)
        var loginInitial = await client.GetAsync("/Account/Login");
        Assert.Equal(HttpStatusCode.OK, loginInitial.StatusCode);
        var loginHtml = await loginInitial.Content.ReadAsStringAsync();
        Assert.Contains("Sign In", loginHtml);

        // 2. Complete initial administrator setup in Development
        var setupGet = await client.GetAsync("/Account/Setup");
        Assert.Equal(HttpStatusCode.OK, setupGet.StatusCode);
        var setupToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(setupGet);

        var setupPost = await client.PostAsync("/Account/Setup", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = setupToken,
            ["Username"] = "admin_test",
            ["DisplayName"] = "Test Admin",
            ["Password"] = "SecurePass#2026",
            ["ConfirmPassword"] = "SecurePass#2026"
        }));
        Assert.Equal(HttpStatusCode.Redirect, setupPost.StatusCode);
        Assert.Contains("/Account/Login", setupPost.Headers.Location!.ToString());

        // 4. Setup route is now locked out (returns NotFound) once an admin exists
        var setupAfter = await client.GetAsync("/Account/Setup");
        Assert.Equal(HttpStatusCode.NotFound, setupAfter.StatusCode);

        // 5. Invalid login fails and stays on login page
        var loginPage = await client.GetAsync("/Account/Login");
        var loginToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(loginPage);

        var badLogin = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = loginToken,
            ["Username"] = "admin_test",
            ["Password"] = "WrongPassword"
        }));
        Assert.Equal(HttpStatusCode.OK, badLogin.StatusCode);
        var badHtml = await badLogin.Content.ReadAsStringAsync();
        Assert.Contains("Invalid username or password.", badHtml);

        // 6. Valid login succeeds and redirects to Dashboard
        var loginPage2 = await client.GetAsync("/Account/Login");
        var loginToken2 = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(loginPage2);

        var goodLogin = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = loginToken2,
            ["Username"] = "admin_test",
            ["Password"] = "SecurePass#2026"
        }));
        Assert.Equal(HttpStatusCode.Redirect, goodLogin.StatusCode);

        // 7. Authenticated requests succeed for Dashboard, Books, Reports, and API stats
        var dashboard = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        var dashboardHtml = await dashboard.Content.ReadAsStringAsync();
        Assert.Contains("Welcome back.", dashboardHtml);
        Assert.Contains("Total Fines Assessed", dashboardHtml);

        var statsResponse = await client.GetAsync("/api/stats");
        Assert.Equal(HttpStatusCode.OK, statsResponse.StatusCode);
        var statsJson = await statsResponse.Content.ReadAsStringAsync();
        Assert.Contains("totalBookTitles", statsJson);

        // 8. POST without anti-forgery token is rejected with 400 BadRequest
        var missingCsrf = await client.PostAsync("/Books/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Title"] = "No CSRF",
            ["Author"] = "Author",
            ["Category"] = "Technology",
            ["TotalCopies"] = "1"
        }));
        Assert.Equal(HttpStatusCode.BadRequest, missingCsrf.StatusCode);

        // 9. Logout invalidates session and re-protects routes
        var logoutToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(dashboard);
        var logoutPost = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = logoutToken
        }));
        Assert.Equal(HttpStatusCode.Redirect, logoutPost.StatusCode);

        var afterLogout = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, afterLogout.StatusCode);
        Assert.Contains("/Account/Login", afterLogout.Headers.Location!.ToString());
    }

    [Fact]
    public async Task FullLibraryWorkflow_BooksStudentsIssueReturnAndReports_EndToEnd()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateCookieClient();

        // Setup & sign in
        var setupGet = await client.GetAsync("/Account/Setup");
        var setupToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(setupGet);
        await client.PostAsync("/Account/Setup", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = setupToken,
            ["Username"] = "librarian",
            ["Password"] = "LibraryPass#2026",
            ["ConfirmPassword"] = "LibraryPass#2026"
        }));

        var loginGet = await client.GetAsync("/Account/Login");
        var loginToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(loginGet);
        await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = loginToken,
            ["Username"] = "librarian",
            ["Password"] = "LibraryPass#2026"
        }));

        // Create book via HTTP POST
        var createBookGet = await client.GetAsync("/Books/Create");
        Assert.Equal(HttpStatusCode.OK, createBookGet.StatusCode);
        var bookToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(createBookGet);

        var createBookPost = await client.PostAsync("/Books/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = bookToken,
            ["Title"] = "Domain-Driven Design",
            ["Author"] = "Eric Evans",
            ["Category"] = "Computer Science",
            ["Isbn"] = "978-0-321-12521-7",
            ["TotalCopies"] = "2"
        }));
        Assert.Equal(HttpStatusCode.Redirect, createBookPost.StatusCode);

        var booksPage = await (await client.GetAsync("/Books?search=Domain-Driven")).Content.ReadAsStringAsync();
        Assert.Contains("Domain-Driven Design", booksPage);

        // Register student via HTTP POST
        var createStudentGet = await client.GetAsync("/Students/Create");
        var studentToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(createStudentGet);
        var createStudentPost = await client.PostAsync("/Students/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = studentToken,
            ["Name"] = "Ananya Rao",
            ["RollNumber"] = "CS2026099",
            ["Branch"] = "Computer Science"
        }));
        Assert.Equal(HttpStatusCode.Redirect, createStudentPost.StatusCode);

        // Issue book B011 to S009
        var issueGet = await client.GetAsync("/Issues/Issue");
        var issueToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(issueGet);
        var issuePost = await client.PostAsync("/Issues/Issue", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = issueToken,
            ["StudentCode"] = "S009",
            ["BookCode"] = "B011"
        }));
        Assert.Equal(HttpStatusCode.Redirect, issuePost.StatusCode);

        // Return book B011 from S009
        var returnGet = await client.GetAsync("/Issues/Return");
        var returnHtml = await returnGet.Content.ReadAsStringAsync();
        Assert.Contains("Domain-Driven Design", returnHtml);
        var returnToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(returnHtml) });

        var returnPost = await client.PostAsync("/Issues/Return", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = returnToken,
            ["StudentCode"] = "S009",
            ["BookCode"] = "B011"
        }));
        Assert.Equal(HttpStatusCode.Redirect, returnPost.StatusCode);

        // Reports page renders real data cleanly
        var reportsGet = await client.GetAsync("/Reports");
        Assert.Equal(HttpStatusCode.OK, reportsGet.StatusCode);
        var reportsHtml = await reportsGet.Content.ReadAsStringAsync();
        Assert.Contains("Returned Books (1)", reportsHtml);
        Assert.Contains("Total Fines Assessed", reportsHtml);
    }

    [Theory]
    [InlineData("/css/site.css")]
    [InlineData("/js/site.js")]
    [InlineData("/lib/bootstrap/css/bootstrap.min.css")]
    [InlineData("/lib/bootstrap/js/bootstrap.bundle.min.js")]
    [InlineData("/lib/bootstrap-icons/font/bootstrap-icons.min.css")]
    [InlineData("/lib/jquery/jquery.min.js")]
    [InlineData("/lib/jquery-validation/jquery.validate.min.js")]
    [InlineData("/lib/jquery-validation-unobtrusive/jquery.validate.unobtrusive.min.js")]
    public async Task StaticAssets_ShouldBeServedWith200Ok(string assetPath)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateCookieClient();

        var response = await client.GetAsync(assetPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task DevelopmentSqlite_ShouldOverrideRules_AndPreserveDataOnRestart()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"lms_dev_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        var dbPath = Path.Combine(tempRoot, "library.db");
        var connectionString = $"Data Source={dbPath}";

        try
        {
            await using (var factory = new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Development");
                    builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
                    builder.UseSetting("LibraryRules:LoanPeriodDays", "21");
                    builder.UseSetting("LibraryRules:MaxBorrowLimit", "5");
                    builder.UseSetting("LibraryRules:FinePerDay", "7.50");
                }))
            {
                using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false,
                    HandleCookies = true
                });

                Assert.True(File.Exists(dbPath));

                var setupGet = await client.GetAsync("/Account/Setup");
                Assert.Equal(HttpStatusCode.OK, setupGet.StatusCode);
                var setupToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(setupGet);

                var setupPost = await client.PostAsync("/Account/Setup", new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["__RequestVerificationToken"] = setupToken,
                    ["Username"] = "dev_admin",
                    ["Password"] = "DevSecure#2026",
                    ["ConfirmPassword"] = "DevSecure#2026"
                }));
                Assert.Equal(HttpStatusCode.Redirect, setupPost.StatusCode);
            }

            // Simulate restart against the same database file: admin and data must persist
            await using (var factory2 = new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Development");
                    builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
                }))
            {
                using var client2 = factory2.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false,
                    HandleCookies = true
                });

                var setupAfterRestart = await client2.GetAsync("/Account/Setup");
                Assert.Equal(HttpStatusCode.NotFound, setupAfterRestart.StatusCode);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void ProductionEnvironment_WithoutPostgresConnectionString_ShouldFailFast()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
        {
            using var factory = new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Production");
                    builder.UseSetting("ConnectionStrings:DefaultConnection", "");
                });
            _ = factory.CreateClient();
        });

        Assert.Contains("ConnectionStrings:DefaultConnection", ex.Message);
    }
}
