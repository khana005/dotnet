using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.API.Controllers;

[Route("api/v1/analytics")]
[AllowAnonymous]
public class AnalyticsApiController : ApiBaseController
{
    private readonly IAnalyticsService _analytics;

    public AnalyticsApiController(IAnalyticsService analytics)
    {
        _analytics = analytics;
    }

    [HttpGet("overview")]
    public async Task<ActionResult<ApiResponse<PublicAnalyticsOverviewDto>>> Overview([FromQuery] AnalyticsFilterDto filter, CancellationToken ct)
    {
        var data = await _analytics.GetPublicOverviewAsync(filter, ct);
        return OkEnvelope(data);
    }

    [HttpGet("trends")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MonthlyTrendPointDto>>>> Trends([FromQuery] AnalyticsFilterDto filter, CancellationToken ct)
    {
        var data = await _analytics.GetMonthlyTrendsAsync(filter, ct);
        return OkEnvelope(data);
    }

    [HttpGet("categories")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CategoryStatsDto>>>> Categories([FromQuery] AnalyticsFilterDto filter, CancellationToken ct)
    {
        var data = await _analytics.GetCategoryStatsAsync(filter, ct);
        return OkEnvelope(data);
    }

    [HttpGet("companies")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CompanyComparisonDto>>>> Companies([FromQuery] AnalyticsFilterDto filter, CancellationToken ct)
    {
        var data = await _analytics.GetCompanyComparisonAsync(filter, ct);
        return OkEnvelope(data);
    }
}
