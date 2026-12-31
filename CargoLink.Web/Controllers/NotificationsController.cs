using System.Web.Mvc;
using CargoLink.Web.Data;
using CargoLink.Web.Models;

namespace CargoLink.Web.Controllers
{
    [CargoLinkAuthorize]
    public class NotificationsController : Controller
    {
        public ActionResult Index(bool unreadOnly = false)
        {
            ViewBag.UnreadOnly = unreadOnly;
            ViewBag.UnreadCount = CargoLinkStore.Current.GetUnreadNotificationCount();
            return View(CargoLinkStore.Current.GetNotifications(unreadOnly));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult MarkRead(string id)
        {
            CargoLinkStore.Current.MarkNotificationRead(id);
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult MarkAllRead()
        {
            CargoLinkStore.Current.MarkAllNotificationsRead();
            TempData["Success"] = "All notifications marked as read.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ClearRead()
        {
            CargoLinkStore.Current.ClearReadNotifications();
            TempData["Success"] = "Cleared read notifications.";
            return RedirectToAction("Index");
        }
    }
}
