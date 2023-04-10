using Microsoft.AspNetCore.Mvc;

namespace PrintY.PrinterManager.Controllers
{
    public class PrintersController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
