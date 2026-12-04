using System.Security.Claims;
using ConsumerComplaint.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.Web.Controllers;

[Authorize]
public class NotificationsController : Controller
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    public async Task<IActionResult> Index(bool unreadOnly = false, CancellationToken ct = default)
    {
        ViewBag.UnreadCount = await _notificationService.GetUnreadCountAsync(CurrentUserId, ct);
        ViewBag.UnreadOnly = unreadOnly;
        var notifications = await _notificationService.GetUserNotificationsAsync(CurrentUserId, unreadOnly, take: 100, ct);
        return View(notifications);
    }

    [HttpPost]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
    {
        await _notificationService.MarkAsReadAsync(id, CurrentUserId, ct);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await _notificationService.MarkAllAsReadAsync(CurrentUserId, ct);
        TempData["Success"] = "All notifications marked as read.";
        return RedirectToAction(nameof(Index));
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
}
