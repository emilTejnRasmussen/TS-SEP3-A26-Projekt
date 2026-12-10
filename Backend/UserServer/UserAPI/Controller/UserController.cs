using Microsoft.AspNetCore.Mvc;
using Service.Interface;
using Microsoft.AspNetCore.Authorization;

namespace UserAPI.Controller;

[Authorize]
public class UsersController(IUserService userService) : ApiControllerBase
{
    [HttpGet("{userId:long}")]
    public async Task<IActionResult> GetSingleAsync([FromRoute] long userId)
    {
        var response = await userService.GetUserByIdAsync(userId);

        return Ok(response);
    }
}