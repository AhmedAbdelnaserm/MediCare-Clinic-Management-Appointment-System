using MediCare.Presentation.Web.Frontend.Mvc.ViewModels;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace MediCare.Presentation.Web.Frontend.Mvc.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

        // Temporary landing: the same welcome page serves as About for now.
        public IActionResult About()
        {
            return View("Index");
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        // Friendly page for 404 and other status codes (UseStatusCodePagesWithReExecute).
        [Route("/Home/StatusCode")]
        public IActionResult StatusCode(int code)
        {
            ViewData["Code"] = code;
            return View();
        }
    }
}
