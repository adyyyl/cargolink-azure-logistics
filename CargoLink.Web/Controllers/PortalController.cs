using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;

namespace CargoLink.Web.Controllers
{
    // Legacy route compatibility -> redirects smoothly into enterprise Dashboard
    [CargoLinkAuthorize]
    public class PortalController : Controller
    {
        public ActionResult Index()
        {
            return RedirectToAction("Index", "Dashboard");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ToggleWatchlist(string containerId, string returnUrl)
        {
            bool saved;
            if (CargoLinkStore.Current.ToggleWatchlist(User.Identity.Name, containerId, out saved))
            {
                TempData["Success"] = containerId.ToUpperInvariant() + (saved ? " pinned to Watchlist." : " removed from Watchlist.");
            }
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return RedirectToAction("Index", "Dashboard");
        }
    }
}
