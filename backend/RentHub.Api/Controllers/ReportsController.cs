using Microsoft.AspNetCore.Mvc;

namespace RentHub.Api.Controllers
{
    public class ReportsController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
