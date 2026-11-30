using LibraryManagementSystem.Configuration;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Configuration
builder.Services.Configure<LibraryRulesOptions>(
    builder.Configuration.GetSection(LibraryRulesOptions.SectionName));

// Database
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=library.db";
builder.Services.AddDbContext<LibraryDbContext>(options =>
    options.UseSqlite(connectionString));

// Reverse proxy support (preserve original host behind nginx/Cloud Run)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedHost | ForwardedHeaders.XForwardedFor;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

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
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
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
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.SuppressXFrameOptionsHeader = true;
});

builder.Services.Configure<CookiePolicyOptions>(options =>
{
    options.OnAppendCookie = ctx =>
    {
        var host = ctx.Context.Request.Host.Host;
        if (!string.IsNullOrEmpty(host) &&
            !host.Equals("localhost", StringComparison.OrdinalIgnoreCase) &&
            !host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase))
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

app.UseStaticFiles();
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

    using var scope = services.CreateScope();
    var authService = scope.ServiceProvider.GetRequiredService<IAdminAuthService>();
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

public partial class Program { }
