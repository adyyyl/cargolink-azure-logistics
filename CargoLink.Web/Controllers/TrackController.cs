using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;
using CargoLink.Web.Services;

namespace CargoLink.Web.Controllers
{
    /// <summary>
    /// Separate customer-facing public shipment tracking portal.
    /// Does NOT require dashboard login and redacts internal/confidential data.
    /// </summary>
    public class TrackController : Controller
    {
        public ActionResult Index(string id, string q)
        {
            string lookup = !string.IsNullOrWhiteSpace(q) ? q : id;
            List<Shipment> sample = CargoLinkStore.Current.GetShipments(sortBy: "priority").Take(4).ToList();

            PublicTrackViewModel vm = new PublicTrackViewModel
            {
                Query = lookup,
                Searched = !string.IsNullOrWhiteSpace(lookup),
                SampleIds = sample.Select(s => s.ContainerId).ToList()
            };

            if (vm.Searched)
            {
                Shipment found = CargoLinkStore.Current.FindShipment(lookup);
                if (found != null && !found.IsArchived)
                {
                    // Redact confidential operational/customer info for public view
                    vm.Shipment = new Shipment
                    {
                        ShipmentId = found.ShipmentId,
                        ContainerId = found.ContainerId,
                        ManifestNo = found.ManifestNo,
                        OriginWarehouse = found.OriginWarehouse,
                        DestinationWarehouse = found.DestinationWarehouse,
                        Carrier = found.Carrier,
                        ContainerType = found.ContainerType,
                        Status = found.Status,
                        CurrentLocation = found.CurrentLocation,
                        DispatchTimeUtc = found.DispatchTimeUtc,
                        EtaUtc = found.EtaUtc,
                        ActualArrivalUtc = found.ActualArrivalUtc,
                        Priority = found.Priority,
                        Events = found.Events
                    };
                    vm.Marker = TrackingSimulationService.BuildMarker(found);
                    Warehouse o = CargoLinkStore.Current.FindWarehouse(found.OriginWarehouse);
                    Warehouse d = CargoLinkStore.Current.FindWarehouse(found.DestinationWarehouse);
                    vm.OriginCity = o != null ? o.City : found.OriginWarehouse;
                    vm.DestCity = d != null ? d.City : found.DestinationWarehouse;
                }
            }
            return View(vm);
        }
    }
}
