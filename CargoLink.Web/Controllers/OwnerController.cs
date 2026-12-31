using System.Web.Mvc;
using CargoLink.Web.Models;

namespace CargoLink.Web.Controllers
{
    // Legacy route compatibility -> redirects to Settings Users tab (Admin only)
    [CargoLinkAuthorize(Roles = CargoLinkRoles.Administrator)]
    public class OwnerController : Controller
    {
        public ActionResult Index()
        {
            return RedirectToAction("Index", "Settings", new { tab = "users" });
        }
    }
}
