using System.Text.Json;
using ConsumerComplaint.Application.Common;
using ConsumerComplaint.Domain.Exceptions;

namespace ConsumerComplaint.Web.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            var correlationId = context.Items["CorrelationId"]?.ToString() ?? Guid.NewGuid().ToString("N")[..16];
            _logger.LogError(ex, "Unhandled exception for {Path} [CorrelationId={CorrelationId}]", context.Request.Path, correlationId);

            var (statusCode, clientMessage) = ex switch
            {
                NotFoundException => (StatusCodes.Status404NotFound, ex.Message),
                UnauthorizedDomainException => (StatusCodes.Status403Forbidden, ex.Message),
                InvalidStatusTransitionException => (StatusCodes.Status409Conflict, ex.Message),
                DomainException => (StatusCodes.Status400BadRequest, ex.Message),
                _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred while processing your request. Reference ID: " + correlationId)
            };

            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = statusCode;
                context.Response.ContentType = "application/json";
                var payload = ApiResponse<object>.Fail(clientMessage, new[] { clientMessage }, correlationId);
                await context.Response.WriteAsync(JsonSerializer.Serialize(payload, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                }));
            }
            else
            {
                context.Response.StatusCode = statusCode;
                context.Items["ErrorMessage"] = clientMessage;
                context.Items["CorrelationId"] = correlationId;
                context.Request.Path = "/Home/Error";
                await _next(context);
            }
        }
    }
}
