using System.ComponentModel.DataAnnotations;
using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Enums;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.API.Controllers;

[Route("api/v1/admin")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Roles = UserRoles.Admin)]
public class AdminApiController : ApiBaseController
{
    private readonly IAdminService _adminService;
    private readonly ISlaEvaluationService _slaEvaluation;

    public AdminApiController(IAdminService adminService, ISlaEvaluationService slaEvaluation)
    {
        _adminService = adminService;
        _slaEvaluation = slaEvaluation;
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<ApiResponse<AdminDashboardDto>>> Dashboard(CancellationToken ct)
    {
        var data = await _adminService.GetAdminDashboardAsync(ct);
        return OkEnvelope(data);
    }

    [HttpGet("escalations")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EscalationHistoryDto>>>> Escalations([FromQuery] int take = 50, CancellationToken ct = default)
    {
        var data = await _adminService.GetEscalationHistoryAsync(Math.Clamp(take, 1, 200), ct);
        return OkEnvelope(data);
    }

    [HttpPut("complaints/{id:int}/assign")]
    public async Task<ActionResult<ApiResponse<object>>> AssignComplaint(int id, [FromBody] AssignComplaintApiRequest request, CancellationToken ct)
    {
        await _adminService.AssignComplaintAsync(id, request.AssignAdminUserId, request.AssignRepresentativeId, CurrentUserId, ct);
        return OkEnvelope<object>(new { ComplaintId = id }, "Complaint assigned successfully.");
    }

    [HttpGet("sla-policies")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SlaPolicyDto>>>> GetSlaPolicies(CancellationToken ct)
    {
        var policies = await _adminService.GetSlaPoliciesAsync(ct);
        return OkEnvelope(policies);
    }

    [HttpPut("sla-policies/{id:int}")]
    public async Task<ActionResult<ApiResponse<SlaPolicyDto>>> UpdateSlaPolicy(int id, [FromBody] UpdateSlaPolicyDto dto, CancellationToken ct)
    {
        var updated = await _adminService.UpdateSlaPolicyAsync(id, dto, CurrentUserId, ct);
        return OkEnvelope(updated, "SLA policy updated.");
    }

    [HttpPost("sla-scan")]
    public async Task<ActionResult<ApiResponse<SlaScanResult>>> TriggerSlaScan(CancellationToken ct)
    {
        var result = await _slaEvaluation.EvaluateSlaAndEscalateAsync(ct);
        return OkEnvelope(result, "SLA evaluation scan executed.");
    }
}

public class AssignComplaintApiRequest
{
    [StringLength(100)]
    public string? AssignAdminUserId { get; set; }
    public int? AssignRepresentativeId { get; set; }
}
