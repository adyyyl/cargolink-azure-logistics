using System;
using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;
using CargoLink.Web.Services;

namespace CargoLink.Web.Controllers
{
    [CargoLinkAuthorize]
    public class AnalyticsController : Controller
    {
        public ActionResult Index(string range = "30d")
        {
            CargoLinkStore store = CargoLinkStore.Current;
            ShipmentSummaryStats stats = store.GetSummaryStats();
            var dispatches = store.GetDispatches();
            int onTrack = 0;
            foreach (DispatchRecord d in dispatches)
            {
                if (d.Status != "Delayed") onTrack++;
            }

            AnalyticsViewModel vm = new AnalyticsViewModel
            {
                Stats = stats,
                WarehouseStats = store.GetWarehouseStats(),
                MonthlySeries = AnalyticsService.BuildMonthlyActivity(stats),
                WeeklySeries = AnalyticsService.BuildWeeklyActivity(stats),
                DispatchEfficiencyPercent = dispatches.Count > 0 ? (int)Math.Round((onTrack * 100.0) / dispatches.Count) : 100,
                DelayedPercent = stats.Total > 0 ? Math.Round((stats.Delayed * 100.0) / stats.Total, 1) : 0.0,
                DateRange = string.IsNullOrWhiteSpace(range) ? "30d" : range
            };
            return View(vm);
        }
    }
}
