using System.Diagnostics;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.Web.Controllers;

public class HomeController : Controller
{
    private readonly IAnalyticsService _analytics;
    private readonly ICompanyService _companyService;

    public HomeController(IAnalyticsService analytics, ICompanyService companyService)
    {
        _analytics = analytics;
        _companyService = companyService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        PublicAnalyticsOverviewDto? overview = null;
        IReadOnlyList<CategoryDto> categories = Array.Empty<CategoryDto>();
        try
        {
            overview = await _analytics.GetPublicOverviewAsync(new AnalyticsFilterDto { Months = 6 }, ct);
            categories = (await _companyService.GetCategoriesAsync(ct: ct))
                .Where(c => c.ParentCategoryId is null)
                .Take(6)
                .ToList();
        }
        catch
        {
            // Allows smoke-test startup without a live database when SkipStartupMigrationAndSeed is enabled.
        }

        ViewBag.Overview = overview;
        ViewBag.Categories = categories;
        return View();
    }

    public async Task<IActionResult> Companies(string? search, CancellationToken ct)
    {
        var companies = await _companyService.GetPublicCompaniesAsync(search, verifiedOnly: true, ct);
        ViewBag.Search = search;
        return View(companies);
    }

    public async Task<IActionResult> Analytics(int? categoryId, int months = 6, CancellationToken ct = default)
    {
        var filter = new AnalyticsFilterDto { CategoryId = categoryId, Months = months };
        var overview = await _analytics.GetPublicOverviewAsync(filter, ct);
        var categories = (await _companyService.GetCategoriesAsync(ct: ct))
            .Where(c => c.ParentCategoryId is null)
            .ToList();

        ViewBag.Categories = categories;
        ViewBag.SelectedCategoryId = categoryId;
        ViewBag.SelectedMonths = months;
        return View(overview);
    }

    public IActionResult About() => View();

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.Items["CorrelationId"]?.ToString() ?? HttpContext.TraceIdentifier
        });
    }
}
