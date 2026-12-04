using System.Diagnostics;
using ConsumerComplaint.Application.Interfaces;

namespace ConsumerComplaint.Web.Middleware;

/// <summary>
/// Request telemetry and SLA context middleware.
/// Reads lightweight singleton state populated by SlaEscalationBackgroundService without blocking HTTP requests on DB polling.
/// </summary>
public class SlaMonitoringMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<SlaMonitoringMiddleware> _logger;

    public SlaMonitoringMiddleware(RequestDelegate next, ILogger<SlaMonitoringMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ISlaMonitorState slaState)
    {
        var correlationId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
            correlationId = Guid.NewGuid().ToString("N")[..16];

        context.Items["CorrelationId"] = correlationId;
        context.Items["SlaEngineStatus"] = slaState.EngineStatus;
        context.Items["SlaLastScanUtc"] = slaState.LastScanUtc;
        context.Items["SlaActiveOverdue"] = slaState.LastOverdueCount;

        var sw = Stopwatch.StartNew();

        context.Response.OnStarting(() =>
        {
            sw.Stop();
            context.Response.Headers["X-Correlation-ID"] = correlationId;
            context.Response.Headers["X-Response-Time-Ms"] = sw.ElapsedMilliseconds.ToString();
            context.Response.Headers["X-SLA-Engine-Status"] = slaState.EngineStatus;
            if (slaState.LastScanUtc.HasValue)
                context.Response.Headers["X-SLA-Last-Scan-Utc"] = slaState.LastScanUtc.Value.ToString("O");
            context.Response.Headers["X-SLA-Active-Overdue"] = slaState.LastOverdueCount.ToString();
            return Task.CompletedTask;
        });

        using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await _next(context);
        }
    }
}
