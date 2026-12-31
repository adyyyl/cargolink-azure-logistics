using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CargoLink.Web.Data;
using CargoLink.Web.Models;

namespace CargoLink.Web.Services
{
    /// <summary>
    /// Computes simulated corridor positions between origin and destination hubs.
    /// IMPORTANT: Clearly labeled as Simulated Tracking (Demo Mode) in the UI —
    /// replace this service with a real carrier/telematics GPS provider when connected.
    /// </summary>
    public static class TrackingSimulationService
    {
        public static TrackingMarkerDto BuildMarker(Shipment s)
        {
            if (s == null) return null;
            Warehouse orig = CargoLinkStore.Current.FindWarehouse(s.OriginWarehouse);
            Warehouse dest = CargoLinkStore.Current.FindWarehouse(s.DestinationWarehouse);
            if (orig == null || dest == null) return null;

            int pct = ShipmentStatuses.GetProgressPercent(s.Status);
            double t = Math.Max(0.0, Math.Min(1.0, pct / 100.0));

            return new TrackingMarkerDto
            {
                ShipmentId = s.ShipmentId,
                ContainerId = s.ContainerId,
                ManifestNo = s.ManifestNo,
                OriginCode = orig.Code,
                DestCode = dest.Code,
                OriginLat = orig.Latitude,
                OriginLng = orig.Longitude,
                DestLat = dest.Latitude,
                DestLng = dest.Longitude,
                SimLat = Math.Round(orig.Latitude + (dest.Latitude - orig.Latitude) * t, 4),
                SimLng = Math.Round(orig.Longitude + (dest.Longitude - orig.Longitude) * t, 4),
                Progress = pct,
                Status = s.Status,
                Priority = s.Priority,
                Carrier = s.Carrier,
                Location = s.CurrentLocation,
                EtaLabel = s.EtaUtc.ToString("dd MMM, HH:mm") + " UTC",
                Driver = string.IsNullOrWhiteSpace(s.AssignedDriver) ? "Not assigned" : s.AssignedDriver
            };
        }

        public static List<TrackingMarkerDto> BuildAllActiveMarkers()
        {
            List<Shipment> all = CargoLinkStore.Current.GetShipments(sortBy: "priority");
            List<TrackingMarkerDto> list = new List<TrackingMarkerDto>();
            foreach (Shipment s in all)
            {
                TrackingMarkerDto m = BuildMarker(s);
                if (m != null) list.Add(m);
            }
            return list;
        }
    }

