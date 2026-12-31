using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Web.Hosting;
using CargoLink.Web.Models;
using Newtonsoft.Json;

namespace CargoLink.Web.Data
{
    public class CargoLinkStore
    {
        private static readonly CargoLinkStore _current = new CargoLinkStore();
        public static CargoLinkStore Current { get { return _current; } }

        private readonly object _sync = new object();

        private CargoLinkSqlRepository _sql;
        private bool _sqlActive;
        private bool _bootstrapping;
        private string _lastSqlError;
        private DateTime _lastSqlAttemptUtc;

        private readonly string _shipmentsPath;
        private readonly string _warehousesPath;
        private readonly string _usersPath;
        private readonly string _dispatchesPath;
        private readonly string _driversPath;
        private readonly string _vehiclesPath;
        private readonly string _notificationsPath;
        private readonly string _auditPath;
        private readonly string _inquiriesPath;

        private List<Shipment> _shipments;
        private List<Warehouse> _warehouses;
        private List<AppUser> _users;
        private List<DispatchRecord> _dispatches;
        private List<Driver> _drivers;
        private List<Vehicle> _vehicles;
        private List<AppNotification> _notifications;
        private List<AuditEntry> _audits;
        private List<ShipmentInquiry> _inquiries;

        public CargoLinkStore()
        {
            _shipmentsPath = Resolve("CargoLink:DataFile", "~/App_Data/shipments.json");
            _warehousesPath = Resolve("CargoLink:WarehousesFile", "~/App_Data/warehouses.json");
            _usersPath = Resolve("CargoLink:UsersFile", "~/App_Data/users.json");
            _dispatchesPath = Resolve("CargoLink:DispatchesFile", "~/App_Data/dispatches.json");
            _driversPath = Resolve("CargoLink:DriversFile", "~/App_Data/drivers.json");
            _vehiclesPath = Resolve("CargoLink:VehiclesFile", "~/App_Data/vehicles.json");
            _notificationsPath = Resolve("CargoLink:NotificationsFile", "~/App_Data/notifications.json");
            _auditPath = Resolve("CargoLink:AuditFile", "~/App_Data/audit.json");
            _inquiriesPath = Resolve("CargoLink:InquiriesFile", "~/App_Data/inquiries.json");
        }

        public void EnsureInitialized()
        {
            lock (_sync)
            {
                _bootstrapping = true;
                try
                {
                    // Always ensure baseline JSON defaults are loaded for fallback and initial SQL seeding
                    LoadWarehouses();
                    LoadDrivers();
                    LoadVehicles();
                    LoadShipments();
                    LoadDispatches();
                    LoadUsers();
                    LoadNotifications();
                    LoadAudits();
                    LoadInquiries();
                }
                finally
                {
                    _bootstrapping = false;
                }

                TryActivateSqlLocked(true);
            }
        }

        private void TryActivateSqlLocked(bool force)
        {
            if (_sqlActive || _bootstrapping) return;
            string connStr = CargoLinkSqlRepository.GetConfiguredConnectionString();
            if (string.IsNullOrWhiteSpace(connStr)) return;
            if (!force && (DateTime.UtcNow - _lastSqlAttemptUtc).TotalSeconds < 60) return;

            _lastSqlAttemptUtc = DateTime.UtcNow;
            _bootstrapping = true;
            try
            {
                CargoLinkSqlRepository repo = new CargoLinkSqlRepository(connStr);
                string err;
                if (!repo.TestConnection(out err))
                {
                    _lastSqlError = "Connection failed: " + SanitizeError(err);
                    System.Diagnostics.Trace.TraceWarning("CargoLink Azure SQL unavailable, using App_Data JSON fallback: " + _lastSqlError);
                    return;
                }

                repo.EnsureSchema();

                // Ensure baseline collections are available before seeding empty SQL tables
                if (_warehouses == null) LoadWarehouses();
                if (_drivers == null) LoadDrivers();
                if (_vehicles == null) LoadVehicles();
                if (_shipments == null) LoadShipments();
                if (_dispatches == null) LoadDispatches();
                if (_users == null) LoadUsers();
                if (_notifications == null) LoadNotifications();

                // Seed Azure SQL automatically on first boot if tables are empty
                if (_warehouses != null && !repo.HasAnyRows("Warehouses"))
                {
                    foreach (Warehouse w in _warehouses) repo.UpsertWarehouse(w);
                }
                if (_drivers != null && !repo.HasAnyRows("Drivers"))
                {
                    foreach (Driver d in _drivers) repo.UpsertDriver(d);
                }
                if (_vehicles != null && !repo.HasAnyRows("Vehicles"))
                {
                    foreach (Vehicle v in _vehicles) repo.UpsertVehicle(v);
                }
                if (_shipments != null && !repo.HasAnyRows("Shipments"))
                {
                    foreach (Shipment s in _shipments) repo.UpsertShipment(s);
                }
                if (_dispatches != null && !repo.HasAnyRows("Dispatches"))
                {
                    foreach (DispatchRecord dsp in _dispatches) repo.UpsertDispatch(dsp);
                }
                if (_users != null && !repo.HasAnyRows("Users"))
                {
                    foreach (AppUser u in _users) repo.UpsertUser(u);
                }
                if (_notifications != null && !repo.HasAnyRows("Notifications"))
                {
                    foreach (AppNotification n in _notifications) repo.InsertNotification(n);
                }
                if (!repo.HasAnyRows("AuditLogs"))
                {
                    repo.InsertAudit(new AuditEntry
                    {
                        Id = "AUD-SQLINIT",
                        TimestampUtc = DateTime.UtcNow,
                        ActorEmail = "system",
                        ActorRole = "System",
                        Action = "Azure SQL Activated",
                        Target = "CargoLinkDb",
                        Details = "Schema verified and baseline records seeded into Azure SQL Database.",
                        Severity = "Success"
                    });
                }

                _sql = repo;
                _sqlActive = true;
                _lastSqlError = null;
                System.Diagnostics.Trace.TraceInformation("CargoLink Azure SQL Database connected and active.");
            }
            catch (Exception ex)
            {
                _sqlActive = false;
                _lastSqlError = SanitizeError(ex.Message);
                System.Diagnostics.Trace.TraceError("CargoLink Azure SQL bootstrap error (falling back to JSON): " + ex.ToString());
            }
            finally
            {
                _bootstrapping = false;
            }
        }

        private static string SanitizeError(string msg)
        {
            if (string.IsNullOrWhiteSpace(msg)) return "Unknown SQL error.";
            return msg.Length > 180 ? msg.Substring(0, 180) + "..." : msg;
        }

        public bool IsSqlConnectionConfigured()
        {
            return !string.IsNullOrWhiteSpace(CargoLinkSqlRepository.GetConfiguredConnectionString());
        }

        public bool IsSqlActive()
        {
            lock (_sync) { return _sqlActive; }
        }

        public string GetLastSqlError()
        {
            lock (_sync) { return _lastSqlError; }
        }

        public string GetStorageModeLabel()
        {
            lock (_sync)
            {
                if (_sqlActive) return "Azure SQL Database (Live)";
                if (IsSqlConnectionConfigured()) return "App_Data JSON Fallback (SQL Retry Pending)";
                return "Persistent App_Data JSON";
            }
        }

        // ---------------- WAREHOUSES ----------------
        public List<Warehouse> GetWarehouses()
        {
            lock (_sync) { LoadWarehouses(); return CloneList(_warehouses); }
        }

