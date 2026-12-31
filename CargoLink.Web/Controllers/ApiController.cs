using System;
using System.Collections.Generic;
using System.Configuration;
using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;
using CargoLink.Web.Services;
using Newtonsoft.Json;

namespace CargoLink.Web.Controllers
{
    public class ApiController : Controller
    {
        public ActionResult Health()
        {
            ShipmentSummaryStats stats = CargoLinkStore.Current.GetSummaryStats();
            return JsonResponse(new
            {
                status = "Healthy",
                service = "CargoLink Enterprise Logistics Platform",
                environment = ConfigurationManager.AppSettings["CargoLink:Environment"] ?? "Production",
                version = ConfigurationManager.AppSettings["CargoLink:AppVersion"] ?? "3.2.0",
                runtime = ".NET Framework " + Environment.Version.ToString(),
                storageMode = CargoLinkStore.Current.GetStorageModeLabel(),
                sqlConfigured = CargoLinkStore.Current.IsSqlConnectionConfigured(),
                sqlActive = CargoLinkStore.Current.IsSqlActive(),
                trackingMode = "Simulated Tracking (Demo Mode)",
                trackedShipments = stats.Total,
                timestampUtc = DateTime.UtcNow
            }, 200);
        }

        public ActionResult Summary()
        {
            return JsonResponse(new
            {
                dataNotice = "Sample/demonstration analytics unless connected to live ERP/GPS feeds.",
                generatedAtUtc = DateTime.UtcNow,
                stats = CargoLinkStore.Current.GetSummaryStats(),
                warehouses = CargoLinkStore.Current.GetWarehouseStats()
            }, 200);
        }

        public ActionResult Warehouses()
        {
            return JsonResponse(CargoLinkStore.Current.GetWarehouses(), 200);
        }

        public ActionResult Shipments(string q, string warehouse, string status, string priority, string sort)
        {
            List<Shipment> list = CargoLinkStore.Current.GetShipments(q, warehouse, status, priority, sort);
            List<object> safe = new List<object>();
            foreach (Shipment s in list) safe.Add(ToPublicDto(s));
            return JsonResponse(new { count = safe.Count, trackingMode = "Simulated (Demo)", items = safe }, 200);
        }

        public ActionResult ShipmentById(string containerId)
        {
            Shipment found = CargoLinkStore.Current.FindShipment(containerId);
            if (found == null || found.IsArchived)
                return JsonResponse(new { error = "NotFound", message = "Tracking reference not found." }, 404);
            return JsonResponse(ToPublicDto(found), 200);
        }

        private static object ToPublicDto(Shipment s)
        {
            TrackingMarkerDto marker = TrackingSimulationService.BuildMarker(s);
            return new
            {
                shipmentId = s.ShipmentId,
                containerId = s.ContainerId,
                manifestNo = s.ManifestNo,
                originWarehouse = s.OriginWarehouse,
                destinationWarehouse = s.DestinationWarehouse,
                carrier = s.Carrier,
                containerType = s.ContainerType,
                priority = s.Priority,
                status = s.Status,
                progress = ShipmentStatuses.GetProgressPercent(s.Status),
                currentLocation = s.CurrentLocation,
                dispatchTimeUtc = s.DispatchTimeUtc,
                etaUtc = s.EtaUtc,
                actualArrivalUtc = s.ActualArrivalUtc,
                simulatedPosition = marker != null ? new { lat = marker.SimLat, lng = marker.SimLng, simulated = true } : null,
                events = s.Events
            };
        }

        private ActionResult JsonResponse(object payload, int statusCode)
        {
            Response.StatusCode = statusCode;
            Response.TrySkipIisCustomErrors = true;
            return Content(JsonConvert.SerializeObject(payload, Formatting.Indented), "application/json");
        }
    }
}
