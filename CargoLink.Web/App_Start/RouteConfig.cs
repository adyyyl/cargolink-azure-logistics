using System.Web.Mvc;
using System.Web.Routing;

namespace CargoLink.Web
{
    public class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            routes.IgnoreRoute("{resource}.axd/{*pathInfo}");

            routes.MapRoute("Health", "health", new { controller = "Api", action = "Health" });
            routes.MapRoute("ApiSummary", "api/summary", new { controller = "Api", action = "Summary" });
            routes.MapRoute("ApiWarehouses", "api/warehouses", new { controller = "Api", action = "Warehouses" });
            routes.MapRoute("ApiShipmentById", "api/shipments/{containerId}", new { controller = "Api", action = "ShipmentById" });
            routes.MapRoute("ApiShipments", "api/shipments", new { controller = "Api", action = "Shipments" });

            // Public customer-facing tracking portal shortcut: /track/CLNK-482910
            routes.MapRoute("PublicTrackShort", "track/{id}", new { controller = "Track", action = "Index", id = UrlParameter.Optional });

            // Warehouse details shortcut: /Warehouses/Details/BOM-01
            routes.MapRoute("WarehouseDetail", "Warehouses/Details/{code}", new { controller = "Warehouses", action = "Details", code = UrlParameter.Optional });

            routes.MapRoute(
                name: "Default",
                url: "{controller}/{action}/{id}",
                defaults: new { controller = "Home", action = "Index", id = UrlParameter.Optional }
            );
        }
    }
}