        public Warehouse FindWarehouse(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            lock (_sync)
            {
                LoadWarehouses();
                Warehouse w = _warehouses.FirstOrDefault(x => string.Equals(x.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
                return w == null ? null : CloneObj(w);
            }
        }

        public bool SaveWarehouse(Warehouse wh, bool isNew, out string error)
        {
            error = null;
            if (wh == null || string.IsNullOrWhiteSpace(wh.Code) || string.IsNullOrWhiteSpace(wh.Name))
            {
                error = "Hub code and name are required.";
                return false;
            }
            lock (_sync)
            {
                LoadWarehouses();
                string code = wh.Code.Trim().ToUpperInvariant();
                Warehouse existing = _warehouses.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));
                if (isNew)
                {
                    if (existing != null) { error = "Hub " + code + " already exists."; return false; }
                    wh.Code = code;
                    wh.OperationalStatus = string.IsNullOrWhiteSpace(wh.OperationalStatus) ? "Operational" : wh.OperationalStatus;
                    wh.Region = string.IsNullOrWhiteSpace(wh.Region) ? "Regional" : wh.Region;
                    wh.Capacity = wh.Capacity <= 0 ? 250 : wh.Capacity;
                    if (wh.Latitude == 0) wh.Latitude = 20.5937;
                    if (wh.Longitude == 0) wh.Longitude = 78.9629;
                    _warehouses.Add(wh);
                }
                else
                {
                    if (existing == null) { error = "Hub not found."; return false; }
                    existing.Name = wh.Name.Trim();
                    existing.City = (wh.City ?? existing.City).Trim();
                    existing.Region = (wh.Region ?? existing.Region).Trim();
                    existing.Address = (wh.Address ?? existing.Address).Trim();
                    existing.ManagerName = (wh.ManagerName ?? existing.ManagerName).Trim();
                    existing.OperationalStatus = string.IsNullOrWhiteSpace(wh.OperationalStatus) ? existing.OperationalStatus : wh.OperationalStatus;
                    if (wh.Capacity > 0) existing.Capacity = wh.Capacity;
                    if (wh.Latitude != 0) existing.Latitude = wh.Latitude;
                    if (wh.Longitude != 0) existing.Longitude = wh.Longitude;
                }
                Warehouse savedWh = isNew ? wh : existing;
                if (_sqlActive) { _sql.UpsertWarehouse(savedWh); }
                else { AtomicWrite(_warehousesPath, _warehouses); }
                return true;
            }
        }

        public bool DeleteWarehouse(string code, out string error)
        {
            error = null;
            lock (_sync)
            {
                LoadWarehouses(); LoadShipments();
                bool inUse = _shipments.Any(s =>
                    string.Equals(s.OriginWarehouse, code, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(s.DestinationWarehouse, code, StringComparison.OrdinalIgnoreCase));
                if (inUse) { error = "Cannot remove hub " + code + " because shipments reference it."; return false; }
                int removed = _warehouses.RemoveAll(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));
                if (removed == 0) { error = "Hub not found."; return false; }
                if (_sqlActive) { _sql.DeleteWarehouse(code.Trim().ToUpperInvariant()); }
                else { AtomicWrite(_warehousesPath, _warehouses); }
                return true;
            }
        }

