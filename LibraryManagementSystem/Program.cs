using System.Diagnostics;
using LibraryManagementSystem.Configuration;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var cwdWebRoot = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
var baseWebRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
var appOptions = !Directory.Exists(cwdWebRoot) && Directory.Exists(baseWebRoot)
    ? new WebApplicationOptions { Args = args, WebRootPath = baseWebRoot }
    : new WebApplicationOptions { Args = args };

var builder = WebApplication.CreateBuilder(appOptions);

// Configuration
builder.Services.Configure<LibraryRulesOptions>(
    builder.Configuration.GetSection(LibraryRulesOptions.SectionName));

// Database (PostgreSQL in production via ConnectionStrings__DefaultConnection; SQLite allowed for development/tests)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string 'ConnectionStrings:DefaultConnection' is not configured. " +
        "Set ConnectionStrings__DefaultConnection to a PostgreSQL connection string.");
}

if (IsPostgresConnectionString(connectionString))
{
    var npgsqlConnectionString = NormalizePostgresConnectionString(connectionString);
    builder.Services.AddDbContext<LibraryDbContext, PostgresLibraryDbContext>(options =>
        options.UseNpgsql(npgsqlConnectionString));
}
else if (!builder.Environment.IsProduction())
{
    builder.Services.AddDbContext<LibraryDbContext>(options =>
        options.UseSqlite(connectionString));
}
else
{
    throw new InvalidOperationException(
        "Production environment requires a PostgreSQL connection string in ConnectionStrings__DefaultConnection.");
}

// Reverse proxy support (preserve original host/scheme behind nginx/Cloud Run)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedHost
        | ForwardedHeaders.XForwardedFor
        | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

var cookieSecurePolicy = builder.Environment.IsDevelopment()
    ? CookieSecurePolicy.SameAsRequest
    : CookieSecurePolicy.Always;

// Authentication & Security
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.Cookie.Name = "LibraryManager.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = cookieSecurePolicy;
        options.ExpireTimeSpan = TimeSpan.FromHours(4);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnRedirectToLogin = context =>
            {
                var returnUrl = context.Request.Path + context.Request.QueryString;
                var target = string.IsNullOrEmpty(returnUrl) || returnUrl == "/"
                    ? "/Account/Login"
                    : $"/Account/Login?ReturnUrl={Uri.EscapeDataString(returnUrl)}";
                context.Response.Redirect(target);
                return Task.CompletedTask;
            },
            OnRedirectToAccessDenied = context =>
            {
                context.Response.Redirect("/Account/Login");
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.SuppressXFrameOptionsHeader = true;
});

builder.Services.Configure<CookiePolicyOptions>(options =>
{
    options.OnAppendCookie = ctx =>
    {
        var request = ctx.Context.Request;
        var host = request.Host.Host;
        var isCloudRunPreview = !string.IsNullOrEmpty(host) &&
            host.EndsWith(".run.app", StringComparison.OrdinalIgnoreCase);
        var isHttpsIframe = request.IsHttps &&
            request.Headers.TryGetValue("Sec-Fetch-Dest", out var fetchDest) &&
            string.Equals(fetchDest.ToString(), "iframe", StringComparison.OrdinalIgnoreCase);

        if (isCloudRunPreview || isHttpsIframe)
        {
            ctx.CookieOptions.SameSite = SameSiteMode.None;
            ctx.CookieOptions.Secure = true;
        }
    };
});

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

// Performance: Response compression (Gzip/Brotli) for text, json, html, css, js
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});

// Application Services
builder.Services.AddScoped<IPasswordHasher<AdminUser>, PasswordHasher<AdminUser>>();
builder.Services.AddScoped<ILibraryIdGenerator, LibraryIdGenerator>();
builder.Services.AddScoped<IFineService, FineService>();
builder.Services.AddScoped<IAdminAuthService, AdminAuthService>();
builder.Services.AddScoped<IBookService, BookService>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<ICirculationService, CirculationService>();
builder.Services.AddScoped<IReportService, ReportService>();

var app = builder.Build();

// Performance & Diagnostics: Response timing headers
app.Use(async (context, next) =>
{
    var sw = Stopwatch.StartNew();
    context.Response.OnStarting(() =>
    {
        sw.Stop();
        context.Response.Headers["X-Response-Time-Ms"] = sw.ElapsedMilliseconds.ToString();
        context.Response.Headers["Server-Timing"] = $"total;dur={sw.ElapsedMilliseconds}";
        return Task.CompletedTask;
    });
    await next();
});

