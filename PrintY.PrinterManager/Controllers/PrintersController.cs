using Microsoft.AspNetCore.Mvc;
using PrintY.PrinterManager.Infrastructure.Interfaces;

namespace PrintY.PrinterManager.Controllers
{
    [Route("Printers")]
    public class PrintersController : Controller
    {   
        public PrintersController()
        {
        }

        [HttpPut]
        public IActionResult AddPrinter()
        {
            return Ok();
        }

        public IActionResult Index()
        {
            return View();
        }
    }
}
