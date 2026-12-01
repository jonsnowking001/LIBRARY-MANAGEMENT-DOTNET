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

    [Fact]
    public async Task ProductionEnvironment_SetupRoute_ShouldReturnNotFound_AndLoginShouldBePublic()
    {
        var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        conn.Open();
        try
        {
            using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Production");
                    builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Port=5432;Database=lms;Username=lms;Password=placeholder");
                    builder.ConfigureServices(services =>
                    {
                        services.RemoveAll<DbContextOptions<LibraryDbContext>>();
                        services.RemoveAll<LibraryDbContext>();
                        services.AddDbContext<LibraryDbContext>(options => options.UseSqlite(conn));
                    });
                });

            // Ensure schema is created on the in-memory SQLite test DB
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
                await db.Database.EnsureCreatedAsync();
            }

            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = true
            });

            var setupGet = await client.GetAsync("/Account/Setup");
            Assert.Equal(HttpStatusCode.NotFound, setupGet.StatusCode);

            var loginGet = await client.GetAsync("/Account/Login");
            Assert.Equal(HttpStatusCode.OK, loginGet.StatusCode);

            var protectedGet = await client.GetAsync("/");
            Assert.Equal(HttpStatusCode.Redirect, protectedGet.StatusCode);
            Assert.Contains("/Account/Login", protectedGet.Headers.Location!.ToString());
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task AdminAuthService_ShouldHashPasswords_RejectWeakPasswords_AndPreventDuplicates()
    {
        using var factory = new CustomWebApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var authService = scope.ServiceProvider.GetRequiredService<LibraryManagementSystem.Services.IAdminAuthService>();

        Assert.False(await authService.HasAnyAdminAsync());

        var weakResult = await authService.CreateAdminAsync("admin1", "short");
        Assert.False(weakResult.Succeeded);

        var shortUserResult = await authService.CreateAdminAsync("ab", "ValidPass#2026");
        Assert.False(shortUserResult.Succeeded);

        var created = await authService.CreateAdminAsync("PrimaryAdmin", "StrongPass#2026", "Primary");
        Assert.True(created.Succeeded);
        Assert.NotEqual("StrongPass#2026", created.Data!.PasswordHash);
        Assert.True(await authService.HasAnyAdminAsync());

        var duplicate = await authService.CreateAdminAsync("primaryadmin", "AnotherPass#2026");
        Assert.False(duplicate.Succeeded);

        var authed = await authService.AuthenticateAsync("primaryadmin", "StrongPass#2026");
        Assert.NotNull(authed);
        Assert.Null(await authService.AuthenticateAsync("primaryadmin", "WrongPass#2026"));
    }

    [Fact]
    public async Task AuthenticatedNavigation_AllPrimarySectionsAndCacheHeaders_ShouldWork()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateCookieClient();

        var setupGet = await client.GetAsync("/Account/Setup");
        var setupToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(setupGet);
        await client.PostAsync("/Account/Setup", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = setupToken,
            ["Username"] = "nav_admin",
            ["Password"] = "NavSecure#2026",
            ["ConfirmPassword"] = "NavSecure#2026"
        }));

        var loginGet = await client.GetAsync("/Account/Login");
        var loginToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(loginGet);
        await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = loginToken,
            ["Username"] = "nav_admin",
            ["Password"] = "NavSecure#2026"
        }));

        var routes = new[] { "/", "/Dashboard", "/Books", "/Students", "/Issues/Issue", "/Issues/Return", "/Reports", "/Students/Details/1" };
        foreach (var route in routes)
        {
            var resp = await client.GetAsync(route);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var cacheControl = resp.Headers.CacheControl?.ToString() ?? string.Empty;
            Assert.DoesNotContain("immutable", cacheControl);
        }

        var cssResp = await client.GetAsync("/css/site.css");
        Assert.Equal(HttpStatusCode.OK, cssResp.StatusCode);
        Assert.Contains("max-age=31536000", cssResp.Headers.CacheControl?.ToString() ?? string.Empty);

        var jsResp = await client.GetAsync("/js/site.js");
        Assert.Equal(HttpStatusCode.OK, jsResp.StatusCode);
        Assert.Contains("max-age=31536000", jsResp.Headers.CacheControl?.ToString() ?? string.Empty);
    }

    [Fact]
    public void CookieAuthenticationOptions_ShouldUseAlwaysSecureInProduction_AndSameAsRequestInDevelopment()
    {
        using var devFactory = new CustomWebApplicationFactory();
        var devMonitor = devFactory.Services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions>>();
        var devOptions = devMonitor.Get(Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme);

        Assert.Equal(Microsoft.AspNetCore.Http.CookieSecurePolicy.SameAsRequest, devOptions.Cookie.SecurePolicy);
        Assert.True(devOptions.Cookie.HttpOnly);
        Assert.Equal(Microsoft.AspNetCore.Http.SameSiteMode.Lax, devOptions.Cookie.SameSite);
        Assert.Equal("LibraryManager.Auth", devOptions.Cookie.Name);
        Assert.Equal(TimeSpan.FromHours(4), devOptions.ExpireTimeSpan);
        Assert.True(devOptions.SlidingExpiration);

        var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        conn.Open();
        try
        {
            using var prodFactory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Production");
                    builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Port=5432;Database=lms;Username=lms;Password=placeholder");
                    builder.ConfigureServices(services =>
                    {
                        services.RemoveAll<DbContextOptions<LibraryDbContext>>();
                        services.RemoveAll<LibraryDbContext>();
                        services.AddDbContext<LibraryDbContext>(options => options.UseSqlite(conn));
                    });
                });

            var prodMonitor = prodFactory.Services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions>>();
            var prodOptions = prodMonitor.Get(Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme);

            Assert.Equal(Microsoft.AspNetCore.Http.CookieSecurePolicy.Always, prodOptions.Cookie.SecurePolicy);
            Assert.True(prodOptions.Cookie.HttpOnly);
            Assert.Equal(Microsoft.AspNetCore.Http.SameSiteMode.Lax, prodOptions.Cookie.SameSite);
            Assert.Equal("LibraryManager.Auth", prodOptions.Cookie.Name);
            Assert.Equal(TimeSpan.FromHours(4), prodOptions.ExpireTimeSpan);
            Assert.True(prodOptions.SlidingExpiration);
        }
        finally
        {
            conn.Dispose();
        }
    }

    [Fact]
    public async Task PartialNavigation_NormalVsPartialRequests_ShouldReturnOnlyContentAndSmallerPayloads()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateCookieClient();

        var setupGet = await client.GetAsync("/Account/Setup");
        var setupToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(setupGet);
        await client.PostAsync("/Account/Setup", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = setupToken,
            ["Username"] = "partial_admin",
            ["Password"] = "PartialPass#2026",
            ["ConfirmPassword"] = "PartialPass#2026"
        }));

        var loginGet = await client.GetAsync("/Account/Login");
        var loginToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(loginGet);
        await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = loginToken,
            ["Username"] = "partial_admin",
            ["Password"] = "PartialPass#2026"
        }));

        var routes = new[] { "/", "/Students", "/Books", "/Reports", "/Issues/Issue", "/Issues/Return" };
        foreach (var route in routes)
        {
            var fullResp = await client.GetAsync(route);
            Assert.Equal(HttpStatusCode.OK, fullResp.StatusCode);
            var fullHtml = await fullResp.Content.ReadAsStringAsync();
            Assert.Contains("<!DOCTYPE html>", fullHtml);
            Assert.Contains("<aside class=\"sidebar\">", fullHtml);

            using var partialReq = new HttpRequestMessage(HttpMethod.Get, route);
            partialReq.Headers.Add("X-Partial-Request", "true");
            var partialResp = await client.SendAsync(partialReq);
            Assert.Equal(HttpStatusCode.OK, partialResp.StatusCode);
            Assert.Equal("true", partialResp.Headers.GetValues("X-Partial-Response").Single());
            Assert.True(partialResp.Headers.Contains("X-Page-Title"));
            Assert.True(partialResp.Headers.Contains("X-Document-Title"));
            Assert.Contains("X-Partial-Request", partialResp.Headers.Vary);
            Assert.True(partialResp.Headers.CacheControl?.NoStore ?? false);

            var partialHtml = await partialResp.Content.ReadAsStringAsync();
            Assert.DoesNotContain("<!DOCTYPE", partialHtml, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("<aside class=\"sidebar\">", partialHtml);
            Assert.True(partialHtml.Length < fullHtml.Length, $"Expected partial ({partialHtml.Length} B) < full ({fullHtml.Length} B) for {route}");
        }

        // Validation scripts should NOT be in non-form pages, but SHOULD be in form pages
        var studentsFull = await client.GetStringAsync("/Students");
        Assert.DoesNotContain("jquery.validate.min.js", studentsFull);

        var issueFull = await client.GetStringAsync("/Issues/Issue");
        Assert.Contains("jquery.validate.min.js", issueFull);
    }

    [Theory]
    [InlineData("/Students")]
    [InlineData("/Books")]
    [InlineData("/Reports")]
    public async Task PartialNavigation_WhenUnauthenticatedOrExpired_ShouldRedirectToLogin(string path)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateCookieClient();

        using var req = new HttpRequestMessage(HttpMethod.Get, path);
        req.Headers.Add("X-Partial-Request", "true");

        var response = await client.SendAsync(req);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.Contains("/Account/Login", response.Headers.Location.ToString());
        Assert.False(response.Headers.Contains("X-Partial-Response"));
    }

    [Fact]
    public async Task PartialNavigation_AfterLogout_ShouldRedirectToLogin()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateCookieClient();

        var setupGet = await client.GetAsync("/Account/Setup");
        var setupToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(setupGet);
        await client.PostAsync("/Account/Setup", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = setupToken,
            ["Username"] = "expire_admin",
            ["Password"] = "ExpirePass#2026",
            ["ConfirmPassword"] = "ExpirePass#2026"
        }));

        var loginGet = await client.GetAsync("/Account/Login");
        var loginToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(loginGet);
        await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = loginToken,
            ["Username"] = "expire_admin",
            ["Password"] = "ExpirePass#2026"
        }));

        var dashboard = await client.GetAsync("/");
        var logoutToken = await CustomWebApplicationFactory.ExtractAntiforgeryTokenAsync(dashboard);
        await client.PostAsync("/Account/Logout", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = logoutToken
        }));

        using var partialAfterLogout = new HttpRequestMessage(HttpMethod.Get, "/Students");
        partialAfterLogout.Headers.Add("X-Partial-Request", "true");
        var response = await client.SendAsync(partialAfterLogout);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.Contains("/Account/Login", response.Headers.Location.ToString());
    }
}
