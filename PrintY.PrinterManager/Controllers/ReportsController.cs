using Microsoft.AspNetCore.Mvc;

namespace PrintY.PrinterManager.Controllers
{
    public class ReportsController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
