using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;

namespace CargoLink.Web.Controllers
{
    [CargoLinkAuthorize]
    public class ShipmentsController : Controller
    {
        public ActionResult Index(string q, string warehouse, string status, string priority, string sort, bool archived = false, int page = 1)
        {
            const int pageSize = 10;
            List<Shipment> all = CargoLinkStore.Current.GetShipments(q, warehouse, status, priority, sort, archived);
            int total = all.Count;
            int totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            ShipmentListViewModel vm = new ShipmentListViewModel
            {
                Items = all.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
                Warehouses = CargoLinkStore.Current.GetWarehouses(),
                Search = q,
                Warehouse = warehouse,
                Status = status,
                Priority = priority,
                SortBy = string.IsNullOrWhiteSpace(sort) ? "updated" : sort,
                ShowArchived = archived,
                Page = page,
                PageSize = pageSize,
                TotalItems = total,
                TotalPages = totalPages
            };
            return View(vm);
        }

        public ActionResult Details(string id, string containerId)
        {
            string lookup = !string.IsNullOrWhiteSpace(containerId) ? containerId : id;
            if (string.IsNullOrWhiteSpace(lookup)) return RedirectToAction("Index");

            Shipment s = CargoLinkStore.Current.FindShipment(lookup);
            if (s == null)
            {
                TempData["Error"] = "Shipment \"" + lookup + "\" was not found.";
                return RedirectToAction("Index");
            }

            AppUser u = CargoLinkStore.Current.GetUserByEmail(User.Identity.Name);
            ViewBag.IsWatched = u != null && u.SavedContainers != null && u.SavedContainers.Exists(x => string.Equals(x, s.ContainerId, StringComparison.OrdinalIgnoreCase));
            ViewBag.OriginObj = CargoLinkStore.Current.FindWarehouse(s.OriginWarehouse);
            ViewBag.DestObj = CargoLinkStore.Current.FindWarehouse(s.DestinationWarehouse);
            ViewBag.Drivers = CargoLinkStore.Current.GetDrivers();
            ViewBag.Vehicles = CargoLinkStore.Current.GetVehicles();
            return View(s);
        }

        [AllowAnonymous]
        public ActionResult Label(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return RedirectToAction("Index", "Track");
            Shipment s = CargoLinkStore.Current.FindShipment(id);
            if (s == null) return HttpNotFound();
            ViewBag.OriginObj = CargoLinkStore.Current.FindWarehouse(s.OriginWarehouse);
            ViewBag.DestObj = CargoLinkStore.Current.FindWarehouse(s.DestinationWarehouse);
            return View(s);
        }

