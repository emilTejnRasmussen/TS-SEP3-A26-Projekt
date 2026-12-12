using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Interface;
using WebApi.Authentication;

namespace UserAPI.Controller;

[Authorize]
public class NotificationsController(
    INotificationService notificationService) : ApiControllerBase
{
    [HttpGet("me")]
    public async Task<IActionResult> GetMine()
    {
        var response = await notificationService.GetMyNotificationsAsync(User.GetUserId());

        return Ok(response);
    }

    [HttpGet("me/unread-count")]
    public async Task<IActionResult> GetUnreadCount()
    {
        var response = await notificationService.GetUnreadCountAsync(User.GetUserId());

        return Ok(response);
    }

    [HttpPut("{notificationId:long}/read")]
    public async Task<IActionResult> MarkAsRead([FromRoute] long notificationId)
    {
        if (notificationId <= 0)
        {
            return BadRequest(new { error = "Notification ID must be positive." });
        }

        var response = await notificationService.MarkAsReadAsync(notificationId, User.GetUserId());

        return Ok(response);
    }
}
