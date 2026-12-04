using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ConsumerComplaint.API.Controllers;

[Route("api/v1/auth")]
public class AuthApiController : ApiBaseController
{
    private readonly IAuthService _authService;

    public AuthApiController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), 201)]
    public async Task<ActionResult<ApiResponse<AuthResponseDto>>> Register([FromBody] RegisterRequestDto dto, CancellationToken ct)
    {
        var result = await _authService.RegisterConsumerAsync(dto, ct);
        return StatusCode(201, ApiResponse<AuthResponseDto>.Ok(result, "Registration successful.", CorrelationId));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), 200)]
    public async Task<ActionResult<ApiResponse<AuthResponseDto>>> Login([FromBody] LoginRequestDto dto, CancellationToken ct)
    {
        var result = await _authService.LoginAsync(dto, ct);
        return OkEnvelope(result, "Authentication successful.");
    }

    [HttpGet("me")]
    [Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}")]
    public ActionResult<ApiResponse<object>> Me()
    {
        return OkEnvelope<object>(new
        {
            UserId = CurrentUserId,
            Email = User.Identity?.Name,
            Roles = CurrentUserRoles
        });
    }
}
