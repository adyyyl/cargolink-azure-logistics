using System;
using System.Web;
using System.Web.Mvc;
using System.Web.Security;
using CargoLink.Web.Data;
using CargoLink.Web.Models;

namespace CargoLink.Web.Controllers
{
    public class AccountController : Controller
    {
        public ActionResult Login(string returnUrl)
        {
            if (User != null && User.Identity != null && User.Identity.IsAuthenticated)
                return RedirectToAction("Index", "Dashboard");
            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        protected override void OnException(ExceptionContext filterContext)
        {
            if (filterContext != null && filterContext.Exception != null)
            {
                System.Diagnostics.Trace.TraceError("CargoLink AccountController error: " + filterContext.Exception.ToString());
                if (filterContext.Exception is HttpAntiForgeryException)
                {
                    filterContext.ExceptionHandled = true;
                    TempData["Error"] = "Your session token expired (for example after an app restart or browser Back button). Please sign in again.";
                    filterContext.Result = RedirectToAction("Login", "Account");
                    return;
                }
            }
            base.OnException(filterContext);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Login(LoginViewModel model)
        {
            if (model == null) return View(new LoginViewModel());
            if (!ModelState.IsValid) return View(model);
            string key = (model.Email ?? "").Trim().ToLowerInvariant();
            int rem;
            if (LoginThrottle.IsLockedOut(key, out rem))
            {
                ModelState.AddModelError("", "Too many failed attempts. Try again in " + Math.Max(1, rem / 60) + " minute(s).");
                return View(model);
            }

            string error;
            AppUser user = CargoLinkStore.Current.AuthenticateUser(model.Email, model.Password, out error);
            if (user == null)
            {
                LoginThrottle.RecordFailure(key);
                CargoLinkStore.Current.LogAudit(key, "Anonymous", "Login Failed", "Account", error ?? "Invalid credentials", "Security");
                ModelState.AddModelError("", error ?? "Invalid credentials.");
                return View(model);
            }

            LoginThrottle.Reset(key);
            AuthTicketHelper.IssueAuthCookie(Response, user, model.RememberMe);
            CargoLinkStore.Current.LogAudit(user.Email, user.Role, "Signed In", "Session", "Successful login.", "Info");

            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);

            if (user.MustChangePassword && user.Role == CargoLinkRoles.Administrator)
            {
                TempData["Error"] = "Security notice: Please replace the default Administrator password in Profile & Security.";
                return RedirectToAction("Index", "Settings", new { tab = "profile" });
            }
            return RedirectToAction("Index", "Dashboard");
        }

        public ActionResult Register()
        {
            if (User != null && User.Identity != null && User.Identity.IsAuthenticated)
                return RedirectToAction("Index", "Dashboard");
            return View(new RegisterViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Register(RegisterViewModel model)
        {
            if (model == null) return View(new RegisterViewModel());
            if (!ModelState.IsValid) return View(model);
            AppUser created;
            string error;
            if (!CargoLinkStore.Current.RegisterUser(model.FullName, model.Email, model.Company, model.Phone, model.Password, CargoLinkRoles.TrackingViewer, out created, out error))
            {
                ModelState.AddModelError("", error);
                return View(model);
            }
            AuthTicketHelper.IssueAuthCookie(Response, created, false);
            CargoLinkStore.Current.LogAudit(created.Email, created.Role, "Account Created", created.Id, "Public registration (TrackingViewer).", "Success");
            TempData["Success"] = "Welcome to CargoLink, " + created.FullName + "!";
            return RedirectToAction("Index", "Dashboard");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Logout()
        {
            string email = (User != null && User.Identity != null && User.Identity.IsAuthenticated) ? User.Identity.Name : "unknown";
            FormsAuthentication.SignOut();
            HttpCookie expired = new HttpCookie(FormsAuthentication.FormsCookieName, "");
            expired.Expires = DateTime.UtcNow.AddDays(-1);
            expired.Path = FormsAuthentication.FormsCookiePath;
            expired.HttpOnly = true;
            expired.SameSite = SameSiteMode.Lax;
            if (FormsAuthentication.RequireSSL || AuthTicketHelper.IsCurrentRequestSecure()) expired.Secure = true;
            Response.Cookies.Add(expired);
            CargoLinkStore.Current.LogAudit(email, "Session", "Signed Out", "Session", "User signed out.", "Info");
            return RedirectToAction("Index", "Home");
        }

        [CargoLinkAuthorize]
        public ActionResult Profile()
        {
            return RedirectToAction("Index", "Settings", new { tab = "profile" });
        }

        public ActionResult AccessDenied()
        {
            Response.StatusCode = 403;
            Response.TrySkipIisCustomErrors = true;
            return View();
        }
    }
}
