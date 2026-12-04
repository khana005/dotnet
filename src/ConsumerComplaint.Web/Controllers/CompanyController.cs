using System.Security.Claims;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.Web.Controllers;

[Authorize(Roles = UserRoles.CompanyRepresentative)]
public class CompanyController : Controller
{
    private readonly ICompanyService _companyService;
    private readonly IComplaintService _complaintService;

    public CompanyController(ICompanyService companyService, IComplaintService complaintService)
    {
        _companyService = companyService;
        _complaintService = complaintService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var dashboard = await _companyService.GetCompanyDashboardAsync(CurrentUserId, ct);
        return View(dashboard);
    }

    public async Task<IActionResult> Cases(ComplaintFilterDto filter, CancellationToken ct)
    {
        filter.PageSize = Math.Clamp(filter.PageSize, 1, 50);
        var complaints = await _complaintService.GetComplaintsAsync(
            filter,
            CurrentUserId,
            [UserRoles.CompanyRepresentative],
            ct);
        return View(complaints);
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
}
