using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;

namespace CargoLink.Web.Controllers
{
    [CargoLinkAuthorize]
    public class DispatchController : Controller
    {
        public ActionResult Index(string warehouse, string status, string q)
        {
            CargoLinkStore store = CargoLinkStore.Current;
            DispatchBoardViewModel vm = new DispatchBoardViewModel
            {
                Dispatches = store.GetDispatches(warehouse, status, q),
                Shipments = store.GetShipments(),
                Warehouses = store.GetWarehouses(),
                Drivers = store.GetDrivers(),
                Vehicles = store.GetVehicles(),
                Stats = store.GetSummaryStats(),
                FilterWarehouse = warehouse,
                FilterStatus = status,
                Search = q
            };
            return View(vm);
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.DispatchRoles)]
        [ValidateAntiForgeryToken]
        public ActionResult Update(string dispatchId, string driverName, string vehicleReg, string dockBay, string status, string notes)
        {
            string error;
            if (!CargoLinkStore.Current.UpdateDispatch(dispatchId, driverName, vehicleReg, dockBay, status, notes, out error))
            {
                TempData["Error"] = error;
            }
            else
            {
                string sev = status == "Delayed" ? "Warning" : "Info";
                CargoLinkStore.Current.AddNotification("Schedule", "Dispatch Updated: " + dispatchId, "Status: " + status + " | Driver: " + driverName + " | " + dockBay, dispatchId, sev);
                CargoLinkStore.Current.LogAudit(User.Identity.Name, GetRole(), "Dispatch Updated", dispatchId, "Status=" + status + ", Driver=" + driverName, "Info");
                TempData["Success"] = "Updated dispatch schedule " + dispatchId + ".";
            }
            return RedirectToAction("Index");
        }

        private string GetRole()
        {
            AppUser u = CargoLinkStore.Current.GetUserByEmail(User.Identity.Name);
            return u != null ? CargoLinkRoles.Normalize(u.Role) : CargoLinkRoles.TrackingViewer;
        }
    }
}
