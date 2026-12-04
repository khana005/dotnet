using System.Security.Claims;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.Web.Controllers;

[Authorize(Roles = UserRoles.Admin)]
public class AdminController : Controller
{
    private readonly IAdminService _adminService;
    private readonly IComplaintService _complaintService;
    private readonly ISlaEvaluationService _slaEvaluation;
    private readonly IExportService _exportService;

    public AdminController(
        IAdminService adminService,
        IComplaintService complaintService,
        ISlaEvaluationService slaEvaluation,
        IExportService exportService)
    {
        _adminService = adminService;
        _complaintService = complaintService;
        _slaEvaluation = slaEvaluation;
        _exportService = exportService;
    }

    public async Task<IActionResult> Index(ComplaintFilterDto filter, CancellationToken ct)
    {
        filter.PageSize = Math.Clamp(filter.PageSize, 1, 50);
        var dashboard = await _adminService.GetAdminDashboardAsync(ct);
        var complaints = await _complaintService.GetComplaintsAsync(filter, CurrentUserId, [UserRoles.Admin], ct);
        return View(new Models.AdminDashboardViewModel
        {
            Dashboard = dashboard,
            Complaints = complaints
        });
    }

    [HttpPost]
    public async Task<IActionResult> TriggerSlaScan(CancellationToken ct)
    {
        var result = await _slaEvaluation.EvaluateSlaAndEscalateAsync(ct);
        TempData["Success"] = $"SLA scan complete: {result.EvaluatedCount} evaluated, {result.WarningsSent} warnings, {result.EscalationsTriggered} escalations triggered.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv(ComplaintFilterDto filter, CancellationToken ct)
    {
        filter.PageSize = 100;
        var complaints = await _complaintService.GetComplaintsAsync(filter, CurrentUserId, [UserRoles.Admin], ct);
        var csv = _exportService.ExportComplaintsToCsv(complaints.Items);
        return File(csv, "text/csv", $"AllComplaints-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet]
    public async Task<IActionResult> Companies(CancellationToken ct)
    {
        var companies = await _adminService.GetAllCompaniesForAdminAsync(ct);
        return View(companies);
    }

    [HttpPost]
    public async Task<IActionResult> VerifyCompany(int companyId, bool isVerified, CancellationToken ct)
    {
        await _adminService.VerifyCompanyAsync(companyId, CurrentUserId, isVerified, ct);
        TempData["Success"] = isVerified ? "Company account verified." : "Company verification revoked.";
        return RedirectToAction(nameof(Companies));
    }

    [HttpGet]
    public async Task<IActionResult> Users(string? search, string? role, int page = 1, CancellationToken ct = default)
    {
        ViewBag.Search = search;
        ViewBag.Role = role;
        var users = await _adminService.GetUsersAsync(search, role, page, 25, ct);
        return View(users);
    }

    [HttpPost]
    public async Task<IActionResult> ToggleSuspension(string userId, bool suspend, CancellationToken ct)
    {
        try
        {
            await _adminService.ToggleUserSuspensionAsync(userId, CurrentUserId, suspend, ct);
            TempData["Success"] = suspend ? "User account suspended." : "User account reactivated.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Users));
    }

    [HttpGet]
    public async Task<IActionResult> SlaPolicies(CancellationToken ct)
    {
        var policies = await _adminService.GetSlaPoliciesAsync(ct);
        return View(policies);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateSlaPolicy(int id, UpdateSlaPolicyDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Please provide valid SLA policy thresholds.";
            return RedirectToAction(nameof(SlaPolicies));
        }

        await _adminService.UpdateSlaPolicyAsync(id, dto, CurrentUserId, ct);
        TempData["Success"] = "SLA policy updated.";
        return RedirectToAction(nameof(SlaPolicies));
    }

    [HttpGet]
    public async Task<IActionResult> AuditLogs(string? entityType, string? search, int page = 1, CancellationToken ct = default)
    {
        ViewBag.EntityType = entityType;
        ViewBag.Search = search;
        var logs = await _adminService.GetAuditLogsAsync(entityType, search, page, 30, ct);
        return View(logs);
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
}
