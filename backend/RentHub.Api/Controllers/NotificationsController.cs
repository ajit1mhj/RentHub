using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentHub.Application.DTOs.Notifications;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(
        INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    // GET: api/notifications

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] NotificationQueryDto query,
        CancellationToken cancellationToken)
    {
        var result = await _notificationService.GetAllAsync(
            query,
            cancellationToken);

        if (result == null)
        {
            return Unauthorized();
        }

        return Ok(result);
    }

    // GET: api/notifications/unread-count

    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount(
        CancellationToken cancellationToken)
    {
        var count =
            await _notificationService.GetUnreadCountAsync(
                cancellationToken);

        if (count == null)
        {
            return Unauthorized();
        }

        return Ok(new
        {
            unreadCount = count.Value
        });
    }

    // PATCH: api/notifications/{id}/read-status

    [HttpPatch("{id:guid}/read-status")]
    public async Task<IActionResult> UpdateReadStatus(
        Guid id,
        UpdateNotificationStatusDto request,
        CancellationToken cancellationToken)
    {
        var result =
            await _notificationService.UpdateReadStatusAsync(
                id,
                request.IsRead!.Value,
                cancellationToken);

        if (result == null)
        {
            return Unauthorized();
        }

        if (!result.Value)
        {
            return NotFound(new
            {
                message = "Notification not found."
            });
        }

        return NoContent();
    }

    // PATCH: api/notifications/read-all

    [HttpPatch("read-all")]
    public async Task<IActionResult> MarkAllAsRead(
        CancellationToken cancellationToken)
    {
        var result =
            await _notificationService.MarkAllAsReadAsync(
                cancellationToken);

        if (result == null)
        {
            return Unauthorized();
        }

        return Ok(new
        {
            updatedCount = result.Value
        });
    }
}