using Microsoft.AspNetCore.Mvc;
using PrintY.PrinterManager.Infrastructure.Interfaces;

namespace PrintY.PrinterManager.Controllers
{
    public class PrintersController : ApiControllerBase
    {   
        public PrintersController()
        {
        }

        [HttpPut]
        public IActionResult AddPrinter()
        {
            return Ok();
        }
    }
}
