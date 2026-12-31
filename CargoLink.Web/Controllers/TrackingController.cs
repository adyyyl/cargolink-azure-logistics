using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;
using CargoLink.Web.Services;

namespace CargoLink.Web.Controllers
{
    [CargoLinkAuthorize]
    public class TrackingController : Controller
    {
        public ActionResult Index(string id, string q)
        {
            LiveTrackingViewModel vm = new LiveTrackingViewModel
            {
                Markers = TrackingSimulationService.BuildAllActiveMarkers(),
                Warehouses = CargoLinkStore.Current.GetWarehouses(),
                SelectedId = !string.IsNullOrWhiteSpace(id) ? id.Trim().ToUpperInvariant() : "",
                SearchQuery = q ?? ""
            };
            return View(vm);
        }
    }
}
