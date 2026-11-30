using System.Security.Claims;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers;

[AllowAnonymous]
public class AccountController : Controller
{
    private readonly IAdminAuthService _authService;

    public AccountController(IAdminAuthService authService)
    {
        _authService = authService;
    }

    [HttpGet]
    public async Task<IActionResult> Login(string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Dashboard");
        }

        if (!await _authService.HasAnyAdminAsync(cancellationToken))
        {
            return RedirectToAction(nameof(Setup));
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken = default)
    {
        if (!await _authService.HasAnyAdminAsync(cancellationToken))
        {
            return RedirectToAction(nameof(Setup));
        }

        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Invalid username or password.";
            return View(model);
        }

        var admin = await _authService.AuthenticateAsync(model.Username, model.Password, cancellationToken);
        if (admin is null)
        {
            TempData["ErrorMessage"] = "Invalid username or password.";
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return View(new LoginViewModel { Username = model.Username, ReturnUrl = model.ReturnUrl });
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, admin.Id.ToString()),
            new(ClaimTypes.Name, admin.Username),
            new(ClaimTypes.GivenName, admin.DisplayName ?? admin.Username),
            new(ClaimTypes.Role, "Administrator")
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = true
            });

        TempData["SuccessMessage"] = $"Welcome back, {admin.DisplayName ?? admin.Username}.";

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Dashboard");
    }

    [HttpGet]
    public async Task<IActionResult> Setup(CancellationToken cancellationToken = default)
    {
        if (await _authService.HasAnyAdminAsync(cancellationToken))
        {
            return RedirectToAction(nameof(Login));
        }

        return View(new SetupAdminViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Setup(SetupAdminViewModel model, CancellationToken cancellationToken = default)
    {
        if (await _authService.HasAnyAdminAsync(cancellationToken))
        {
            return RedirectToAction(nameof(Login));
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _authService.CreateAdminAsync(model.Username, model.Password, model.DisplayName, cancellationToken);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create administrator.");
            return View(model);
        }

        TempData["SuccessMessage"] = $"Administrator account '{result.Data!.Username}' created. Please sign in.";
        return RedirectToAction(nameof(Login));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["SuccessMessage"] = "You have been signed out.";
        return RedirectToAction(nameof(Login));
    }
}