        public List<WarehouseStat> GetWarehouseStats()
        {
            lock (_sync)
            {
                LoadWarehouses(); LoadShipments();
                List<WarehouseStat> result = new List<WarehouseStat>();
                foreach (Warehouse w in _warehouses)
                {
                    List<Shipment> rel = _shipments.Where(s => !s.IsArchived &&
                        (string.Equals(s.OriginWarehouse, w.Code, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(s.DestinationWarehouse, w.Code, StringComparison.OrdinalIgnoreCase))).ToList();
                    int outbound = rel.Count(s => string.Equals(s.OriginWarehouse, w.Code, StringComparison.OrdinalIgnoreCase));
                    int inbound = rel.Count(s => string.Equals(s.DestinationWarehouse, w.Code, StringComparison.OrdinalIgnoreCase));
                    int active = rel.Count(s => s.Status != ShipmentStatuses.Delivered && s.Status != ShipmentStatuses.Cancelled);
                    int delayed = rel.Count(s => s.Status == ShipmentStatuses.Delayed);
                    int util = w.Capacity > 0 ? Math.Min(100, (int)Math.Round(((w.UtilizedUnits + active * 12) * 100.0) / w.Capacity)) : 0;
                    int onTime = rel.Count > 0 ? (int)Math.Round(((rel.Count - delayed) * 100.0) / rel.Count) : 100;
                    result.Add(new WarehouseStat
                    {
                        Warehouse = CloneObj(w),
                        OutboundCount = outbound,
                        InboundCount = inbound,
                        ActiveCount = active,
                        DelayedCount = delayed,
                        UtilizationPercent = util,
                        OnTimePercent = onTime
                    });
                }
                return result;
            }
        }

        // ---------------- DRIVERS & VEHICLES ----------------
        public List<Driver> GetDrivers() { lock (_sync) { LoadDrivers(); return CloneList(_drivers); } }
        public List<Vehicle> GetVehicles() { lock (_sync) { LoadVehicles(); return CloneList(_vehicles); } }

        public bool AddDriver(Driver d, out string error)
        {
            error = null;
            if (d == null || string.IsNullOrWhiteSpace(d.FullName)) { error = "Driver name is required."; return false; }
            lock (_sync)
            {
                LoadDrivers();
                d.Id = "DRV-" + (100 + _drivers.Count + 1);
                d.Status = string.IsNullOrWhiteSpace(d.Status) ? "Available" : d.Status;
                _drivers.Add(d);
                if (_sqlActive) { _sql.UpsertDriver(d); }
                else { AtomicWrite(_driversPath, _drivers); }
                return true;
            }
        }

        public bool AddVehicle(Vehicle v, out string error)
        {
            error = null;
            if (v == null || string.IsNullOrWhiteSpace(v.RegistrationNo)) { error = "Registration number is required."; return false; }
            lock (_sync)
            {
                LoadVehicles();
                v.Id = "VEH-" + (100 + _vehicles.Count + 1);
                v.RegistrationNo = v.RegistrationNo.Trim().ToUpperInvariant();
                v.Status = string.IsNullOrWhiteSpace(v.Status) ? "Active" : v.Status;
                _vehicles.Add(v);
                if (_sqlActive) { _sql.UpsertVehicle(v); }
                else { AtomicWrite(_vehiclesPath, _vehicles); }
                return true;
            }
        }

        // ---------------- SHIPMENTS ----------------
        public List<Shipment> GetShipments(string search = null, string warehouse = null, string status = null, string priority = null, string sortBy = null, bool includeArchived = false)
        {
            lock (_sync)
            {
                LoadShipments();
                IEnumerable<Shipment> q = _shipments.Where(s => includeArchived ? s.IsArchived : !s.IsArchived);

                if (!string.IsNullOrWhiteSpace(search))
                {
                    string term = search.Trim().ToLowerInvariant();
                    q = q.Where(s =>
                        Contains(s.ShipmentId, term) ||
                        Contains(s.ContainerId, term) ||
                        Contains(s.ManifestNo, term) ||
                        Contains(s.CustomerName, term) ||
                        Contains(s.Carrier, term) ||
                        Contains(s.CargoDescription, term) ||
                        Contains(s.CurrentLocation, term) ||
                        Contains(s.OriginWarehouse, term) ||
                        Contains(s.DestinationWarehouse, term));
                }
                if (!string.IsNullOrWhiteSpace(warehouse))
                {
                    string w = warehouse.Trim();
                    q = q.Where(s => string.Equals(s.OriginWarehouse, w, StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(s.DestinationWarehouse, w, StringComparison.OrdinalIgnoreCase));
                }
                if (!string.IsNullOrWhiteSpace(status))
                {
                    string st = status.Trim();
                    q = q.Where(s => string.Equals(s.Status, st, StringComparison.OrdinalIgnoreCase));
                }
                if (!string.IsNullOrWhiteSpace(priority))
                {
                    string pr = priority.Trim();
                    q = q.Where(s => string.Equals(s.Priority, pr, StringComparison.OrdinalIgnoreCase));
                }

                switch ((sortBy ?? "updated").ToLowerInvariant())
                {
                    case "eta": q = q.OrderBy(s => s.EtaUtc); break;
                    case "container": q = q.OrderBy(s => s.ContainerId); break;
                    case "weight": q = q.OrderByDescending(s => s.WeightTons); break;
                    case "status": q = q.OrderBy(s => s.Status).ThenBy(s => s.EtaUtc); break;
                    case "priority": q = q.OrderBy(s => s.Priority == "Critical" ? 0 : (s.Priority == "Express" ? 1 : 2)); break;
                    default: q = q.OrderByDescending(s => s.LastUpdatedUtc); break;
                }
                return q.Select(CloneObj).ToList();
            }
        }

        public Shipment FindShipment(string reference)
        {
            if (string.IsNullOrWhiteSpace(reference)) return null;
            string r = reference.Trim();
            lock (_sync)
            {
                LoadShipments();
                Shipment s = _shipments.FirstOrDefault(x =>
                    string.Equals(x.ContainerId, r, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(x.ShipmentId, r, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(x.ManifestNo, r, StringComparison.OrdinalIgnoreCase));
                return s == null ? null : CloneObj(s);
            }
        }

        public List<Shipment> GetShipmentsByIds(IEnumerable<string> ids)
        {
            if (ids == null) return new List<Shipment>();
            HashSet<string> set = new HashSet<string>(ids.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()), StringComparer.OrdinalIgnoreCase);
            lock (_sync)
            {
                LoadShipments();
                return _shipments.Where(s => set.Contains(s.ContainerId) || set.Contains(s.ShipmentId)).Select(CloneObj).ToList();
            }
        }

        public List<Shipment> GetShipmentsByCustomerEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return new List<Shipment>();
            lock (_sync)
            {
                LoadShipments();
                return _shipments.Where(s => !s.IsArchived && string.Equals(s.CustomerEmail, email.Trim(), StringComparison.OrdinalIgnoreCase))
                                 .OrderByDescending(s => s.LastUpdatedUtc).Select(CloneObj).ToList();
            }
        }

        public ShipmentSummaryStats GetSummaryStats()
        {
            lock (_sync)
            {
                LoadShipments(); LoadDispatches();
                List<Shipment> live = _shipments.Where(s => !s.IsArchived).ToList();
                ShipmentSummaryStats st = new ShipmentSummaryStats();
                st.Total = live.Count;
                st.Archived = _shipments.Count(s => s.IsArchived);
                st.Scheduled = live.Count(s => s.Status == ShipmentStatuses.Scheduled);
                st.Dispatched = live.Count(s => s.Status == ShipmentStatuses.Dispatched);
                st.InTransit = live.Count(s => s.Status == ShipmentStatuses.InTransit);
                st.AtCustoms = live.Count(s => s.Status == ShipmentStatuses.AtCustoms);
                st.OutForDelivery = live.Count(s => s.Status == ShipmentStatuses.OutForDelivery);
                st.Delayed = live.Count(s => s.Status == ShipmentStatuses.Delayed);
                st.Delivered = live.Count(s => s.Status == ShipmentStatuses.Delivered);
                st.Active = live.Count(s => s.Status != ShipmentStatuses.Delivered && s.Status != ShipmentStatuses.Cancelled);
                st.PendingDispatches = _dispatches.Count(d => d.Status == "Pending" || d.Status == "Assigned");
                st.TotalWeightTons = Math.Round(live.Sum(s => s.WeightTons), 1);
                st.OnTimePercent = st.Total > 0 ? (int)Math.Round(((st.Total - st.Delayed) * 100.0) / st.Total) : 100;

                List<Shipment> delivered = live.Where(s => s.Status == ShipmentStatuses.Delivered && s.ActualArrivalUtc.HasValue).ToList();
                st.AvgDeliveryHours = delivered.Count > 0
                    ? Math.Round(delivered.Average(s => Math.Max(4.0, (s.ActualArrivalUtc.Value - s.DispatchTimeUtc).TotalHours)), 1)
                    : 31.4;
                return st;
            }
        }

        public bool AddShipment(Shipment s, string actorEmail, out string error)
        {
            error = null;
            if (s == null || string.IsNullOrWhiteSpace(s.ContainerId)) { error = "Container ID is required."; return false; }
            lock (_sync)
            {
                LoadShipments(); LoadDispatches();
                string cid = s.ContainerId.Trim().ToUpperInvariant();
                if (_shipments.Any(x => string.Equals(x.ContainerId, cid, StringComparison.OrdinalIgnoreCase)))
                {
                    error = "Container ID " + cid + " already exists.";
                    return false;
                }
                DateTime now = DateTime.UtcNow;
                s.ShipmentId = string.IsNullOrWhiteSpace(s.ShipmentId) ? "SHP-" + (2000 + _shipments.Count + 1) : s.ShipmentId;
                s.ContainerId = cid;
                s.ManifestNo = string.IsNullOrWhiteSpace(s.ManifestNo) ? "MNF-" + now.ToString("yyMM") + "-" + (1000 + _shipments.Count + 1) : s.ManifestNo.Trim().ToUpperInvariant();
                s.ContainerType = string.IsNullOrWhiteSpace(s.ContainerType) ? "40ft High Cube" : s.ContainerType;
                s.Priority = string.IsNullOrWhiteSpace(s.Priority) ? "Standard" : s.Priority;
                s.Status = string.IsNullOrWhiteSpace(s.Status) ? ShipmentStatuses.Scheduled : s.Status;
                s.DockBay = string.IsNullOrWhiteSpace(s.DockBay) ? "Bay A1" : s.DockBay.Trim();
                s.DispatchTimeUtc = s.DispatchTimeUtc == default(DateTime) ? now : DateTime.SpecifyKind(s.DispatchTimeUtc, DateTimeKind.Utc);
                s.EtaUtc = s.EtaUtc == default(DateTime) ? now.AddDays(2) : DateTime.SpecifyKind(s.EtaUtc, DateTimeKind.Utc);
                s.CreatedAtUtc = now;
                s.LastUpdatedUtc = now;
                s.IsArchived = false;
                Warehouse origin = FindWarehouse(s.OriginWarehouse);
                s.CurrentLocation = string.IsNullOrWhiteSpace(s.CurrentLocation) ? (origin != null ? origin.Name : s.OriginWarehouse) : s.CurrentLocation.Trim();
                s.Events = new List<TrackingEvent>
                {
                    new TrackingEvent { TimestampUtc = now, Location = s.CurrentLocation, Status = s.Status, Note = "Shipment registered and allocated to " + s.DockBay + "." }
                };
                s.Documents = new List<ShipmentDocument>
                {
                    new ShipmentDocument { Id = "DOC-" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant(), Name = "Bill of Lading - " + s.ManifestNo, Category = "Bill of Lading", UploadedBy = actorEmail ?? "system", UploadedAtUtc = now, ReferenceCode = s.ManifestNo }
                };
                _shipments.Insert(0, s);
                if (_sqlActive) { _sql.UpsertShipment(s); }
                else { AtomicWrite(_shipmentsPath, _shipments); }

                // Create matching dispatch schedule entry automatically
                DispatchRecord autoDsp = new DispatchRecord
                {
                    Id = "DSP-" + (3000 + _dispatches.Count + 1),
                    ShipmentId = s.ShipmentId,
                    ContainerId = s.ContainerId,
                    WarehouseCode = s.OriginWarehouse,
                    DestinationCode = s.DestinationWarehouse,
                    DockBay = s.DockBay,
                    DriverName = string.IsNullOrWhiteSpace(s.AssignedDriver) ? "Unassigned" : s.AssignedDriver,
                    VehicleReg = string.IsNullOrWhiteSpace(s.VehicleDetails) ? "TBD" : s.VehicleDetails,
                    DepartureUtc = s.DispatchTimeUtc,
                    ExpectedArrivalUtc = s.EtaUtc,
                    Status = s.Status == ShipmentStatuses.Scheduled ? "Pending" : "Departed",
                    Notes = s.OperationalNotes ?? "Auto-scheduled from shipment manifest.",
                    UpdatedAtUtc = now
                };
                _dispatches.Insert(0, autoDsp);
                if (_sqlActive) { _sql.UpsertDispatch(autoDsp); }
                else { AtomicWrite(_dispatchesPath, _dispatches); }
                return true;
            }
        }

        public bool UpdateShipment(Shipment updated, string eventNote, out string error)
        {
            error = null;
            lock (_sync)
            {
                LoadShipments();
                Shipment e = _shipments.FirstOrDefault(x => string.Equals(x.ContainerId, updated.ContainerId, StringComparison.OrdinalIgnoreCase));
                if (e == null) { error = "Shipment not found."; return false; }

                bool changed = !string.Equals(e.Status, updated.Status, StringComparison.OrdinalIgnoreCase);
                DateTime now = DateTime.UtcNow;

                e.ManifestNo = string.IsNullOrWhiteSpace(updated.ManifestNo) ? e.ManifestNo : updated.ManifestNo.Trim().ToUpperInvariant();
                e.OriginWarehouse = updated.OriginWarehouse;
                e.DestinationWarehouse = updated.DestinationWarehouse;
                e.Carrier = updated.Carrier;
                e.CargoDescription = updated.CargoDescription;
                e.ContainerType = updated.ContainerType;
                e.WeightTons = updated.WeightTons;
                e.DockBay = updated.DockBay;
                e.Priority = updated.Priority;
                e.Status = updated.Status;
                e.CurrentLocation = string.IsNullOrWhiteSpace(updated.CurrentLocation) ? e.CurrentLocation : updated.CurrentLocation.Trim();
                e.EtaUtc = DateTime.SpecifyKind(updated.EtaUtc, DateTimeKind.Utc);
                e.DispatcherName = updated.DispatcherName;
                e.AssignedDriver = updated.AssignedDriver;
                e.VehicleDetails = updated.VehicleDetails;
                e.SealNumber = updated.SealNumber;
                e.TemperatureC = updated.TemperatureC;
                e.CustomerName = updated.CustomerName;
                e.CustomerEmail = string.IsNullOrWhiteSpace(updated.CustomerEmail) ? e.CustomerEmail : updated.CustomerEmail.Trim().ToLowerInvariant();
                e.ReceiverName = updated.ReceiverName;
                e.OperationalNotes = updated.OperationalNotes;
                e.LastUpdatedUtc = now;
                if (updated.Status == ShipmentStatuses.Delivered && !e.ActualArrivalUtc.HasValue) e.ActualArrivalUtc = now;

                if (e.Events == null) e.Events = new List<TrackingEvent>();
                if (changed || !string.IsNullOrWhiteSpace(eventNote))
                {
                    e.Events.Insert(0, new TrackingEvent
                    {
                        TimestampUtc = now,
                        Location = e.CurrentLocation,
                        Status = e.Status,
                        Note = string.IsNullOrWhiteSpace(eventNote) ? "Shipment updated." : eventNote.Trim()
                    });
                }
                if (_sqlActive) { _sql.UpsertShipment(e); }
                else { AtomicWrite(_shipmentsPath, _shipments); }
                return true;
            }
        }

        public bool UpdateShipmentStatus(string containerId, string newStatus, string location, string note, out string error)
        {
            error = null;
            lock (_sync)
            {
                LoadShipments();
                Shipment e = _shipments.FirstOrDefault(x => string.Equals(x.ContainerId, containerId, StringComparison.OrdinalIgnoreCase));
                if (e == null) { error = "Shipment not found."; return false; }

                DateTime now = DateTime.UtcNow;
                e.Status = newStatus.Trim();
                if (!string.IsNullOrWhiteSpace(location)) e.CurrentLocation = location.Trim();
                else if (e.Status == ShipmentStatuses.Delivered)
                {
                    Warehouse dest = FindWarehouse(e.DestinationWarehouse);
                    e.CurrentLocation = dest != null ? dest.Name : e.DestinationWarehouse;
                }
                if (e.Status == ShipmentStatuses.Delivered) e.ActualArrivalUtc = now;
                e.LastUpdatedUtc = now;

                if (e.Events == null) e.Events = new List<TrackingEvent>();
                e.Events.Insert(0, new TrackingEvent
                {
                    TimestampUtc = now,
                    Location = e.CurrentLocation,
                    Status = e.Status,
                    Note = string.IsNullOrWhiteSpace(note) ? "Status transitioned to " + e.Status + "." : note.Trim()
                });
                if (_sqlActive) { _sql.UpsertShipment(e); }
                else { AtomicWrite(_shipmentsPath, _shipments); }
                return true;
            }
        }

        public bool RecordPod(string containerId, string signedBy, string note, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(signedBy)) { error = "Recipient signature name is required."; return false; }
            lock (_sync)
            {
                LoadShipments();
                Shipment e = _shipments.FirstOrDefault(x => string.Equals(x.ContainerId, containerId, StringComparison.OrdinalIgnoreCase));
                if (e == null) { error = "Shipment not found."; return false; }

                DateTime now = DateTime.UtcNow;
                Warehouse dest = FindWarehouse(e.DestinationWarehouse);
                e.Status = ShipmentStatuses.Delivered;
                e.CurrentLocation = dest != null ? dest.Name : e.DestinationWarehouse;
                e.ActualArrivalUtc = now;
                e.PodSignedBy = signedBy.Trim();
                e.PodDeliveredAtUtc = now;
                e.PodNote = string.IsNullOrWhiteSpace(note) ? "Signed Proof of Delivery recorded." : note.Trim();
                e.LastUpdatedUtc = now;

                if (e.Events == null) e.Events = new List<TrackingEvent>();
                e.Events.Insert(0, new TrackingEvent { TimestampUtc = now, Location = e.CurrentLocation, Status = ShipmentStatuses.Delivered, Note = "POD signed by " + e.PodSignedBy + ". " + e.PodNote });
                if (e.Documents == null) e.Documents = new List<ShipmentDocument>();
                e.Documents.Add(new ShipmentDocument { Id = "DOC-" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant(), Name = "Proof of Delivery - " + e.ContainerId, Category = "POD", UploadedBy = signedBy.Trim(), UploadedAtUtc = now, ReferenceCode = "POD-" + e.ContainerId });

                if (_sqlActive) { _sql.UpsertShipment(e); }
                else { AtomicWrite(_shipmentsPath, _shipments); }
                return true;
            }
        }

        public bool AddDocument(string containerId, string docName, string category, string referenceCode, string uploadedBy, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(docName)) { error = "Document name is required."; return false; }
            lock (_sync)
            {
                LoadShipments();
                Shipment e = _shipments.FirstOrDefault(x => string.Equals(x.ContainerId, containerId, StringComparison.OrdinalIgnoreCase));
                if (e == null) { error = "Shipment not found."; return false; }
                if (e.Documents == null) e.Documents = new List<ShipmentDocument>();
                e.Documents.Add(new ShipmentDocument
                {
                    Id = "DOC-" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant(),
                    Name = docName.Trim(),
                    Category = string.IsNullOrWhiteSpace(category) ? "Manifest" : category.Trim(),
                    UploadedBy = uploadedBy,
                    UploadedAtUtc = DateTime.UtcNow,
                    ReferenceCode = (referenceCode ?? "").Trim()
                });
                e.LastUpdatedUtc = DateTime.UtcNow;
                if (_sqlActive) { _sql.UpsertShipment(e); }
                else { AtomicWrite(_shipmentsPath, _shipments); }
                return true;
            }
        }

