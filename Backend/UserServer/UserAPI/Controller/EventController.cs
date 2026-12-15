using DTO.Event;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Interface;
using WebApi.Authentication;

namespace UserAPI.Controller;

public class EventsController(IEventService eventService) : ApiControllerBase
{
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> AddEvent([FromBody] CreateEventRequest request)
    {
        request.HostIds = [User.GetUserId()];
        var response = await eventService.CreateEventAsync(request);

        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpGet("{eventId:long}")]
    public async Task<IActionResult> GetEventById([FromRoute] long eventId)
    {
        long? currentUserId = User.Identity?.IsAuthenticated == true
            ? User.GetUserId()
            : null;

        var response = await eventService.GetEventByIdAsync(
            eventId,
            currentUserId);

        return Ok(response);
    }

    [HttpGet]
    public async Task<IActionResult> GetMany([FromQuery] long? hostId = null)
    {
        if (hostId is <= 0)
        {
            return BadRequest("Host ID must be positive.");
        }
        
        var response = await eventService.GetManyAsync(hostId);

        return Ok(response);
    }
    
    [HttpGet("browse")]
    public async Task<IActionResult> BrowseEvents([FromQuery] EventBrowseRequest request)
    {
        var response = await eventService.BrowseEventsAsync(request);

        return Ok(response);
    }
    
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetMyEvents()
    {
        var userId = User.GetUserId();

        var response = await eventService.GetMyEventsAsync(userId);

        return Ok(response);
    }
    
    [Authorize]
    [HttpPut("{eventId:long}")]
    public async Task<IActionResult> UpdateEvent([FromRoute] long eventId, [FromBody] UpdateEventRequest request)
    {
        var userId = User.GetUserId();

        var response = await eventService.UpdateEventAsync(
            eventId,
            userId,
            request);

        return Ok(response);
    }

    [Authorize]
    [HttpGet("joined")]
    public async Task<IActionResult> GetJoinedEvents()
    {
        var userId = User.GetUserId();

        var response = await eventService.GetJoinedEventsAsync(userId);

        return Ok(response);
    }

    [Authorize]
    [HttpGet("waitinglist")]
    public async Task<IActionResult> GetWaitingListEvents()
    {
        var userId = User.GetUserId();

        var response = await eventService.GetWaitingListEventsAsync(userId);

        return Ok(response);
    }

    [Authorize]
    [HttpPost("{eventId:long}/cancel-event")]
    public async Task<IActionResult> CancelEvent([FromRoute] long eventId)
    {
        var userId = User.GetUserId();

        var response = await eventService.CancelEventAsync(eventId, userId);

        return Ok(response);
    }
}
