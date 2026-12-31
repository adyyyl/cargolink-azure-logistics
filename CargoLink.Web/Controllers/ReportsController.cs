using System;
using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;
using CargoLink.Web.Services;

namespace CargoLink.Web.Controllers
{
    [CargoLinkAuthorize]
    public class ReportsController : Controller
    {
        public ActionResult Index()
        {
            ViewBag.Stats = CargoLinkStore.Current.GetSummaryStats();
            ViewBag.DispatchCount = CargoLinkStore.Current.GetDispatches().Count;
            ViewBag.WarehouseCount = CargoLinkStore.Current.GetWarehouses().Count;
            ViewBag.AuditCount = CargoLinkStore.Current.GetAudits(400).Count;
            return View();
        }

        public FileContentResult ShipmentsCsv()
        {
            byte[] bytes = ReportService.BuildShipmentsCsv(CargoLinkStore.Current.GetShipments());
            return File(bytes, "text/csv", "cargolink-shipments-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmm") + ".csv");
        }

        public FileContentResult DispatchesCsv()
        {
            byte[] bytes = ReportService.BuildDispatchesCsv(CargoLinkStore.Current.GetDispatches());
            return File(bytes, "text/csv", "cargolink-dispatches-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmm") + ".csv");
        }

        public FileContentResult WarehousesCsv()
        {
            byte[] bytes = ReportService.BuildWarehousesCsv(CargoLinkStore.Current.GetWarehouseStats());
            return File(bytes, "text/csv", "cargolink-warehouses-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmm") + ".csv");
        }

        [CargoLinkAuthorize(Roles = CargoLinkRoles.Administrator)]
        public FileContentResult AuditCsv()
        {
            byte[] bytes = ReportService.BuildAuditCsv(CargoLinkStore.Current.GetAudits(400));
            return File(bytes, "text/csv", "cargolink-audit-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmm") + ".csv");
        }
    }
}