        public bool SetArchived(string containerId, bool archived)
        {
            lock (_sync)
            {
                LoadShipments();
                Shipment e = _shipments.FirstOrDefault(x => string.Equals(x.ContainerId, containerId, StringComparison.OrdinalIgnoreCase));
                if (e == null) return false;
                e.IsArchived = archived;
                e.LastUpdatedUtc = DateTime.UtcNow;
                if (_sqlActive) { _sql.UpsertShipment(e); }
                else { AtomicWrite(_shipmentsPath, _shipments); }
                return true;
            }
        }

        public bool DeleteShipment(string containerId)
        {
            lock (_sync)
            {
                LoadShipments();
                int removed = _shipments.RemoveAll(x => string.Equals(x.ContainerId, containerId, StringComparison.OrdinalIgnoreCase));
                if (removed > 0) { if (_sqlActive) { _sql.DeleteShipment(containerId); } else { AtomicWrite(_shipmentsPath, _shipments); } return true; }
                return false;
            }
        }

        // ---------------- DISPATCHES ----------------
        public List<DispatchRecord> GetDispatches(string warehouse = null, string status = null, string search = null)
        {
            lock (_sync)
            {
                LoadDispatches();
                IEnumerable<DispatchRecord> q = _dispatches;
                if (!string.IsNullOrWhiteSpace(warehouse))
                    q = q.Where(d => string.Equals(d.WarehouseCode, warehouse, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrWhiteSpace(status))
                    q = q.Where(d => string.Equals(d.Status, status, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrWhiteSpace(search))
                {
                    string t = search.Trim().ToLowerInvariant();
                    q = q.Where(d => Contains(d.Id, t) || Contains(d.ContainerId, t) || Contains(d.DriverName, t) || Contains(d.VehicleReg, t) || Contains(d.DockBay, t));
                }
                return q.OrderBy(d => d.Status == "Delayed" ? 0 : (d.Status == "Pending" ? 1 : (d.Status == "Assigned" ? 2 : 3)))
                        .ThenBy(d => d.DepartureUtc)
                        .Select(CloneObj).ToList();
            }
        }

        public bool UpdateDispatch(string dispatchId, string driverName, string vehicleReg, string dockBay, string status, string notes, out string error)
        {
            error = null;
            lock (_sync)
            {
                LoadDispatches();
                DispatchRecord d = _dispatches.FirstOrDefault(x => string.Equals(x.Id, dispatchId, StringComparison.OrdinalIgnoreCase));
                if (d == null) { error = "Dispatch record not found."; return false; }
                d.DriverName = string.IsNullOrWhiteSpace(driverName) ? d.DriverName : driverName.Trim();
                d.VehicleReg = string.IsNullOrWhiteSpace(vehicleReg) ? d.VehicleReg : vehicleReg.Trim().ToUpperInvariant();
                d.DockBay = string.IsNullOrWhiteSpace(dockBay) ? d.DockBay : dockBay.Trim();
                d.Status = string.IsNullOrWhiteSpace(status) ? d.Status : status.Trim();
                d.Notes = (notes ?? "").Trim();
                d.UpdatedAtUtc = DateTime.UtcNow;
                if (_sqlActive) { _sql.UpsertDispatch(d); }
                else { AtomicWrite(_dispatchesPath, _dispatches); }
                return true;
            }
        }

        // ---------------- NOTIFICATIONS ----------------
        public List<AppNotification> GetNotifications(bool unreadOnly = false)
        {
            lock (_sync)
            {
                LoadNotifications();
                IEnumerable<AppNotification> q = _notifications;
                if (unreadOnly) q = q.Where(n => !n.IsRead);
                return q.OrderByDescending(n => n.CreatedAtUtc).Select(CloneObj).ToList();
            }
        }

        public int GetUnreadNotificationCount()
        {
            lock (_sync)
            {
                TryActivateSqlLocked(false);
                if (_sqlActive) return _sql.GetUnreadNotificationCount();
                LoadNotifications();
                return _notifications.Count(n => !n.IsRead);
            }
        }

        public void AddNotification(string category, string title, string message, string targetRef, string severity)
        {
            lock (_sync)
            {
                LoadNotifications();
                AppNotification note = new AppNotification
                {
                    Id = "NTF-" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant(),
                    Category = category,
                    Title = title,
                    Message = message,
                    TargetRef = targetRef ?? "",
                    Severity = string.IsNullOrWhiteSpace(severity) ? "Info" : severity,
                    IsRead = false,
                    CreatedAtUtc = DateTime.UtcNow
                };
                _notifications.Insert(0, note);
                if (_notifications.Count > 150) _notifications.RemoveRange(150, _notifications.Count - 150);
                if (_sqlActive) { _sql.InsertNotification(note); }
                else { AtomicWrite(_notificationsPath, _notifications); }
            }
        }

        public void MarkNotificationRead(string id)
        {
            lock (_sync)
            {
                LoadNotifications();
                AppNotification n = _notifications.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                if (n != null) { n.IsRead = true; if (_sqlActive) { _sql.MarkNotificationRead(id); } else { AtomicWrite(_notificationsPath, _notifications); } }
            }
        }

        public void MarkAllNotificationsRead()
        {
            lock (_sync)
            {
                LoadNotifications();
                foreach (AppNotification n in _notifications) n.IsRead = true;
                if (_sqlActive) { _sql.MarkAllNotificationsRead(); } else { AtomicWrite(_notificationsPath, _notifications); }
            }
        }

        public void ClearReadNotifications()
        {
            lock (_sync)
            {
                LoadNotifications();
                _notifications.RemoveAll(n => n.IsRead);
                if (_sqlActive) { _sql.ClearReadNotifications(); } else { AtomicWrite(_notificationsPath, _notifications); }
            }
        }

        // ---------------- USERS ----------------
        public List<AppUser> GetUsers()
        {
            lock (_sync)
            {
                LoadUsers();
                return _users.OrderBy(u => u.Role == CargoLinkRoles.Administrator ? 0 : (u.Role == CargoLinkRoles.LogisticsManager ? 1 : (u.Role == CargoLinkRoles.Dispatcher ? 2 : (u.Role == CargoLinkRoles.WarehouseOperator ? 3 : 4))))
                             .ThenBy(u => u.FullName)
                             .Select(CloneObj).ToList();
            }
        }

        public AppUser GetUserById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            lock (_sync) { LoadUsers(); AppUser u = _users.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)); return u == null ? null : CloneObj(u); }
        }

