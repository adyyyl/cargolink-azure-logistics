using System;
using System.Security.Principal;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;
using System.Web.Security;
using CargoLink.Web.Data;
using CargoLink.Web.Models;

namespace CargoLink.Web
{
    public class MvcApplication : HttpApplication
    {
        protected void Application_Start()
        {
            AreaRegistration.RegisterAllAreas();
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);

            // Bootstrap all persistent enterprise data stores under App_Data/
            CargoLinkStore.Current.EnsureInitialized();
        }

        protected void Application_PostAuthenticateRequest(object sender, EventArgs e)
        {
            HttpCookie authCookie = Request.Cookies[FormsAuthentication.FormsCookieName];
            if (authCookie != null)
            {
                IPrincipal principal = AuthTicketHelper.RestorePrincipal(authCookie);
                if (principal != null)
                {
                    HttpContext.Current.User = principal;
                }
            }
        }

        protected void Application_Error(object sender, EventArgs e)
        {
            Exception ex = Server.GetLastError();
            if (ex != null)
            {
                System.Diagnostics.Trace.TraceError("CargoLink unhandled exception: " + ex.ToString());
            }
        }
    }
}
