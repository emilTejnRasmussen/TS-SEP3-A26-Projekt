using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Interface;
using WebApi.Authentication;

namespace UserAPI.Controller;

[Route("api/v1/events")]
public class ParticipationController(
    IParticipationService participationService) : ApiControllerBase
{
    [Authorize]
    [HttpPost("{eventId:long}/join")]
    public async Task<IActionResult> Join([FromRoute] long eventId)
    {
        var userId = User.GetUserId();

        var response = await participationService.JoinAsync(eventId, userId);

        return Ok(response);
    }

    [Authorize]
    [HttpPost("{eventId:long}/cancel")]
    public async Task<IActionResult> Cancel([FromRoute] long eventId)
    {
        var userId = User.GetUserId();

        var response = await participationService.CancelAsync(eventId, userId);

        return Ok(response);
    }
}