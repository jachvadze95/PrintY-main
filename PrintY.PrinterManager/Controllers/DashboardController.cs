using Microsoft.AspNetCore.Mvc;

namespace PrintY.PrinterManager.Controllers
{
    public class DashboardController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
