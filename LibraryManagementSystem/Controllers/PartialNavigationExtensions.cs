using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers;

/// <summary>
/// Helpers for serving lightweight HTML fragments to partial-navigation requests
/// while preserving full-layout rendering for standard browser requests.
/// </summary>
public static class PartialNavigationExtensions
{
    public const string PartialRequestHeader = "X-Partial-Request";
    public const string PartialResponseHeader = "X-Partial-Response";
    public const string PageTitleHeader = "X-Page-Title";
    public const string DocumentTitleHeader = "X-Document-Title";

    public static bool IsPartialRequest(this HttpRequest request)
    {
        return request.Headers.TryGetValue(PartialRequestHeader, out var value)
            && string.Equals(value.ToString(), "true", StringComparison.OrdinalIgnoreCase);
    }

    public static IActionResult ViewOrPartial(
        this Controller controller,
        string viewName,
        string partialViewName,
        object? model,
        string pageTitle,
        string? documentTitle = null)
    {
        if (!controller.Request.IsPartialRequest())
        {
            return controller.View(viewName, model);
        }

        var response = controller.Response;
        response.Headers[PartialResponseHeader] = "true";
        response.Headers[PageTitleHeader] = Uri.EscapeDataString(pageTitle);
        response.Headers[DocumentTitleHeader] = Uri.EscapeDataString($"{documentTitle ?? pageTitle} — Library Manager");
        response.Headers["Vary"] = PartialRequestHeader;
        response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";

        return controller.PartialView(partialViewName, model);
    }
}
