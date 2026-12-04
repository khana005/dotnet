using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Enums;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.API.Controllers;

[Route("api/v1/complaints")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}")]
public class ComplaintsApiController : ApiBaseController
{
    private readonly IComplaintService _complaintService;

    public ComplaintsApiController(IComplaintService complaintService)
    {
        _complaintService = complaintService;
    }

    [HttpPost]
    [Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Roles = UserRoles.Consumer)]
    [ProducesResponseType(typeof(ApiResponse<ComplaintDetailDto>), 201)]
    public async Task<ActionResult<ApiResponse<ComplaintDetailDto>>> Create([FromBody] CreateComplaintDto dto, CancellationToken ct)
    {
        var created = await _complaintService.CreateComplaintAsync(CurrentUserId, dto, null, ct);
        return CreatedEnvelope(nameof(GetById), new { id = created.Id }, created, "Complaint submitted successfully.");
    }

    [HttpGet("my")]
    [Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Roles = UserRoles.Consumer)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ComplaintSummaryDto>>), 200)]
    public async Task<ActionResult<ApiResponse<PagedResult<ComplaintSummaryDto>>>> GetMy([FromQuery] ComplaintFilterDto filter, CancellationToken ct)
    {
        var result = await _complaintService.GetConsumerComplaintsAsync(CurrentUserId, filter, ct);
        return OkEnvelope(result);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ComplaintDetailDto>), 200)]
    public async Task<ActionResult<ApiResponse<ComplaintDetailDto>>> GetById(int id, CancellationToken ct)
    {
        var detail = await _complaintService.GetComplaintByIdAsync(id, CurrentUserId, CurrentUserRoles, ct);
        return OkEnvelope(detail);
    }

    [HttpGet("track/{referenceNumber}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<PublicComplaintTrackingDto>), 200)]
    public async Task<ActionResult<ApiResponse<PublicComplaintTrackingDto>>> Track(string referenceNumber, CancellationToken ct)
    {
        var tracked = await _complaintService.TrackByReferenceAsync(referenceNumber, ct);
        if (tracked is null)
            return NotFound(ApiResponse<PublicComplaintTrackingDto>.Fail($"Complaint reference '{referenceNumber}' was not found.", correlationId: CorrelationId));

        return OkEnvelope(tracked);
    }

    [HttpGet]
    [Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Roles = $"{UserRoles.Admin},{UserRoles.CompanyRepresentative}")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ComplaintSummaryDto>>), 200)]
    public async Task<ActionResult<ApiResponse<PagedResult<ComplaintSummaryDto>>>> GetAll([FromQuery] ComplaintFilterDto filter, CancellationToken ct)
    {
        var result = await _complaintService.GetComplaintsAsync(filter, CurrentUserId, CurrentUserRoles, ct);
        return OkEnvelope(result);
    }

    [HttpPut("{id:int}")]
    [Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Roles = $"{UserRoles.Admin},{UserRoles.CompanyRepresentative}")]
    [ProducesResponseType(typeof(ApiResponse<ComplaintDetailDto>), 200)]
    public async Task<ActionResult<ApiResponse<ComplaintDetailDto>>> UpdateStatus(int id, [FromBody] UpdateComplaintStatusDto dto, CancellationToken ct)
    {
        var updated = await _complaintService.UpdateStatusAsync(id, CurrentUserId, CurrentUserRoles, dto, ct);
        return OkEnvelope(updated, "Complaint status updated.");
    }

    [HttpPost("{id:int}/messages")]
    [ProducesResponseType(typeof(ApiResponse<ComplaintMessageDto>), 201)]
    public async Task<ActionResult<ApiResponse<ComplaintMessageDto>>> AddMessage(int id, [FromBody] AddComplaintMessageDto dto, CancellationToken ct)
    {
        var msg = await _complaintService.AddMessageAsync(id, CurrentUserId, CurrentUserRoles, dto, ct);
        return StatusCode(201, ApiResponse<ComplaintMessageDto>.Ok(msg, "Message added.", CorrelationId));
    }

    [HttpPost("{id:int}/escalate")]
    [ProducesResponseType(typeof(ApiResponse<ComplaintDetailDto>), 200)]
    public async Task<ActionResult<ApiResponse<ComplaintDetailDto>>> Escalate(int id, [FromBody] EscalateComplaintDto dto, CancellationToken ct)
    {
        var updated = await _complaintService.EscalateComplaintAsync(id, CurrentUserId, CurrentUserRoles, dto, ct);
        return OkEnvelope(updated, "Complaint escalated.");
    }

    [HttpPost("{id:int}/resolve")]
    [Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Roles = $"{UserRoles.Admin},{UserRoles.CompanyRepresentative}")]
    [ProducesResponseType(typeof(ApiResponse<ComplaintDetailDto>), 200)]
    public async Task<ActionResult<ApiResponse<ComplaintDetailDto>>> Resolve(int id, [FromBody] ResolveComplaintDto dto, CancellationToken ct)
    {
        var updated = await _complaintService.ResolveComplaintAsync(id, CurrentUserId, CurrentUserRoles, dto, ct);
        return OkEnvelope(updated, "Resolution recorded.");
    }

    [HttpPost("{id:int}/reopen")]
    [Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Roles = UserRoles.Consumer)]
    [ProducesResponseType(typeof(ApiResponse<ComplaintDetailDto>), 200)]
    public async Task<ActionResult<ApiResponse<ComplaintDetailDto>>> Reopen(int id, [FromBody] ReopenComplaintDto dto, CancellationToken ct)
    {
        var updated = await _complaintService.ReopenComplaintAsync(id, CurrentUserId, dto, ct);
        return OkEnvelope(updated, "Complaint reopened.");
    }

    [HttpPost("{id:int}/feedback")]
    [Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Roles = UserRoles.Consumer)]
    [ProducesResponseType(typeof(ApiResponse<ComplaintFeedbackDto>), 201)]
    public async Task<ActionResult<ApiResponse<ComplaintFeedbackDto>>> Feedback(int id, [FromBody] SubmitFeedbackDto dto, CancellationToken ct)
    {
        var fb = await _complaintService.SubmitFeedbackAsync(id, CurrentUserId, dto, ct);
        return StatusCode(201, ApiResponse<ComplaintFeedbackDto>.Ok(fb, "Feedback submitted.", CorrelationId));
    }
}
