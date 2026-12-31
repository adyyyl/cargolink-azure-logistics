using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using System.Web.Security;
using CargoLink.Web.Data;
using CargoLink.Web.Models;

namespace CargoLink.Web.Controllers
{
    [CargoLinkAuthorize]
    public class SettingsController : Controller
    {
        public ActionResult Index(string tab = "profile")
        {
            CargoLinkStore store = CargoLinkStore.Current;
            AppUser current = store.GetUserByEmail(User.Identity.Name);
            if (current == null)
            {
                FormsAuthentication.SignOut();
                TempData["Error"] = "Your account session is no longer valid. Please sign in again.";
                return RedirectToAction("Login", "Account");
            }
            bool isAdmin = User.IsInRole(CargoLinkRoles.Administrator);
            bool isMgr = isAdmin || User.IsInRole(CargoLinkRoles.LogisticsManager);

            string safeTab = string.IsNullOrWhiteSpace(tab) ? "profile" : tab.ToLowerInvariant();
            if ((safeTab == "users" || safeTab == "audit") && !isAdmin) safeTab = "profile";
            if (safeTab == "fleet" && !isMgr) safeTab = "profile";

            List<AppUser> users = isAdmin ? store.GetUsers() : new List<AppUser>();
            SettingsViewModel vm = new SettingsViewModel
            {
                CurrentUser = current,
                Users = users,
                Drivers = isMgr ? store.GetDrivers() : new List<Driver>(),
                Vehicles = isMgr ? store.GetVehicles() : new List<Vehicle>(),
                AuditLogs = isAdmin ? store.GetAudits(120) : new List<AuditEntry>(),
                DefaultPasswordActive = isAdmin && users.Any(u => u.MustChangePassword),
                SqlConfigured = store.IsSqlConnectionConfigured(),
                SqlActive = store.IsSqlActive(),
                StorageLabel = store.GetStorageModeLabel(),
                SqlError = isAdmin ? store.GetLastSqlError() : null,
                ActiveTab = safeTab
            };
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateProfile(string fullName, string company, string phone)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                TempData["Error"] = "Full name is required.";
                return RedirectToAction("Index", new { tab = "profile" });
            }
            string error;
            if (!CargoLinkStore.Current.UpdateUserProfile(User.Identity.Name, fullName, company, phone, out error))
                TempData["Error"] = error;
            else
            {
                CargoLinkStore.Current.LogAudit(User.Identity.Name, GetRole(), "Profile Updated", User.Identity.Name, "Updated contact info.", "Info");
                TempData["Success"] = "Profile updated.";
            }
            return RedirectToAction("Index", new { tab = "profile" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ChangePassword(string currentPassword, string newPassword, string confirmNewPassword)
        {
            if (!string.Equals(newPassword, confirmNewPassword, StringComparison.Ordinal))
            {
                TempData["Error"] = "Passwords do not match.";
                return RedirectToAction("Index", new { tab = "profile" });
            }
            string error;
            if (!CargoLinkStore.Current.ChangeUserPassword(User.Identity.Name, currentPassword, newPassword, false, out error))
                TempData["Error"] = error;
            else
            {
                CargoLinkStore.Current.LogAudit(User.Identity.Name, GetRole(), "Password Changed", User.Identity.Name, "Password updated.", "Security");
                TempData["Success"] = "Password updated successfully.";
            }
            return RedirectToAction("Index", new { tab = "profile" });
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.Administrator)]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateUserAccess(string userId, string role, bool isActive = false)
        {
            string error;
            if (!CargoLinkStore.Current.UpdateUserAccess(userId, role, isActive, out error))
                TempData["Error"] = error;
            else
            {
                AppUser t = CargoLinkStore.Current.GetUserById(userId);
                string te = t != null ? t.Email : userId;
                CargoLinkStore.Current.LogAudit(User.Identity.Name, CargoLinkRoles.Administrator, "Role Updated", te, "Role=" + role + ", Active=" + isActive, "Security");
                TempData["Success"] = "Updated access for " + te + ".";
            }
            return RedirectToAction("Index", new { tab = "users" });
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.Administrator)]
        [ValidateAntiForgeryToken]
        public ActionResult ResetPassword(string userId, string tempPassword)
        {
            AppUser t = CargoLinkStore.Current.GetUserById(userId);
            if (t == null) { TempData["Error"] = "User not found."; return RedirectToAction("Index", new { tab = "users" }); }
            string error;
            if (!CargoLinkStore.Current.ChangeUserPassword(t.Email, null, tempPassword, true, out error))
                TempData["Error"] = error;
            else
            {
                CargoLinkStore.Current.LogAudit(User.Identity.Name, CargoLinkRoles.Administrator, "Password Reset", t.Email, "Admin issued reset.", "Security");
                TempData["Success"] = "Temporary password set for " + t.Email + ".";
            }
            return RedirectToAction("Index", new { tab = "users" });
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.Administrator)]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteUser(string userId)
        {
            AppUser t = CargoLinkStore.Current.GetUserById(userId);
            string error;
            if (!CargoLinkStore.Current.DeleteUser(userId, out error))
                TempData["Error"] = error;
            else
            {
                CargoLinkStore.Current.LogAudit(User.Identity.Name, CargoLinkRoles.Administrator, "User Deleted", t != null ? t.Email : userId, "Account removed.", "Warning");
                TempData["Success"] = "Removed user account.";
            }
            return RedirectToAction("Index", new { tab = "users" });
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.ManagementRoles)]
        [ValidateAntiForgeryToken]
        public ActionResult AddDriver(string fullName, string licenseNo, string phone, string assignedWarehouse)
        {
            string error;
            Driver d = new Driver { FullName = fullName, LicenseNo = licenseNo, Phone = phone, AssignedWarehouse = assignedWarehouse, Status = "Available" };
            if (!CargoLinkStore.Current.AddDriver(d, out error)) TempData["Error"] = error;
            else
            {
                CargoLinkStore.Current.LogAudit(User.Identity.Name, GetRole(), "Driver Added", fullName, licenseNo, "Success");
                TempData["Success"] = "Driver " + fullName + " added to fleet.";
            }
            return RedirectToAction("Index", new { tab = "fleet" });
        }

        [HttpPost]
        [CargoLinkAuthorize(Roles = CargoLinkRoles.ManagementRoles)]
        [ValidateAntiForgeryToken]
        public ActionResult AddVehicle(string registrationNo, string type, double capacityTons, string homeWarehouse)
        {
            string error;
            Vehicle v = new Vehicle { RegistrationNo = registrationNo, Type = type, CapacityTons = capacityTons, HomeWarehouse = homeWarehouse, Status = "Active" };
            if (!CargoLinkStore.Current.AddVehicle(v, out error)) TempData["Error"] = error;
            else
            {
                CargoLinkStore.Current.LogAudit(User.Identity.Name, GetRole(), "Vehicle Added", registrationNo, type, "Success");
                TempData["Success"] = "Vehicle " + registrationNo.ToUpperInvariant() + " registered.";
            }
            return RedirectToAction("Index", new { tab = "fleet" });
        }

        private string GetRole()
        {
            AppUser u = CargoLinkStore.Current.GetUserByEmail(User.Identity.Name);
            return u != null ? CargoLinkRoles.Normalize(u.Role) : CargoLinkRoles.TrackingViewer;
        }
    }
}
