using Microsoft.AspNetCore.Mvc;

namespace RentHub.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new
        {
            Status = "Healthy",
            Message = "RentHub API is running"
        });
    }
}