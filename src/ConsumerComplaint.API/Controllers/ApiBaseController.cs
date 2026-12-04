using System.Security.Claims;
using ConsumerComplaint.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.API.Controllers;

[ApiController]
[IgnoreAntiforgeryToken]
public abstract class ApiBaseController : ControllerBase
{
    protected string CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    protected IReadOnlyList<string> CurrentUserRoles =>
        User.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct().ToList();

    protected string? CorrelationId =>
        HttpContext.Items["CorrelationId"]?.ToString();

    protected ActionResult<ApiResponse<T>> OkEnvelope<T>(T data, string message = "Success")
        => Ok(ApiResponse<T>.Ok(data, message, CorrelationId));

    protected ActionResult<ApiResponse<T>> CreatedEnvelope<T>(string actionName, object routeValues, T data, string message = "Created")
        => CreatedAtAction(actionName, routeValues, ApiResponse<T>.Ok(data, message, CorrelationId));
}
