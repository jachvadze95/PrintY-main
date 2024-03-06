using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PrintY.Web.Controllers
{

    [ApiController]
    [Route("[controller]")]
    [Authorize]
    public class ProfileController : ControllerBase
    {
        [HttpGet(Name = "GetProfile")]
        public IActionResult Get()
        {
            return Ok(new
            {
                Name = "John Doe",
                Email = ""
            });
        }
    }
}