    public static class AnalyticsService
    {
        public static List<AnalyticsSeriesPoint> BuildWeeklyActivity(ShipmentSummaryStats stats)
        {
            // Clearly marked demonstration series scaled to current live counts
            int baseCount = Math.Max(4, stats.Total / 3);
            string[] days = new string[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
            int[] wave = new int[] { 2, 4, 3, 5, 6, 3, 1 };
            List<AnalyticsSeriesPoint> pts = new List<AnalyticsSeriesPoint>();
            for (int i = 0; i < days.Length; i++)
            {
                int total = baseCount + wave[i];
                int deliv = Math.Max(1, (int)Math.Round(total * 0.62));
                int delay = (i == 3 || i == 4) ? Math.Max(1, stats.Delayed / 2) : (i == 1 ? 1 : 0);
                pts.Add(new AnalyticsSeriesPoint { Label = days[i], Total = total, Delivered = deliv, Delayed = delay });
            }
            return pts;
        }

        public static List<AnalyticsSeriesPoint> BuildMonthlyActivity(ShipmentSummaryStats stats)
        {
            string[] months = new string[] { "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
            int[] totals = new int[] { 82, 96, 108, 121, 134, Math.Max(18, stats.Total * 8) };
            int[] delivs = new int[] { 74, 88, 99, 110, 125, Math.Max(12, stats.Delivered * 8 + stats.InTransit * 4) };
            int[] delays = new int[] { 6, 5, 7, 9, 6, Math.Max(2, stats.Delayed * 4) };
            List<AnalyticsSeriesPoint> pts = new List<AnalyticsSeriesPoint>();
            for (int i = 0; i < months.Length; i++)
            {
                pts.Add(new AnalyticsSeriesPoint { Label = months[i], Total = totals[i], Delivered = delivs[i], Delayed = delays[i] });
            }
            return pts;
        }
    }

    public static class ReportService
    {
        public static byte[] BuildShipmentsCsv(List<Shipment> items)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("ShipmentId,ContainerId,ManifestNo,CustomerName,Origin,Destination,Carrier,Type,WeightTons,Priority,Status,Driver,Vehicle,CurrentLocation,DispatchUtc,EtaUtc,ActualArrivalUtc");
            foreach (Shipment s in items)
            {
                sb.AppendLine(string.Join(",", new string[]
                {
                    CsvHelper.Escape(s.ShipmentId),
                    CsvHelper.Escape(s.ContainerId),
                    CsvHelper.Escape(s.ManifestNo),
                    CsvHelper.Escape(s.CustomerName),
                    CsvHelper.Escape(s.OriginWarehouse),
                    CsvHelper.Escape(s.DestinationWarehouse),
                    CsvHelper.Escape(s.Carrier),
                    CsvHelper.Escape(s.ContainerType),
                    s.WeightTons.ToString("0.0"),
                    CsvHelper.Escape(s.Priority),
                    CsvHelper.Escape(s.Status),
                    CsvHelper.Escape(s.AssignedDriver),
                    CsvHelper.Escape(s.VehicleDetails),
                    CsvHelper.Escape(s.CurrentLocation),
                    CsvHelper.Escape(s.DispatchTimeUtc.ToString("yyyy-MM-dd HH:mm")),
                    CsvHelper.Escape(s.EtaUtc.ToString("yyyy-MM-dd HH:mm")),
                    CsvHelper.Escape(s.ActualArrivalUtc.HasValue ? s.ActualArrivalUtc.Value.ToString("yyyy-MM-dd HH:mm") : "")
                }));
            }
            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        public static byte[] BuildDispatchesCsv(List<DispatchRecord> items)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("DispatchId,ShipmentId,ContainerId,Warehouse,Destination,DockBay,Driver,Vehicle,DepartureUtc,ExpectedArrivalUtc,Status,Notes");
            foreach (DispatchRecord d in items)
            {
                sb.AppendLine(string.Join(",", new string[]
                {
                    CsvHelper.Escape(d.Id), CsvHelper.Escape(d.ShipmentId), CsvHelper.Escape(d.ContainerId),
                    CsvHelper.Escape(d.WarehouseCode), CsvHelper.Escape(d.DestinationCode), CsvHelper.Escape(d.DockBay),
                    CsvHelper.Escape(d.DriverName), CsvHelper.Escape(d.VehicleReg),
                    CsvHelper.Escape(d.DepartureUtc.ToString("yyyy-MM-dd HH:mm")),
                    CsvHelper.Escape(d.ExpectedArrivalUtc.ToString("yyyy-MM-dd HH:mm")),
                    CsvHelper.Escape(d.Status), CsvHelper.Escape(d.Notes)
                }));
            }
            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        public static byte[] BuildWarehousesCsv(List<WarehouseStat> stats)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Code,Name,City,Region,Status,CapacityTEU,UtilizationPercent,Outbound,Inbound,Active,Delayed,OnTimePercent");
            foreach (WarehouseStat ws in stats)
            {
                sb.AppendLine(string.Join(",", new string[]
                {
                    CsvHelper.Escape(ws.Warehouse.Code), CsvHelper.Escape(ws.Warehouse.Name),
                    CsvHelper.Escape(ws.Warehouse.City), CsvHelper.Escape(ws.Warehouse.Region),
                    CsvHelper.Escape(ws.Warehouse.OperationalStatus), ws.Warehouse.Capacity.ToString(),
                    ws.UtilizationPercent.ToString(), ws.OutboundCount.ToString(), ws.InboundCount.ToString(),
                    ws.ActiveCount.ToString(), ws.DelayedCount.ToString(), ws.OnTimePercent.ToString()
                }));
            }
            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        public static byte[] BuildAuditCsv(List<AuditEntry> logs)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Id,TimestampUtc,ActorEmail,ActorRole,Action,Target,Severity,Details");
            foreach (AuditEntry e in logs)
            {
                sb.AppendLine(string.Join(",", new string[]
                {
                    CsvHelper.Escape(e.Id), CsvHelper.Escape(e.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss")),
                    CsvHelper.Escape(e.ActorEmail), CsvHelper.Escape(e.ActorRole), CsvHelper.Escape(e.Action),
                    CsvHelper.Escape(e.Target), CsvHelper.Escape(e.Severity), CsvHelper.Escape(e.Details)
                }));
            }
            return Encoding.UTF8.GetBytes(sb.ToString());
        }
    }
}
