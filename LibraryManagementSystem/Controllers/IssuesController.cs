using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers;

[Authorize]
public class IssuesController : Controller
{
    private readonly ICirculationService _circulationService;

    public IssuesController(ICirculationService circulationService)
    {
        _circulationService = circulationService;
    }

    [HttpGet]
    public async Task<IActionResult> Issue(CancellationToken cancellationToken)
    {
        var model = await _circulationService.GetIssuePageDataAsync(cancellationToken);
        return this.ViewOrPartial("Issue", "_IssueContent", model, "Issue Book");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Issue(IssueBookViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            var pageData = await _circulationService.GetIssuePageDataAsync(cancellationToken);
            pageData.StudentCode = model.StudentCode;
            pageData.BookCode = model.BookCode;
            return View(pageData);
        }

        var result = await _circulationService.IssueBookAsync(model.StudentCode, model.BookCode, cancellationToken: cancellationToken);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            return RedirectToAction(nameof(Issue));
        }

        var record = result.Data!;
        TempData["SuccessMessage"] = $"Book issued (Record {record.RecordCode}). Due date: {record.DueDate:yyyy-MM-dd}.";
        return RedirectToAction(nameof(Issue));
    }

    [HttpGet]
    public async Task<IActionResult> Return(CancellationToken cancellationToken)
    {
        var model = await _circulationService.GetReturnPageDataAsync(cancellationToken: cancellationToken);
        return this.ViewOrPartial("Return", "_ReturnContent", model, "Return Book");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(ReturnBookViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            var pageData = await _circulationService.GetReturnPageDataAsync(cancellationToken: cancellationToken);
            pageData.StudentCode = model.StudentCode;
            pageData.BookCode = model.BookCode;
            return View(pageData);
        }

        var result = await _circulationService.ReturnBookAsync(model.StudentCode, model.BookCode, cancellationToken: cancellationToken);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            return RedirectToAction(nameof(Return));
        }

        var receipt = result.Data!;
        var fineText = receipt.FinalizedFine > 0m
            ? $" Fine assessed: ₹{receipt.FinalizedFine:F2}."
            : " Returned on time — no fine.";
        TempData["SuccessMessage"] = $"'{receipt.BookTitle}' returned by {receipt.StudentName}.{fineText}";
        return RedirectToAction(nameof(Return));
    }
}
