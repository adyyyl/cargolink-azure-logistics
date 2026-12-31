using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CargoLink.Web.Models
{
    public static class ShipmentStatuses
    {
        public const string Scheduled = "Scheduled";
        public const string Dispatched = "Dispatched";
        public const string InTransit = "In Transit";
        public const string AtCustoms = "At Customs";
        public const string OutForDelivery = "Out for Delivery";
        public const string Delayed = "Delayed";
        public const string Delivered = "Delivered";
        public const string Cancelled = "Cancelled";

        public static readonly string[] All = new string[]
        {
            Scheduled,
            Dispatched,
            InTransit,
            AtCustoms,
            OutForDelivery,
            Delayed,
            Delivered
        };

        public static readonly string[] Priorities = new string[] { "Standard", "Express", "Critical" };
        public static readonly string[] ContainerTypes = new string[] { "20ft Dry", "40ft High Cube", "40ft Reefer", "20ft Open Top" };
        public static readonly string[] WarehouseStatuses = new string[] { "Operational", "High Load", "Maintenance" };
        public static readonly string[] DispatchStatuses = new string[] { "Pending", "Assigned", "Departed", "Delayed", "Completed" };

        public static int GetProgressPercent(string status)
        {
            switch (status)
            {
                case Scheduled: return 12;
                case Dispatched: return 28;
                case InTransit: return 54;
                case AtCustoms: return 68;
                case Delayed: return 48;
                case OutForDelivery: return 86;
                case Delivered: return 100;
                case Cancelled: return 0;
                default: return 10;
            }
        }

        public static string GetBadgeCss(string status)
        {
            switch (status)
            {
                case Scheduled: return "cl-badge-scheduled";
                case Dispatched: return "cl-badge-dispatched";
                case InTransit: return "cl-badge-transit";
                case AtCustoms: return "cl-badge-customs";
                case OutForDelivery: return "cl-badge-ofd";
                case Delayed: return "cl-badge-delayed";
                case Delivered: return "cl-badge-delivered";
                case Cancelled: return "cl-badge-cancelled";
                default: return "cl-badge-scheduled";
            }
        }

        public static string GetNextStatus(string status)
        {
            switch (status)
            {
                case Scheduled: return Dispatched;
                case Dispatched: return InTransit;
                case InTransit: return AtCustoms;
                case AtCustoms: return OutForDelivery;
                case Delayed: return InTransit;
                case OutForDelivery: return Delivered;
                default: return Delivered;
            }
        }
    }

    public class Warehouse
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public string City { get; set; }
        public string Region { get; set; }
        public string Address { get; set; }
        public string ManagerName { get; set; }
        public string OperationalStatus { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public int Capacity { get; set; }
        public int UtilizedUnits { get; set; }
    }

    public class Driver
    {
        public string Id { get; set; }
        public string FullName { get; set; }
        public string LicenseNo { get; set; }
        public string Phone { get; set; }
        public string AssignedWarehouse { get; set; }
        public string Status { get; set; } // Available, On Route, Off Duty
    }

    public class Vehicle
    {
        public string Id { get; set; }
        public string RegistrationNo { get; set; }
        public string Type { get; set; } // Heavy Truck, Reefer Van, Freight Rail Link, Coastal Feeder
        public double CapacityTons { get; set; }
        public string HomeWarehouse { get; set; }
        public string Status { get; set; } // Active, Maintenance, Idle
    }

    public class DispatchRecord
    {
        public string Id { get; set; }
        public string ShipmentId { get; set; }
        public string ContainerId { get; set; }
        public string WarehouseCode { get; set; }
        public string DestinationCode { get; set; }
        public string DockBay { get; set; }
        public string DriverName { get; set; }
        public string VehicleReg { get; set; }
        public DateTime DepartureUtc { get; set; }
        public DateTime ExpectedArrivalUtc { get; set; }
        public string Status { get; set; } // Pending, Assigned, Departed, Delayed, Completed
        public string Notes { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    public class ShipmentDocument
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; } // Bill of Lading, Customs Invoice, POD, Safety Cert
        public string UploadedBy { get; set; }
        public DateTime UploadedAtUtc { get; set; }
        public string ReferenceCode { get; set; }
    }

    public class TrackingEvent
    {
        public DateTime TimestampUtc { get; set; }
        public string Location { get; set; }
        public string Status { get; set; }
        public string Note { get; set; }
    }

    public class Shipment
    {
        public Shipment()
        {
            Events = new List<TrackingEvent>();
            Documents = new List<ShipmentDocument>();
        }

        public string ShipmentId { get; set; }

        [Required(ErrorMessage = "Container ID is required.")]
        [RegularExpression(@"^[A-Za-z]{4}-[0-9]{6}$", ErrorMessage = "Use format ABCD-123456 (e.g., CLNK-482910).")]
        [Display(Name = "Container ID")]
        public string ContainerId { get; set; }

        [Display(Name = "Manifest / Tracking Ref")]
        public string ManifestNo { get; set; }

        [Required(ErrorMessage = "Origin warehouse is required.")]
        [Display(Name = "Origin Warehouse")]
        public string OriginWarehouse { get; set; }

        [Required(ErrorMessage = "Destination warehouse is required.")]
        [Display(Name = "Destination Warehouse")]
        public string DestinationWarehouse { get; set; }

        [Required(ErrorMessage = "Carrier name is required.")]
        [Display(Name = "Carrier")]
        public string Carrier { get; set; }

        [Required(ErrorMessage = "Cargo description is required.")]
        [Display(Name = "Cargo Description")]
        public string CargoDescription { get; set; }

        [Display(Name = "Container Type")]
        public string ContainerType { get; set; }

        [Range(0.1, 100.0, ErrorMessage = "Weight must be between 0.1 and 100 metric tons.")]
        [Display(Name = "Weight (MT)")]
        public double WeightTons { get; set; }

        [Display(Name = "Dock / Bay")]
        public string DockBay { get; set; }

        [Display(Name = "Priority")]
        public string Priority { get; set; }

        [Required]
        [Display(Name = "Status")]
        public string Status { get; set; }

        [Display(Name = "Current Location")]
        public string CurrentLocation { get; set; }

        [Display(Name = "Dispatch Time (UTC)")]
        public DateTime DispatchTimeUtc { get; set; }

        [Display(Name = "Estimated Arrival (UTC)")]
        public DateTime EtaUtc { get; set; }

        [Display(Name = "Actual Arrival (UTC)")]
        public DateTime? ActualArrivalUtc { get; set; }

        [Display(Name = "Created (UTC)")]
        public DateTime CreatedAtUtc { get; set; }

        [Display(Name = "Last Updated (UTC)")]
        public DateTime LastUpdatedUtc { get; set; }

        [Display(Name = "Dispatcher")]
        public string DispatcherName { get; set; }

        [Display(Name = "Assigned Driver")]
        public string AssignedDriver { get; set; }

        [Display(Name = "Vehicle Registration")]
        public string VehicleDetails { get; set; }

        [Display(Name = "Seal Number")]
        public string SealNumber { get; set; }

        [Display(Name = "Reefer Temp (C)")]
        public double? TemperatureC { get; set; }

        [Display(Name = "Customer Name")]
        public string CustomerName { get; set; }

        [Display(Name = "Customer Email")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string CustomerEmail { get; set; }

        [Display(Name = "Receiver Name")]
        public string ReceiverName { get; set; }

        [Display(Name = "Operational Notes")]
        public string OperationalNotes { get; set; }

        public string PodSignedBy { get; set; }
        public DateTime? PodDeliveredAtUtc { get; set; }
        public string PodNote { get; set; }
        public bool IsArchived { get; set; }

        public List<TrackingEvent> Events { get; set; }
        public List<ShipmentDocument> Documents { get; set; }
    }

    public class AppNotification
    {
        public string Id { get; set; }
        public string Category { get; set; } // Dispatched, Delayed, Arrived, Delivered, Schedule, Warehouse
        public string Title { get; set; }
        public string Message { get; set; }
        public string TargetRef { get; set; }
        public bool IsRead { get; set; }
        public string Severity { get; set; } // Info, Success, Warning, Danger
        public DateTime CreatedAtUtc { get; set; }
    }

    public class ShipmentSummaryStats
    {
        public int Total { get; set; }
        public int Active { get; set; }
        public int Scheduled { get; set; }
        public int Dispatched { get; set; }
        public int InTransit { get; set; }
        public int AtCustoms { get; set; }
        public int OutForDelivery { get; set; }
        public int Delayed { get; set; }
        public int Delivered { get; set; }
        public int PendingDispatches { get; set; }
        public int Archived { get; set; }
        public double TotalWeightTons { get; set; }
        public int OnTimePercent { get; set; }
        public double AvgDeliveryHours { get; set; }
    }

    public class WarehouseStat
    {
        public Warehouse Warehouse { get; set; }
        public int OutboundCount { get; set; }
        public int InboundCount { get; set; }
        public int ActiveCount { get; set; }
        public int DelayedCount { get; set; }
        public int UtilizationPercent { get; set; }
        public int OnTimePercent { get; set; }
    }

    public class TrackingMarkerDto
    {
        public string ShipmentId { get; set; }
        public string ContainerId { get; set; }
        public string ManifestNo { get; set; }
        public string OriginCode { get; set; }
        public string DestCode { get; set; }
        public double OriginLat { get; set; }
        public double OriginLng { get; set; }
        public double DestLat { get; set; }
        public double DestLng { get; set; }
        public double SimLat { get; set; }
        public double SimLng { get; set; }
        public int Progress { get; set; }
        public string Status { get; set; }
        public string Priority { get; set; }
        public string Carrier { get; set; }
        public string Location { get; set; }
        public string EtaLabel { get; set; }
        public string Driver { get; set; }
    }

    public class AnalyticsSeriesPoint
    {
        public string Label { get; set; }
        public int Total { get; set; }
        public int Delivered { get; set; }
        public int Delayed { get; set; }
    }

    public class LandingViewModel
    {
        public ShipmentSummaryStats Stats { get; set; }
        public List<Warehouse> Warehouses { get; set; }
        public List<Shipment> ShowcaseShipments { get; set; }
    }

    public class DashboardViewModel
    {
        public ShipmentSummaryStats Stats { get; set; }
        public List<WarehouseStat> WarehouseStats { get; set; }
        public List<Shipment> RecentShipments { get; set; }
        public List<Shipment> CriticalAlerts { get; set; }
        public List<DispatchRecord> UpcomingDispatches { get; set; }
        public List<TrackingMarkerDto> ActiveMarkers { get; set; }
        public List<AnalyticsSeriesPoint> ActivitySeries { get; set; }
        public int UnreadNotifications { get; set; }
    }

    public class ShipmentListViewModel
    {
        public List<Shipment> Items { get; set; }
        public List<Warehouse> Warehouses { get; set; }
        public string Search { get; set; }
        public string Warehouse { get; set; }
        public string Status { get; set; }
        public string Priority { get; set; }
        public string SortBy { get; set; }
        public bool ShowArchived { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }
    }

    public class LiveTrackingViewModel
    {
        public List<TrackingMarkerDto> Markers { get; set; }
        public List<Warehouse> Warehouses { get; set; }
        public string SelectedId { get; set; }
        public string SearchQuery { get; set; }
    }

    public class DispatchBoardViewModel
    {
        public List<DispatchRecord> Dispatches { get; set; }
        public List<Shipment> Shipments { get; set; }
        public List<Warehouse> Warehouses { get; set; }
        public List<Driver> Drivers { get; set; }
        public List<Vehicle> Vehicles { get; set; }
        public ShipmentSummaryStats Stats { get; set; }
        public string FilterWarehouse { get; set; }
        public string FilterStatus { get; set; }
        public string Search { get; set; }
    }

    public class WarehouseDetailsViewModel
    {
        public WarehouseStat Stat { get; set; }
        public List<Shipment> Inbound { get; set; }
        public List<Shipment> Outbound { get; set; }
        public List<DispatchRecord> Dispatches { get; set; }
        public List<Driver> Drivers { get; set; }
        public List<Vehicle> Vehicles { get; set; }
    }

    public class AnalyticsViewModel
    {
        public ShipmentSummaryStats Stats { get; set; }
        public List<WarehouseStat> WarehouseStats { get; set; }
        public List<AnalyticsSeriesPoint> MonthlySeries { get; set; }
        public List<AnalyticsSeriesPoint> WeeklySeries { get; set; }
        public int DispatchEfficiencyPercent { get; set; }
        public double DelayedPercent { get; set; }
        public string DateRange { get; set; }
    }

    public class SettingsViewModel
    {
        public AppUser CurrentUser { get; set; }
        public List<AppUser> Users { get; set; }
        public List<Driver> Drivers { get; set; }
        public List<Vehicle> Vehicles { get; set; }
        public List<AuditEntry> AuditLogs { get; set; }
        public bool DefaultPasswordActive { get; set; }
        public bool SqlConfigured { get; set; }
        public bool SqlActive { get; set; }
        public string StorageLabel { get; set; }
        public string SqlError { get; set; }
        public string ActiveTab { get; set; }
    }

    public class PublicTrackViewModel
    {
        public string Query { get; set; }
        public bool Searched { get; set; }
        public Shipment Shipment { get; set; }
        public TrackingMarkerDto Marker { get; set; }
        public string OriginCity { get; set; }
        public string DestCity { get; set; }
        public List<string> SampleIds { get; set; }
    }
}
