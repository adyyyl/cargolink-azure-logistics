using System.Linq;
using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;

namespace CargoLink.Web.Controllers
{
    [CargoLinkAuthorize]
    public class WarehousesController : Controller
    {
        public ActionResult Index()
        {
            return View(CargoLinkStore.Current.GetWarehouseStats());
        }

        public ActionResult Details(string code, string id)
        {
            string lookup = !string.IsNullOrWhiteSpace(code) ? code : id;
            if (string.IsNullOrWhiteSpace(lookup)) return RedirectToAction("Index");

            CargoLinkStore store = CargoLinkStore.Current;
            WarehouseStat stat = store.GetWarehouseStats().FirstOrDefault(x => string.Equals(x.Warehouse.Code, lookup, System.StringComparison.OrdinalIgnoreCase));
            if (stat == null) return HttpNotFound();

            var all = store.GetShipments();
            WarehouseDetailsViewModel vm = new WarehouseDetailsViewModel
            {
                Stat = stat,
                Outbound = all.Where(s => string.Equals(s.OriginWarehouse, stat.Warehouse.Code, System.StringComparison.OrdinalIgnoreCase)).ToList(),
                Inbound = all.Where(s => string.Equals(s.DestinationWarehouse, stat.Warehouse.Code, System.StringComparison.OrdinalIgnoreCase)).ToList(),
                Dispatches = store.GetDispatches(warehouse: stat.Warehouse.Code),
                Drivers = store.GetDrivers().Where(d => string.Equals(d.AssignedWarehouse, stat.Warehouse.Code, System.StringComparison.OrdinalIgnoreCase)).ToList(),
                Vehicles = store.GetVehicles().Where(v => string.Equals(v.HomeWarehouse, stat.Warehouse.Code, System.StringComparison.OrdinalIgnoreCase)).ToList()
            };
            return View(vm);
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.ManagementRoles)]
        [ValidateAntiForgeryToken]
        public ActionResult Save(Warehouse model, bool isNew = true)
        {
            string error;
            if (!CargoLinkStore.Current.SaveWarehouse(model, isNew, out error))
            {
                TempData["Error"] = error;
            }
            else
            {
                CargoLinkStore.Current.AddNotification("Warehouse", (isNew ? "New Hub Added: " : "Hub Updated: ") + model.Code.ToUpperInvariant(), model.Name + " (" + model.OperationalStatus + ")", model.Code.ToUpperInvariant(), "Info");
                CargoLinkStore.Current.LogAudit(User.Identity.Name, GetRole(), isNew ? "Warehouse Created" : "Warehouse Updated", model.Code.ToUpperInvariant(), model.Name, "Success");
                TempData["Success"] = "Saved warehouse hub " + model.Code.ToUpperInvariant() + ".";
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.Administrator)]
        [ValidateAntiForgeryToken]
        public ActionResult Delete(string code)
        {
            string error;
            if (!CargoLinkStore.Current.DeleteWarehouse(code, out error))
            {
                TempData["Error"] = error;
            }
            else
            {
                CargoLinkStore.Current.LogAudit(User.Identity.Name, CargoLinkRoles.Administrator, "Warehouse Deleted", code, "Removed unused hub.", "Warning");
                TempData["Success"] = "Removed hub " + code + ".";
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
