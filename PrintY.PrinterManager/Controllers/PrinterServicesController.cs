using Microsoft.AspNetCore.Mvc;

namespace PrintY.PrinterManager.Controllers
{
    public class PrinterServicesController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
