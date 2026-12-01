using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers;

[Authorize]
public class BooksController : Controller
{
    private readonly IBookService _bookService;

    public BooksController(IBookService bookService)
    {
        _bookService = bookService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? filter, string? category, CancellationToken cancellationToken)
    {
        var model = await _bookService.GetCatalogAsync(search, filter, category, cancellationToken);
        return this.ViewOrPartial("Index", "_IndexContent", model, "Books");
    }

    [HttpGet]
    public IActionResult Create()
    {
        return this.ViewOrPartial(
            "Create",
            "_CreateContent",
            new BookFormViewModel { TotalCopies = 1, AvailableCopies = 1 },
            "Add Book");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _bookService.CreateAsync(model, cancellationToken);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Failed to add book.");
            return View(model);
        }

        TempData["SuccessMessage"] = $"Book '{result.Data!.Title}' added! (ID: {result.Data.BookCode})";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var book = await _bookService.GetByIdAsync(id, cancellationToken);
        if (book is null)
        {
            TempData["ErrorMessage"] = "Book not found.";
            return RedirectToAction(nameof(Index));
        }

        var model = new BookFormViewModel
        {
            Id = book.Id,
            BookCode = book.BookCode,
            Title = book.Title,
            Author = book.Author,
            Isbn = book.Isbn,
            Category = book.Category,
            Publisher = book.Publisher,
            PublicationYear = book.PublicationYear,
            TotalCopies = book.TotalCopies,
            AvailableCopies = book.AvailableCopies,
            IssuedCopies = book.IssuedCopies
        };

        return this.ViewOrPartial("Edit", "_EditContent", model, "Edit Book");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BookFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            model.Id = id;
            return View(model);
        }

        var result = await _bookService.UpdateAsync(id, model, cancellationToken);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Failed to update book.");
            model.Id = id;
            return View(model);
        }

        TempData["SuccessMessage"] = $"Book '{result.Data!.Title}' updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await _bookService.DeleteAsync(id, cancellationToken);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
        }
        else
        {
            TempData["SuccessMessage"] = $"Book '{result.Data}' removed.";
        }

        return RedirectToAction(nameof(Index));
    }
}