        [CargoLinkAuthorize(Roles = CargoLinkRoles.DispatchRoles)]
        public ActionResult Create()
        {
            DateTime now = DateTime.UtcNow;
            Shipment model = new Shipment
            {
                ContainerId = "CLNK-" + new Random().Next(100000, 999999).ToString(),
                ContainerType = "40ft High Cube",
                Priority = "Standard",
                Status = ShipmentStatuses.Scheduled,
                WeightTons = 15.0,
                DockBay = "Bay A2",
                DispatchTimeUtc = now,
                EtaUtc = now.AddDays(2),
                DispatcherName = GetCurrentName()
            };
            PopulateLookups();
            return View(model);
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.DispatchRoles)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(Shipment model)
        {
            if (model != null && !string.IsNullOrWhiteSpace(model.OriginWarehouse) &&
                string.Equals(model.OriginWarehouse, model.DestinationWarehouse, StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("DestinationWarehouse", "Destination warehouse must differ from origin.");
            }
            if (!ModelState.IsValid) { PopulateLookups(); return View(model); }

            string error;
            if (!CargoLinkStore.Current.AddShipment(model, User.Identity.Name, out error))
            {
                ModelState.AddModelError("", error);
                PopulateLookups();
                return View(model);
            }

            CargoLinkStore.Current.AddNotification("Dispatched", "New Shipment: " + model.ContainerId, model.OriginWarehouse + " -> " + model.DestinationWarehouse + " (" + model.Priority + ")", model.ContainerId, "Info");
            CargoLinkStore.Current.LogAudit(User.Identity.Name, GetCurrentRole(), "Shipment Created", model.ContainerId, model.OriginWarehouse + " -> " + model.DestinationWarehouse, "Success");
            TempData["Success"] = "Shipment " + model.ContainerId + " created and auto-scheduled in Dispatch.";
            return RedirectToAction("Details", new { id = model.ContainerId });
        }

        [CargoLinkAuthorize(Roles = CargoLinkRoles.OperationalRoles)]
        public ActionResult Edit(string id)
        {
            Shipment s = CargoLinkStore.Current.FindShipment(id);
            if (s == null) return HttpNotFound();
            PopulateLookups();
            return View(s);
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.OperationalRoles)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(Shipment model, string eventNote)
        {
            if (!ModelState.IsValid) { PopulateLookups(); return View(model); }
            string error;
            if (!CargoLinkStore.Current.UpdateShipment(model, eventNote, out error))
            {
                ModelState.AddModelError("", error);
                PopulateLookups();
                return View(model);
            }
            CargoLinkStore.Current.LogAudit(User.Identity.Name, GetCurrentRole(), "Shipment Updated", model.ContainerId, string.IsNullOrWhiteSpace(eventNote) ? "Fields updated." : eventNote, "Info");
            TempData["Success"] = "Updated shipment " + model.ContainerId + ".";
            return RedirectToAction("Details", new { id = model.ContainerId });
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.OperationalRoles)]
        [ValidateAntiForgeryToken]
        public ActionResult AdvanceStatus(string containerId, string newStatus, string location, string note)
        {
            string error;
            if (!CargoLinkStore.Current.UpdateShipmentStatus(containerId, newStatus, location, note, out error))
            {
                TempData["Error"] = error ?? "Unable to update status.";
            }
            else
            {
                string sev = newStatus == ShipmentStatuses.Delayed ? "Danger" : (newStatus == ShipmentStatuses.Delivered ? "Success" : (newStatus == ShipmentStatuses.AtCustoms ? "Warning" : "Info"));
                string cat = newStatus == ShipmentStatuses.Delayed ? "Delayed" : (newStatus == ShipmentStatuses.Delivered ? "Delivered" : (newStatus == ShipmentStatuses.Dispatched ? "Dispatched" : "Arrived"));
                CargoLinkStore.Current.AddNotification(cat, newStatus + ": " + containerId.ToUpperInvariant(), (string.IsNullOrWhiteSpace(note) ? "Status updated at " + location : note), containerId.ToUpperInvariant(), sev);
                CargoLinkStore.Current.LogAudit(User.Identity.Name, GetCurrentRole(), "Status Transition", containerId.ToUpperInvariant(), "-> " + newStatus + " @ " + location, sev == "Danger" ? "Warning" : "Info");
                TempData["Success"] = containerId.ToUpperInvariant() + " moved to \"" + newStatus + "\".";
            }
            return RedirectToAction("Details", new { id = containerId });
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.OperationalRoles)]
        [ValidateAntiForgeryToken]
        public ActionResult RecordPod(string containerId, string signedBy, string note)
        {
            string error;
            if (!CargoLinkStore.Current.RecordPod(containerId, signedBy, note, out error))
            {
                TempData["Error"] = error;
            }
            else
            {
                CargoLinkStore.Current.AddNotification("Delivered", "POD Confirmed: " + containerId.ToUpperInvariant(), "Signed by " + signedBy, containerId.ToUpperInvariant(), "Success");
                CargoLinkStore.Current.LogAudit(User.Identity.Name, GetCurrentRole(), "POD Recorded", containerId.ToUpperInvariant(), "Signed by " + signedBy, "Success");
                TempData["Success"] = "Proof of Delivery confirmed for " + containerId.ToUpperInvariant() + ".";
            }
            return RedirectToAction("Details", new { id = containerId });
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.OperationalRoles)]
        [ValidateAntiForgeryToken]
        public ActionResult AttachDocument(string containerId, string docName, string category, string referenceCode)
        {
            string error;
            if (!CargoLinkStore.Current.AddDocument(containerId, docName, category, referenceCode, GetCurrentName(), out error))
            {
                TempData["Error"] = error;
            }
            else
            {
                CargoLinkStore.Current.LogAudit(User.Identity.Name, GetCurrentRole(), "Document Attached", containerId.ToUpperInvariant(), category + ": " + docName, "Info");
                TempData["Success"] = "Document \"" + docName + "\" attached.";
            }
            return RedirectToAction("Details", new { id = containerId });
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.ManagementRoles)]
        [ValidateAntiForgeryToken]
        public ActionResult Archive(string id, bool archive = true)
        {
            if (CargoLinkStore.Current.SetArchived(id, archive))
            {
                CargoLinkStore.Current.LogAudit(User.Identity.Name, GetCurrentRole(), archive ? "Shipment Archived" : "Shipment Restored", id, "", "Warning");
                TempData["Success"] = id + (archive ? " moved to Archive." : " restored to active list.");
            }
            return RedirectToAction("Index", new { archived = !archive });
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.Administrator)]
        [ValidateAntiForgeryToken]
        public ActionResult Delete(string id)
        {
            if (CargoLinkStore.Current.DeleteShipment(id))
            {
                CargoLinkStore.Current.LogAudit(User.Identity.Name, CargoLinkRoles.Administrator, "Shipment Deleted", id, "Permanently removed.", "Security");
                TempData["Success"] = "Permanently removed " + id + ".";
            }
            return RedirectToAction("Index");
        }

        private void PopulateLookups()
        {
            ViewBag.Warehouses = CargoLinkStore.Current.GetWarehouses();
            ViewBag.Drivers = CargoLinkStore.Current.GetDrivers();
            ViewBag.Vehicles = CargoLinkStore.Current.GetVehicles();
            ViewBag.Statuses = ShipmentStatuses.All;
            ViewBag.Priorities = ShipmentStatuses.Priorities;
            ViewBag.ContainerTypes = ShipmentStatuses.ContainerTypes;
        }

        private string GetCurrentRole()
        {
            AppUser u = CargoLinkStore.Current.GetUserByEmail(User.Identity.Name);
            return u != null ? CargoLinkRoles.Normalize(u.Role) : CargoLinkRoles.TrackingViewer;
        }

        private string GetCurrentName()
        {
            AppUser u = CargoLinkStore.Current.GetUserByEmail(User.Identity.Name);
            return u != null ? u.FullName : User.Identity.Name;
        }
    }
}
