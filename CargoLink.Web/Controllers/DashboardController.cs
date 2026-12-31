using System.Linq;
using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;
using CargoLink.Web.Services;

namespace CargoLink.Web.Controllers
{
    [CargoLinkAuthorize]
    public class DashboardController : Controller
    {
        public ActionResult Index()
        {
            CargoLinkStore store = CargoLinkStore.Current;
            ShipmentSummaryStats stats = store.GetSummaryStats();
            var allShipments = store.GetShipments(sortBy: "updated");

            DashboardViewModel vm = new DashboardViewModel
            {
                Stats = stats,
                WarehouseStats = store.GetWarehouseStats(),
                RecentShipments = allShipments.Take(6).ToList(),
                CriticalAlerts = allShipments.Where(s => s.Status == ShipmentStatuses.Delayed || s.Status == ShipmentStatuses.AtCustoms).Take(5).ToList(),
                UpcomingDispatches = store.GetDispatches().Take(6).ToList(),
                ActiveMarkers = TrackingSimulationService.BuildAllActiveMarkers(),
                ActivitySeries = AnalyticsService.BuildWeeklyActivity(stats),
                UnreadNotifications = store.GetUnreadNotificationCount()
            };
            return View(vm);
        }
    }
}