        public AppUser GetUserByEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return null;
            lock (_sync)
            {
                TryActivateSqlLocked(false);
                if (_sqlActive) return _sql.GetUserByEmail(email.Trim());
                LoadUsers();
                AppUser u = _users.FirstOrDefault(x => string.Equals(x.Email, email.Trim(), StringComparison.OrdinalIgnoreCase));
                return u == null ? null : CloneObj(u);
            }
        }

        public AppUser AuthenticateUser(string email, string password, out string error)
        {
            error = null;
            lock (_sync)
            {
                LoadUsers();
                AppUser u = _users.FirstOrDefault(x => string.Equals(x.Email, (email ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                if (u == null || !PasswordHasher.VerifyPassword(password, u.PasswordHash, u.PasswordSalt))
                {
                    error = "Invalid email or password.";
                    return null;
                }
                if (!u.IsActive) { error = "Account disabled by Administrator."; return null; }
                u.Role = CargoLinkRoles.Normalize(u.Role);
                u.LastLoginUtc = DateTime.UtcNow;
                if (_sqlActive) { try { _sql.UpsertUser(u); } catch (Exception ex) { System.Diagnostics.Trace.TraceWarning("SQL LastLogin update skipped: " + ex.Message); } }
                else { TryAtomicWrite(_usersPath, _users); }
                return CloneObj(u);
            }
        }

        public bool RegisterUser(string fullName, string email, string company, string phone, string password, string role, out AppUser created, out string error)
        {
            created = null; error = null;
            lock (_sync)
            {
                LoadUsers();
                string norm = (email ?? "").Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(norm)) { error = "Email is required."; return false; }
                if (_users.Any(x => string.Equals(x.Email, norm, StringComparison.OrdinalIgnoreCase))) { error = "An account with this email already exists."; return false; }
                string hash, salt;
                PasswordHasher.HashPassword(password, out hash, out salt);
                AppUser u = new AppUser
                {
                    Id = "USR-" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant(),
                    FullName = string.IsNullOrWhiteSpace(fullName) ? norm : fullName.Trim(),
                    Email = norm,
                    Company = (company ?? "").Trim(),
                    Phone = (phone ?? "").Trim(),
                    Role = CargoLinkRoles.Normalize(role),
                    PasswordHash = hash,
                    PasswordSalt = salt,
                    IsActive = true,
                    MustChangePassword = false,
                    CreatedAtUtc = DateTime.UtcNow,
                    SavedContainers = new List<string>()
                };
                _users.Add(u);
                if (_sqlActive) { _sql.UpsertUser(u); } else { AtomicWrite(_usersPath, _users); }
                created = CloneObj(u);
                return true;
            }
        }

        public bool UpdateUserProfile(string email, string fullName, string company, string phone, out string error)
        {
            error = null;
            lock (_sync)
            {
                LoadUsers();
                AppUser u = _users.FirstOrDefault(x => string.Equals(x.Email, email, StringComparison.OrdinalIgnoreCase));
                if (u == null) { error = "User not found."; return false; }
                u.FullName = fullName.Trim();
                u.Company = (company ?? "").Trim();
                u.Phone = (phone ?? "").Trim();
                if (_sqlActive) { _sql.UpsertUser(u); } else { AtomicWrite(_usersPath, _users); }
                return true;
            }
        }

        public bool ChangeUserPassword(string email, string currentPassword, string newPassword, bool bypassCurrent, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 8) { error = "Password must be at least 8 characters."; return false; }
            lock (_sync)
            {
                LoadUsers();
                AppUser u = _users.FirstOrDefault(x => string.Equals(x.Email, email, StringComparison.OrdinalIgnoreCase));
                if (u == null) { error = "User not found."; return false; }
                if (!bypassCurrent && !PasswordHasher.VerifyPassword(currentPassword, u.PasswordHash, u.PasswordSalt))
                {
                    error = "Current password is incorrect."; return false;
                }
                string hash, salt;
                PasswordHasher.HashPassword(newPassword, out hash, out salt);
                u.PasswordHash = hash; u.PasswordSalt = salt; u.MustChangePassword = false;
                if (_sqlActive) { _sql.UpsertUser(u); } else { AtomicWrite(_usersPath, _users); }
                return true;
            }
        }

        public bool UpdateUserAccess(string userId, string newRole, bool isActive, out string error)
        {
            error = null;
            lock (_sync)
            {
                LoadUsers();
                AppUser u = _users.FirstOrDefault(x => string.Equals(x.Id, userId, StringComparison.OrdinalIgnoreCase));
                if (u == null) { error = "User not found."; return false; }
                string role = CargoLinkRoles.Normalize(newRole);
                if (u.Role == CargoLinkRoles.Administrator && (!isActive || role != CargoLinkRoles.Administrator))
                {
                    if (_users.Count(x => x.Id != u.Id && x.Role == CargoLinkRoles.Administrator && x.IsActive) == 0)
                    {
                        error = "Cannot disable or demote the last active Administrator.";
                        return false;
                    }
                }
                u.Role = role;
                u.IsActive = isActive;
                if (_sqlActive) { _sql.UpsertUser(u); } else { AtomicWrite(_usersPath, _users); }
                return true;
            }
        }

        public bool DeleteUser(string userId, out string error)
        {
            error = null;
            lock (_sync)
            {
                LoadUsers();
                AppUser u = _users.FirstOrDefault(x => string.Equals(x.Id, userId, StringComparison.OrdinalIgnoreCase));
                if (u == null) { error = "User not found."; return false; }
                if (u.Role == CargoLinkRoles.Administrator && _users.Count(x => x.Id != u.Id && x.Role == CargoLinkRoles.Administrator) == 0)
                {
                    error = "Cannot delete the last Administrator."; return false;
                }
                _users.Remove(u);
                if (_sqlActive) { _sql.DeleteUser(userId); } else { AtomicWrite(_usersPath, _users); }
                return true;
            }
        }

        public bool ToggleWatchlist(string email, string containerId, out bool isSaved)
        {
            isSaved = false;
            lock (_sync)
            {
                LoadUsers();
                AppUser u = _users.FirstOrDefault(x => string.Equals(x.Email, email, StringComparison.OrdinalIgnoreCase));
                if (u == null) return false;
                if (u.SavedContainers == null) u.SavedContainers = new List<string>();
                string cid = containerId.Trim().ToUpperInvariant();
                int idx = u.SavedContainers.FindIndex(x => string.Equals(x, cid, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) { u.SavedContainers.RemoveAt(idx); isSaved = false; }
                else { u.SavedContainers.Add(cid); isSaved = true; }
                if (_sqlActive) { _sql.UpsertUser(u); } else { AtomicWrite(_usersPath, _users); }
                return true;
            }
        }

        // ---------------- AUDIT & INQUIRIES ----------------
        public void LogAudit(string actorEmail, string actorRole, string action, string target, string details, string severity = "Info")
        {
            lock (_sync)
            {
                LoadAudits();
                AuditEntry entry = new AuditEntry
                {
                    Id = "AUD-" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant(),
                    TimestampUtc = DateTime.UtcNow,
                    ActorEmail = string.IsNullOrWhiteSpace(actorEmail) ? "system" : actorEmail,
                    ActorRole = string.IsNullOrWhiteSpace(actorRole) ? "System" : actorRole,
                    Action = action,
                    Target = target ?? "-",
                    Details = details ?? "",
                    Severity = severity
                };
                _audits.Insert(0, entry);
                if (_audits.Count > 400) _audits.RemoveRange(400, _audits.Count - 400);
                if (_sqlActive) { try { _sql.InsertAudit(entry); } catch (Exception ex) { System.Diagnostics.Trace.TraceWarning("SQL audit write skipped: " + ex.Message); } }
                else { TryAtomicWrite(_auditPath, _audits); }
            }
        }

        public List<AuditEntry> GetAudits(int take = 100) { lock (_sync) { LoadAudits(); return _audits.Take(take).Select(CloneObj).ToList(); } }
        public List<ShipmentInquiry> GetInquiries() { lock (_sync) { LoadInquiries(); return _inquiries.OrderByDescending(i => i.UpdatedAtUtc).Select(CloneObj).ToList(); } }
        public List<ShipmentInquiry> GetInquiriesByUser(string email) { lock (_sync) { LoadInquiries(); return _inquiries.Where(i => string.Equals(i.UserEmail, email, StringComparison.OrdinalIgnoreCase)).OrderByDescending(i => i.UpdatedAtUtc).Select(CloneObj).ToList(); } }

        public ShipmentInquiry CreateInquiry(string email, string name, string cid, string category, string subject, string msg)
        {
            lock (_sync)
            {
                LoadInquiries();
                DateTime now = DateTime.UtcNow;
                ShipmentInquiry q = new ShipmentInquiry
                {
                    Id = "INQ-" + (1000 + _inquiries.Count + 1),
                    UserEmail = email, UserName = name,
                    ContainerId = (cid ?? "").Trim().ToUpperInvariant(),
                    Category = string.IsNullOrWhiteSpace(category) ? "General" : category,
                    Subject = (subject ?? "").Trim(), Message = (msg ?? "").Trim(),
                    Status = "Open", CreatedAtUtc = now, UpdatedAtUtc = now
                };
                _inquiries.Insert(0, q);
                if (_sqlActive) { _sql.UpsertInquiry(q); } else { AtomicWrite(_inquiriesPath, _inquiries); }
                return CloneObj(q);
            }
        }

        public bool RespondInquiry(string id, string status, string note, string by, out string error)
        {
            error = null;
            lock (_sync)
            {
                LoadInquiries();
                ShipmentInquiry q = _inquiries.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                if (q == null) { error = "Inquiry not found."; return false; }
                q.Status = status; q.ResponseNote = (note ?? "").Trim(); q.RespondedBy = by; q.UpdatedAtUtc = DateTime.UtcNow;
                if (_sqlActive) { _sql.UpsertInquiry(q); } else { AtomicWrite(_inquiriesPath, _inquiries); }
                return true;
            }
        }

        // ---------------- LOADERS & SEEDING ----------------
        private void LoadWarehouses()
        {
            TryActivateSqlLocked(false);
            if (_sqlActive) { _warehouses = _sql.LoadWarehouses(); return; }
            if (_warehouses != null) return;
            _warehouses = TryRead<List<Warehouse>>(_warehousesPath);
            if (_warehouses == null || _warehouses.Count == 0)
            {
                _warehouses = new List<Warehouse>
                {
                    new Warehouse { Code="BOM-01", Name="Mumbai JNPT Hub", City="Navi Mumbai", Region="West", Address="Nhava Sheva Logistics Zone, Sector 4", ManagerName="Rajesh Deshmukh", OperationalStatus="Operational", Latitude=18.9490, Longitude=72.9522, Capacity=420, UtilizedUnits=248 },
                    new Warehouse { Code="DEL-02", Name="Delhi NCR Inland Depot", City="Gurugram", Region="North", Address="IMT Manesar Freight Corridor, Block C", ManagerName="Vikram Kulkarni", OperationalStatus="High Load", Latitude=28.4595, Longitude=77.0266, Capacity=380, UtilizedUnits=296 },
                    new Warehouse { Code="MAA-03", Name="Chennai Port Terminal", City="Chennai", Region="South", Address="Ennore Expressway Cargo Park", ManagerName="Karthik Nair", OperationalStatus="Operational", Latitude=13.0827, Longitude=80.2707, Capacity=350, UtilizedUnits=195 },
                    new Warehouse { Code="BLR-04", Name="Bengaluru South Fulfillment", City="Bengaluru", Region="South", Address="Bommasandra Industrial Area Phase 2", ManagerName="Deepak Rao", OperationalStatus="Operational", Latitude=12.9716, Longitude=77.5946, Capacity=310, UtilizedUnits=184 },
                    new Warehouse { Code="CCU-05", Name="Kolkata Haldia Gateway", City="Kolkata", Region="East", Address="Haldia Dock Complex, Berth 7", ManagerName="Sourav Banerjee", OperationalStatus="High Load", Latitude=22.5726, Longitude=88.3639, Capacity=260, UtilizedUnits=202 },
                    new Warehouse { Code="HYD-06", Name="Hyderabad Shamshabad Cargo", City="Hyderabad", Region="South-Central", Address="RGIA Aero Cargo SEZ, Gate 3", ManagerName="Sneha Reddy", OperationalStatus="Operational", Latitude=17.3850, Longitude=78.4867, Capacity=290, UtilizedUnits=150 },
                    new Warehouse { Code="AMD-07", Name="Ahmedabad Sanand Park", City="Ahmedabad", Region="West", Address="Sanand-Viramgam Auto Corridor", ManagerName="Manish Patel", OperationalStatus="Operational", Latitude=23.0225, Longitude=72.5714, Capacity=240, UtilizedUnits=118 },
                    new Warehouse { Code="COK-08", Name="Kochi Vallarpadam Hub", City="Kochi", Region="South", Address="ICTT Vallarpadam Container Road", ManagerName="Arjun Menon", OperationalStatus="Operational", Latitude=9.9312, Longitude=76.2673, Capacity=210, UtilizedUnits=104 }
                };
                AtomicWrite(_warehousesPath, _warehouses);
            }
        }

        private void LoadDrivers()
        {
            TryActivateSqlLocked(false);
            if (_sqlActive) { _drivers = _sql.LoadDrivers(); return; }
            if (_drivers != null) return;
            _drivers = TryRead<List<Driver>>(_driversPath);
            if (_drivers == null || _drivers.Count == 0)
            {
                _drivers = new List<Driver>
                {
                    new Driver { Id="DRV-101", FullName="Suresh Yadav", LicenseNo="MH-04-2021-8812", Phone="+91 98201 11001", AssignedWarehouse="BOM-01", Status="On Route" },
                    new Driver { Id="DRV-102", FullName="Harpreet Singh", LicenseNo="DL-01-2020-4429", Phone="+91 98110 22002", AssignedWarehouse="DEL-02", Status="On Route" },
                    new Driver { Id="DRV-103", FullName="Murugan Selvam", LicenseNo="TN-09-2022-7741", Phone="+91 98400 33003", AssignedWarehouse="MAA-03", Status="Available" },
                    new Driver { Id="DRV-104", FullName="Raghavendra Gowda", LicenseNo="KA-01-2019-5562", Phone="+91 98450 44004", AssignedWarehouse="BLR-04", Status="On Route" },
                    new Driver { Id="DRV-105", FullName="Subhankar Das", LicenseNo="WB-02-2021-9034", Phone="+91 98300 55005", AssignedWarehouse="CCU-05", Status="Available" },
                    new Driver { Id="DRV-106", FullName="Nitin Desai", LicenseNo="GJ-01-2023-1189", Phone="+91 98250 66006", AssignedWarehouse="AMD-07", Status="Off Duty" }
                };
                AtomicWrite(_driversPath, _drivers);
            }
        }

        private void LoadVehicles()
        {
            TryActivateSqlLocked(false);
            if (_sqlActive) { _vehicles = _sql.LoadVehicles(); return; }
            if (_vehicles != null) return;
            _vehicles = TryRead<List<Vehicle>>(_vehiclesPath);
            if (_vehicles == null || _vehicles.Count == 0)
            {
                _vehicles = new List<Vehicle>
                {
                    new Vehicle { Id="VEH-101", RegistrationNo="MH-04-CL-4821", Type="Heavy Container Tractor", CapacityTons=28, HomeWarehouse="BOM-01", Status="Active" },
                    new Vehicle { Id="VEH-102", RegistrationNo="DL-01-CL-7712", Type="40ft Reefer Express", CapacityTons=24, HomeWarehouse="DEL-02", Status="Active" },
                    new Vehicle { Id="VEH-103", RegistrationNo="TN-09-CL-3390", Type="EV Battery Carrier", CapacityTons=22, HomeWarehouse="MAA-03", Status="Active" },
                    new Vehicle { Id="VEH-104", RegistrationNo="KA-01-CL-5518", Type="Surface Prime Van", CapacityTons=16, HomeWarehouse="BLR-04", Status="Active" },
                    new Vehicle { Id="VEH-105", RegistrationNo="WB-02-CL-2044", Type="Open-Top Flatbed", CapacityTons=30, HomeWarehouse="CCU-05", Status="Maintenance" },
                    new Vehicle { Id="VEH-106", RegistrationNo="GJ-01-CL-9910", Type="Heavy Container Tractor", CapacityTons=26, HomeWarehouse="AMD-07", Status="Idle" }
                };
                AtomicWrite(_vehiclesPath, _vehicles);
            }
        }

        private void LoadShipments()
        {
            TryActivateSqlLocked(false);
            if (_sqlActive) { _shipments = _sql.LoadShipments(); return; }
            if (_shipments != null) return;
            _shipments = TryRead<List<Shipment>>(_shipmentsPath) ?? new List<Shipment>();
            bool changed = false;
            string[] sampleCustomers = new string[] { "Meridian Electronics", "Apex Motors India", "Zenith Pharma", "Solstice Retail", "Nova Grid Energy" };
            for (int i = 0; i < _shipments.Count; i++)
            {
                Shipment s = _shipments[i];
                if (string.IsNullOrWhiteSpace(s.ShipmentId)) { s.ShipmentId = "SHP-" + (2001 + i); changed = true; }
                if (string.IsNullOrWhiteSpace(s.CustomerName)) { s.CustomerName = sampleCustomers[i % sampleCustomers.Length]; changed = true; }
                if (string.IsNullOrWhiteSpace(s.AssignedDriver)) { s.AssignedDriver = _drivers != null && _drivers.Count > 0 ? _drivers[i % _drivers.Count].FullName : "Suresh Yadav"; changed = true; }
                if (string.IsNullOrWhiteSpace(s.VehicleDetails)) { s.VehicleDetails = _vehicles != null && _vehicles.Count > 0 ? _vehicles[i % _vehicles.Count].RegistrationNo : "MH-04-CL-4821"; changed = true; }
                if (s.CreatedAtUtc == default(DateTime)) { s.CreatedAtUtc = s.DispatchTimeUtc; changed = true; }
                if (s.Status == ShipmentStatuses.Delivered && !s.ActualArrivalUtc.HasValue) { s.ActualArrivalUtc = s.LastUpdatedUtc; changed = true; }
                if (s.Events == null) s.Events = new List<TrackingEvent>();
                if (s.Documents == null || s.Documents.Count == 0)
                {
                    s.Documents = new List<ShipmentDocument>
                    {
                        new ShipmentDocument { Id = "DOC-" + (400 + i), Name = "Bill of Lading - " + s.ManifestNo, Category = "Bill of Lading", UploadedBy = s.DispatcherName ?? "Ops Desk", UploadedAtUtc = s.DispatchTimeUtc, ReferenceCode = s.ManifestNo }
                    };
                    changed = true;
                }
            }
            if (changed) AtomicWrite(_shipmentsPath, _shipments);
        }

        private void LoadDispatches()
        {
            TryActivateSqlLocked(false);
            if (_sqlActive) { _dispatches = _sql.LoadDispatches(); return; }
            if (_dispatches != null) return;
            _dispatches = TryRead<List<DispatchRecord>>(_dispatchesPath);
            if (_dispatches == null || _dispatches.Count == 0)
            {
                LoadShipments();
                _dispatches = new List<DispatchRecord>();
                int idx = 1;
                foreach (Shipment s in _shipments.Take(12))
                {
                    string dspStatus = s.Status == ShipmentStatuses.Scheduled ? "Pending"
                        : (s.Status == ShipmentStatuses.Delayed ? "Delayed"
                        : (s.Status == ShipmentStatuses.Delivered ? "Completed" : "Departed"));
                    _dispatches.Add(new DispatchRecord
                    {
                        Id = "DSP-" + (3000 + idx++),
                        ShipmentId = s.ShipmentId,
                        ContainerId = s.ContainerId,
                        WarehouseCode = s.OriginWarehouse,
                        DestinationCode = s.DestinationWarehouse,
                        DockBay = s.DockBay,
                        DriverName = s.AssignedDriver,
                        VehicleReg = s.VehicleDetails,
                        DepartureUtc = s.DispatchTimeUtc,
                        ExpectedArrivalUtc = s.EtaUtc,
                        Status = dspStatus,
                        Notes = s.Priority + " corridor dispatch — " + s.Carrier,
                        UpdatedAtUtc = s.LastUpdatedUtc
                    });
                }
                AtomicWrite(_dispatchesPath, _dispatches);
            }
        }

        private void LoadUsers()
        {
            TryActivateSqlLocked(false);
            if (_sqlActive) { _users = _sql.LoadUsers(); return; }
            if (_users != null) return;
            _users = TryRead<List<AppUser>>(_usersPath);
            if (_users != null && _users.Count > 0)
            {
                bool migrated = false;
                List<AppUser> cleaned = new List<AppUser>();
                foreach (AppUser u in _users)
                {
                    if (u == null || string.IsNullOrWhiteSpace(u.Email)) { migrated = true; continue; }
                    string norm = CargoLinkRoles.Normalize(u.Role);
                    if (u.Role != norm) { u.Role = norm; migrated = true; }
                    if (u.SavedContainers == null) { u.SavedContainers = new List<string>(); migrated = true; }
                    cleaned.Add(u);
                }
                _users = cleaned;
                if (_users.Count > 0)
                {
                    if (migrated) TryAtomicWrite(_usersPath, _users);
                    return;
                }
            }

            string adminEmail = (ConfigurationManager.AppSettings["CargoLink:OwnerEmail"] ?? "admin@cargolink.local").Trim().ToLowerInvariant();
            string adminPass = ConfigurationManager.AppSettings["CargoLink:OwnerPassword"];
            bool usingDefault = string.IsNullOrEmpty(adminPass);
            if (usingDefault) adminPass = "Admin@2026!";

            string aH, aS, mH, mS, dH, dS, wH, wS, vH, vS;
            PasswordHasher.HashPassword(adminPass, out aH, out aS);
            PasswordHasher.HashPassword("Manager@2026!", out mH, out mS);
            PasswordHasher.HashPassword("Dispatch@2026!", out dH, out dS);
            PasswordHasher.HashPassword("Warehouse@2026!", out wH, out wS);
            PasswordHasher.HashPassword("Viewer@2026!", out vH, out vS);

            DateTime now = DateTime.UtcNow;
            _users = new List<AppUser>
            {
                new AppUser { Id="USR-ADM001", FullName="Platform Administrator", Email=adminEmail, Company="CargoLink HQ", Phone="+91 98200 00001", Role=CargoLinkRoles.Administrator, PasswordHash=aH, PasswordSalt=aS, IsActive=true, MustChangePassword=usingDefault, CreatedAtUtc=now, SavedContainers=new List<string>{"CLNK-482910","CLNK-610492"} },
                new AppUser { Id="USR-MGR002", FullName="Priya Nair", Email="manager@cargolink.local", Company="CargoLink Regional Ops", Phone="+91 98200 00002", Role=CargoLinkRoles.LogisticsManager, PasswordHash=mH, PasswordSalt=mS, IsActive=true, MustChangePassword=true, CreatedAtUtc=now, SavedContainers=new List<string>{"CLNK-739204","CLNK-551823"} },
                new AppUser { Id="USR-DSP003", FullName="R. Sharma", Email="dispatch@cargolink.local", Company="Mumbai JNPT Hub", Phone="+91 98200 00003", Role=CargoLinkRoles.Dispatcher, PasswordHash=dH, PasswordSalt=dS, IsActive=true, MustChangePassword=true, CreatedAtUtc=now, SavedContainers=new List<string>{"CLNK-482910"} },
                new AppUser { Id="USR-WHP004", FullName="Arjun Menon", Email="warehouse@cargolink.local", Company="Kochi Vallarpadam Hub", Phone="+91 98200 00004", Role=CargoLinkRoles.WarehouseOperator, PasswordHash=wH, PasswordSalt=wS, IsActive=true, MustChangePassword=true, CreatedAtUtc=now, SavedContainers=new List<string>{"CLNK-551823"} },
                new AppUser { Id="USR-VWR005", FullName="Ananya Verma", Email="viewer@cargolink.local", Company="Meridian Electronics", Phone="+91 98200 00005", Role=CargoLinkRoles.TrackingViewer, PasswordHash=vH, PasswordSalt=vS, IsActive=true, MustChangePassword=false, CreatedAtUtc=now, SavedContainers=new List<string>{"CLNK-482910","CLNK-304815"} }
            };
            TryAtomicWrite(_usersPath, _users);
        }

        private void LoadNotifications()
        {
            TryActivateSqlLocked(false);
            if (_sqlActive) { _notifications = _sql.LoadNotifications(); return; }
            if (_notifications != null) return;
            _notifications = TryRead<List<AppNotification>>(_notificationsPath);
            if (_notifications == null || _notifications.Count == 0)
            {
                DateTime now = DateTime.UtcNow;
                _notifications = new List<AppNotification>
                {
                    new AppNotification { Id="NTF-001", Category="Delayed", Title="Delay Alert: CLNK-610492", Message="Dense fog advisory near Kanpur Rail Junction (+4 hr ETA impact).", TargetRef="CLNK-610492", Severity="Danger", IsRead=false, CreatedAtUtc=now.AddMinutes(-35) },
                    new AppNotification { Id="NTF-002", Category="Arrived", Title="Customs Clearance: CLNK-551823", Message="Cold-chain pharma container awaiting sign-off at JNPT Bonded Zone 3.", TargetRef="CLNK-551823", Severity="Warning", IsRead=false, CreatedAtUtc=now.AddHours(-1) },
                    new AppNotification { Id="NTF-003", Category="Warehouse", Title="High Load Notice: DEL-02", Message="Delhi NCR Inland Depot reached >75% capacity utilization.", TargetRef="DEL-02", Severity="Warning", IsRead=false, CreatedAtUtc=now.AddHours(-2) },
                    new AppNotification { Id="NTF-004", Category="Delivered", Title="POD Confirmed: CLNK-304815", Message="Medical imaging container delivered early at Chennai Port Terminal.", TargetRef="CLNK-304815", Severity="Success", IsRead=true, CreatedAtUtc=now.AddHours(-6) },
                    new AppNotification { Id="NTF-005", Category="Dispatched", Title="Express Dispatch: CLNK-408521", Message="Telecom 5G hardware departed Delhi NCR on green rail corridor.", TargetRef="CLNK-408521", Severity="Info", IsRead=true, CreatedAtUtc=now.AddHours(-9) }
                };
                TryAtomicWrite(_notificationsPath, _notifications);
            }
        }

        private void LoadAudits()
        {
            TryActivateSqlLocked(false);
            if (_sqlActive) { _audits = _sql.LoadAudits(400); return; }
            if (_audits != null) return;
            _audits = TryRead<List<AuditEntry>>(_auditPath) ?? new List<AuditEntry>
            {
                new AuditEntry { Id="AUD-INIT", TimestampUtc=DateTime.UtcNow, ActorEmail="system", ActorRole="System", Action="Platform Bootstrapped", Target="CargoLink v3.0", Details="Enterprise logistics suite initialized with 5-role RBAC.", Severity="Success" }
            };
        }

        private void LoadInquiries()
        {
            TryActivateSqlLocked(false);
            if (_sqlActive) { _inquiries = _sql.LoadInquiries(); return; }
            if (_inquiries != null) return;
            _inquiries = TryRead<List<ShipmentInquiry>>(_inquiriesPath) ?? new List<ShipmentInquiry>();
        }

        private static bool Contains(string source, string term)
        {
            return source != null && source.ToLowerInvariant().Contains(term);
        }

        private static string Resolve(string key, string fallback)
        {
            string val = ConfigurationManager.AppSettings[key];
            if (string.IsNullOrWhiteSpace(val)) val = fallback;
            string mapped = HostingEnvironment.MapPath(val);
            return !string.IsNullOrEmpty(mapped) ? mapped : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", Path.GetFileName(fallback));
        }

        private static string GetFallbackPath(string primaryPath)
        {
            return Path.Combine(Path.GetTempPath(), "CargoLinkData", Path.GetFileName(primaryPath));
        }

        private static T TryRead<T>(string path) where T : class
        {
            string fallback = GetFallbackPath(path);
            List<string> candidates = new List<string>();
            if (File.Exists(path)) candidates.Add(path);
            if (File.Exists(fallback)) candidates.Add(fallback);
            candidates = candidates.OrderByDescending(p => File.GetLastWriteTimeUtc(p)).ToList();

            foreach (string candidate in candidates)
            {
                try
                {
                    T parsed = JsonConvert.DeserializeObject<T>(File.ReadAllText(candidate));
                    if (parsed != null) return parsed;
                }
                catch { }
            }
            return null;
        }

        private static void TryAtomicWrite(string path, object data)
        {
            try
            {
                AtomicWrite(path, data);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceWarning("CargoLinkStore non-fatal write failure for " + path + ": " + ex.Message);
            }
        }

        private static void AtomicWrite(string path, object data)
        {
            string json = JsonConvert.SerializeObject(data, Formatting.Indented);
            Exception lastError = null;
            string[] targets = new string[] { path, GetFallbackPath(path) };

            foreach (string target in targets)
            {
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    string tmp = null;
                    try
                    {
                        string dir = Path.GetDirectoryName(target);
                        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                        tmp = target + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".tmp";
                        File.WriteAllText(tmp, json);
                        if (File.Exists(target)) File.Delete(target);
                        File.Move(tmp, target);
                        return;
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        lastError = ex;
                        if (tmp != null && File.Exists(tmp)) { try { File.Delete(tmp); } catch { } }
                        break; // Switch immediately to writable fallback directory
                    }
                    catch (IOException ex)
                    {
                        lastError = ex;
                        if (tmp != null && File.Exists(tmp)) { try { File.Delete(tmp); } catch { } }
                        System.Threading.Thread.Sleep(25 * (attempt + 1));
                    }
                    catch (Exception ex)
                    {
                        lastError = ex;
                        if (tmp != null && File.Exists(tmp)) { try { File.Delete(tmp); } catch { } }
                        break;
                    }
                }

                // Final direct-write attempt on current target (avoids Delete+Move race on Windows)
                try
                {
                    File.WriteAllText(target, json);
                    return;
                }
                catch (Exception ex)
                {
                    lastError = ex;
                }
            }

            if (lastError != null)
            {
                System.Diagnostics.Trace.TraceWarning("CargoLinkStore write failed for " + path + ": " + lastError.Message);
            }
        }

        private static T CloneObj<T>(T obj) { return JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(obj)); }
        private static List<T> CloneList<T>(List<T> list) { return JsonConvert.DeserializeObject<List<T>>(JsonConvert.SerializeObject(list)); }
    }
}
