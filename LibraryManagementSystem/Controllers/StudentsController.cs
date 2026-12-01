using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers;

[Authorize]
public class StudentsController : Controller
{
    private readonly IStudentService _studentService;

    public StudentsController(IStudentService studentService)
    {
        _studentService = studentService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, CancellationToken cancellationToken)
    {
        var model = await _studentService.GetStudentsAsync(search, cancellationToken);
        return this.ViewOrPartial("Index", "_IndexContent", model, "Students");
    }

    [HttpGet]
    public IActionResult Create()
    {
        return this.ViewOrPartial("Create", "_CreateContent", new StudentFormViewModel(), "Register Student");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StudentFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _studentService.CreateAsync(model, cancellationToken);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Failed to register student.");
            return View(model);
        }

        TempData["SuccessMessage"] = $"Student '{result.Data!.Name}' registered! (ID: {result.Data.StudentCode})";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var student = await _studentService.GetByIdAsync(id, cancellationToken);
        if (student is null)
        {
            TempData["ErrorMessage"] = "Student not found.";
            return RedirectToAction(nameof(Index));
        }

        var model = new StudentFormViewModel
        {
            Id = student.Id,
            StudentCode = student.StudentCode,
            Name = student.Name,
            RollNumber = student.RollNumber,
            Branch = student.Branch,
            Email = student.Email
        };

        return this.ViewOrPartial("Edit", "_EditContent", model, "Edit Student");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, StudentFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            model.Id = id;
            return View(model);
        }

        var result = await _studentService.UpdateAsync(id, model, cancellationToken);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Failed to update student.");
            model.Id = id;
            return View(model);
        }

        TempData["SuccessMessage"] = $"Student '{result.Data!.Name}' updated.";
        return RedirectToAction(nameof(Details), new { id = result.Data.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var model = await _studentService.GetDetailsAsync(id, cancellationToken: cancellationToken);
        if (model is null)
        {
            TempData["ErrorMessage"] = "Student not found.";
            return RedirectToAction(nameof(Index));
        }

        return this.ViewOrPartial("Details", "_DetailsContent", model, "Student Profile", model.Name);
    }
}
