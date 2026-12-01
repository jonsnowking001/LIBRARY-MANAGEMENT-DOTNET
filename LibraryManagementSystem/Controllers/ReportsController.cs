using LibraryManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers;

[Authorize]
public class ReportsController : Controller
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = await _reportService.GetReportsAsync(cancellationToken: cancellationToken);
        return this.ViewOrPartial("Index", "_IndexContent", model, "Reports");
    }
}

[Authorize]
[ApiController]
[Route("api/stats")]
public class StatsApiController : ControllerBase
{
    private readonly IReportService _reportService;

    public StatsApiController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet]
    public async Task<IActionResult> GetStats(CancellationToken cancellationToken)
    {
        var stats = await _reportService.GetStatsAsync(cancellationToken: cancellationToken);
        return Ok(stats);
    }
}