// Apply EF Core migrations safely (never EnsureDeleted) and seed catalog idempotently
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
    if (db.Database.IsRelational())
    {
        await db.Database.MigrateAsync();
    }
    await DbInitializer.SeedSampleCatalogAsync(db);
}

// CLI subcommand: dotnet run -- create-admin [--username <name> --password <pass>]
if (args.Length > 0 && string.Equals(args[0], "create-admin", StringComparison.OrdinalIgnoreCase))
{
    return await HandleCreateAdminCliAsync(app.Services, args);
}

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseResponseCompression();

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var path = ctx.Context.Request.Path.Value ?? string.Empty;
        if (path.StartsWith("/lib/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/css/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/js/", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".woff2", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".woff", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
        }
    }
});
app.UseCookiePolicy();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.Run();
return 0;

static async Task<int> HandleCreateAdminCliAsync(IServiceProvider services, string[] args)
{
    string? username = null;
    string? password = null;
    var allowAdditional = false;

    for (var i = 1; i < args.Length; i++)
    {
        if (args[i] == "--username" && i + 1 < args.Length)
        {
            username = args[++i];
        }
        else if (args[i] == "--password" && i + 1 < args.Length)
        {
            password = args[++i];
        }
        else if (args[i] == "--allow-additional")
        {
            allowAdditional = true;
        }
    }

    using var scope = services.CreateScope();
    var authService = scope.ServiceProvider.GetRequiredService<IAdminAuthService>();

    if (!allowAdditional && await authService.HasAnyAdminAsync())
    {
        Console.Error.WriteLine("Error: An administrator account already exists. Pass --allow-additional to explicitly create another administrator.");
        return 1;
    }

    if (string.IsNullOrWhiteSpace(username))
    {
        Console.Write("Admin username: ");
        username = Console.ReadLine()?.Trim();
    }

    if (string.IsNullOrWhiteSpace(password))
    {
        Console.Write("Password (min 8 chars): ");
        password = ReadMaskedInput();
        Console.Write("Confirm password: ");
        var confirm = ReadMaskedInput();
        if (password != confirm)
        {
            Console.Error.WriteLine("Error: Passwords do not match.");
            return 1;
        }
    }

    var result = await authService.CreateAdminAsync(username ?? string.Empty, password ?? string.Empty);

    if (!result.Succeeded)
    {
        Console.Error.WriteLine($"Error: {result.ErrorMessage}");
        return 1;
    }

    Console.WriteLine($"Administrator '{result.Data!.Username}' created successfully.");
    return 0;
}

static string ReadMaskedInput()
{
    if (Console.IsInputRedirected)
    {
        return Console.ReadLine() ?? string.Empty;
    }

    var chars = new List<char>();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            break;
        }
        if (key.Key == ConsoleKey.Backspace && chars.Count > 0)
        {
            chars.RemoveAt(chars.Count - 1);
            Console.Write("\b \b");
        }
        else if (!char.IsControl(key.KeyChar))
        {
            chars.Add(key.KeyChar);
            Console.Write('*');
        }
    }
    return new string(chars.ToArray());
}

static bool IsPostgresConnectionString(string connectionString)
{
    var trimmed = connectionString.Trim();
    return trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
        || trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
        || trimmed.Contains("Host=", StringComparison.OrdinalIgnoreCase)
        || trimmed.Contains("Server=", StringComparison.OrdinalIgnoreCase);
}

static string NormalizePostgresConnectionString(string connectionString)
{
    var trimmed = connectionString.Trim();
    if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
        !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
    {
        return trimmed;
    }

    var uri = new Uri(trimmed);
    var userInfo = uri.UserInfo.Split(':', 2);
    var csb = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.Port > 0 ? uri.Port : 5432,
        Database = uri.AbsolutePath.TrimStart('/'),
        Username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : string.Empty,
        Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty
    };

    if (!string.IsNullOrEmpty(uri.Query))
    {
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split('=', 2);
            if (kv.Length != 2) continue;
            var key = Uri.UnescapeDataString(kv[0]);
            var val = Uri.UnescapeDataString(kv[1]);
            if (key.Equals("sslmode", StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse<SslMode>(val, ignoreCase: true, out var sslMode))
            {
                csb.SslMode = sslMode;
            }
        }
    }

    return csb.ConnectionString;
}

public partial class Program { }
