using Microsoft.AspNetCore.Mvc;

namespace PrintY.PrinterManager.Controllers
{
    public class FilamentsController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
