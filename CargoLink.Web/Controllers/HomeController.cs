using System.Linq;
using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;

namespace CargoLink.Web.Controllers
{
    public class HomeController : Controller
    {
        public ActionResult Index()
        {
            LandingViewModel vm = new LandingViewModel
            {
                Stats = CargoLinkStore.Current.GetSummaryStats(),
                Warehouses = CargoLinkStore.Current.GetWarehouses(),
                ShowcaseShipments = CargoLinkStore.Current.GetShipments(sortBy: "priority").Take(5).ToList()
            };
            return View(vm);
        }
    }
}
