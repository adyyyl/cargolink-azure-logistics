using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Web.Hosting;
using CargoLink.Web.Models;
using Newtonsoft.Json;

namespace CargoLink.Web.Data
{
    /// <summary>
    /// Parameterized Azure SQL Database / SQL Server repository using built-in System.Data.SqlClient.
    /// Zero extra NuGet dependencies — fully compatible with .NET Framework 4.8 on Azure Windows App Service.
    /// </summary>
    public class CargoLinkSqlRepository
    {
        private readonly string _connectionString;

        public CargoLinkSqlRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        public static string GetConfiguredConnectionString()
        {
            ConnectionStringSettings cs = ConfigurationManager.ConnectionStrings["CargoLinkDb"];
            if (cs != null && !string.IsNullOrWhiteSpace(cs.ConnectionString))
                return cs.ConnectionString;
            return null;
        }

        private SqlConnection OpenConnection()
        {
            SqlConnection conn = new SqlConnection(_connectionString);
            conn.Open();
            return conn;
        }

        public bool TestConnection(out string error)
        {
            error = null;
            try
            {
                using (SqlConnection conn = OpenConnection())
                using (SqlCommand cmd = new SqlCommand("SELECT 1;", conn))
                {
                    cmd.CommandTimeout = 10;
                    cmd.ExecuteScalar();
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public void EnsureSchema()
        {
            string sql = LoadSchemaScript();
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.CommandTimeout = 60;
                cmd.ExecuteNonQuery();
            }
        }

        public int GetTableCount()
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand("SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE' AND TABLE_SCHEMA = 'dbo';", conn))
            {
                object val = cmd.ExecuteScalar();
                return val == null || val == DBNull.Value ? 0 : Convert.ToInt32(val);
            }
        }

        public bool HasAnyRows(string tableName)
        {
            // Strict allowlist prevents any dynamic SQL injection
            string safeTable = ValidateTableName(tableName);
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand("SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo." + safeTable + ") THEN 1 ELSE 0 END;", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
            }
        }

        private static string ValidateTableName(string name)
        {
            switch (name)
            {
                case "Roles":
                case "Users":
                case "Warehouses":
                case "Drivers":
                case "Vehicles":
                case "Containers":
                case "Shipments":
                case "Dispatches":
                case "ShipmentEvents":
                case "Notifications":
                case "Documents":
                case "AuditLogs":
                case "ShipmentInquiries":
                    return name;
                default:
                    throw new ArgumentException("Unexpected table name.");
            }
        }

        private static string LoadSchemaScript()
        {
            string mapped = HostingEnvironment.MapPath("~/Data/CargoLinkSqlSchema.sql");
            if (!string.IsNullOrEmpty(mapped) && File.Exists(mapped))
                return File.ReadAllText(mapped);
            string alt = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "CargoLinkSqlSchema.sql");
            if (File.Exists(alt))
                return File.ReadAllText(alt);
            throw new FileNotFoundException("CargoLinkSqlSchema.sql could not be located in Data/.");
        }

        // ---------------- WAREHOUSES ----------------
        public List<Warehouse> LoadWarehouses()
        {
            List<Warehouse> list = new List<Warehouse>();
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "SELECT WarehouseCode, Name, City, Region, Address, ManagerName, OperationalStatus, Latitude, Longitude, CapacityTeu, UtilizedUnits " +
                "FROM dbo.Warehouses ORDER BY WarehouseCode;", conn))
            using (SqlDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(new Warehouse
                    {
                        Code = Str(r, 0),
                        Name = Str(r, 1),
                        City = Str(r, 2),
                        Region = Str(r, 3),
                        Address = Str(r, 4),
                        ManagerName = Str(r, 5),
                        OperationalStatus = Str(r, 6),
                        Latitude = r.GetDouble(7),
                        Longitude = r.GetDouble(8),
                        Capacity = r.GetInt32(9),
                        UtilizedUnits = r.GetInt32(10)
                    });
                }
            }
            return list;
        }

        public void UpsertWarehouse(Warehouse w)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "IF EXISTS (SELECT 1 FROM dbo.Warehouses WHERE WarehouseCode = @Code) " +
                "UPDATE dbo.Warehouses SET Name=@Name, City=@City, Region=@Region, Address=@Address, ManagerName=@ManagerName, OperationalStatus=@Status, Latitude=@Lat, Longitude=@Lng, CapacityTeu=@Cap, UtilizedUnits=@Util WHERE WarehouseCode=@Code " +
                "ELSE INSERT INTO dbo.Warehouses (WarehouseCode, Name, City, Region, Address, ManagerName, OperationalStatus, Latitude, Longitude, CapacityTeu, UtilizedUnits) " +
                "VALUES (@Code, @Name, @City, @Region, @Address, @ManagerName, @Status, @Lat, @Lng, @Cap, @Util);", conn))
            {
                cmd.Parameters.AddWithValue("@Code", w.Code);
                cmd.Parameters.AddWithValue("@Name", w.Name ?? w.Code);
                cmd.Parameters.AddWithValue("@City", w.City ?? "");
                cmd.Parameters.AddWithValue("@Region", w.Region ?? "Regional");
                cmd.Parameters.AddWithValue("@Address", (object)w.Address ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@ManagerName", (object)w.ManagerName ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Status", string.IsNullOrWhiteSpace(w.OperationalStatus) ? "Operational" : w.OperationalStatus);
                cmd.Parameters.AddWithValue("@Lat", w.Latitude);
                cmd.Parameters.AddWithValue("@Lng", w.Longitude);
                cmd.Parameters.AddWithValue("@Cap", w.Capacity <= 0 ? 250 : w.Capacity);
                cmd.Parameters.AddWithValue("@Util", w.UtilizedUnits);
                cmd.ExecuteNonQuery();
            }
        }

        public bool DeleteWarehouse(string code)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand("DELETE FROM dbo.Warehouses WHERE WarehouseCode = @Code;", conn))
            {
                cmd.Parameters.AddWithValue("@Code", code);
                return cmd.ExecuteNonQuery() > 0;
            }
        }

        // ---------------- DRIVERS & VEHICLES ----------------
        public List<Driver> LoadDrivers()
        {
            List<Driver> list = new List<Driver>();
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand("SELECT DriverId, FullName, LicenseNo, Phone, AssignedWarehouse, Status FROM dbo.Drivers ORDER BY DriverId;", conn))
            using (SqlDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(new Driver
                    {
                        Id = Str(r, 0), FullName = Str(r, 1), LicenseNo = Str(r, 2),
                        Phone = Str(r, 3), AssignedWarehouse = Str(r, 4), Status = Str(r, 5)
                    });
                }
            }
            return list;
        }

        public void UpsertDriver(Driver d)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "IF EXISTS (SELECT 1 FROM dbo.Drivers WHERE DriverId = @Id) " +
                "UPDATE dbo.Drivers SET FullName=@Name, LicenseNo=@Lic, Phone=@Phone, AssignedWarehouse=@Wh, Status=@Status WHERE DriverId=@Id " +
                "ELSE INSERT INTO dbo.Drivers (DriverId, FullName, LicenseNo, Phone, AssignedWarehouse, Status) VALUES (@Id, @Name, @Lic, @Phone, @Wh, @Status);", conn))
            {
                cmd.Parameters.AddWithValue("@Id", d.Id);
                cmd.Parameters.AddWithValue("@Name", d.FullName ?? "");
                cmd.Parameters.AddWithValue("@Lic", d.LicenseNo ?? "");
                cmd.Parameters.AddWithValue("@Phone", (object)d.Phone ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Wh", (object)d.AssignedWarehouse ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Status", string.IsNullOrWhiteSpace(d.Status) ? "Available" : d.Status);
                cmd.ExecuteNonQuery();
            }
        }

        public List<Vehicle> LoadVehicles()
        {
            List<Vehicle> list = new List<Vehicle>();
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand("SELECT VehicleId, RegistrationNo, VehicleType, CapacityTons, HomeWarehouse, Status FROM dbo.Vehicles ORDER BY VehicleId;", conn))
            using (SqlDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(new Vehicle
                    {
                        Id = Str(r, 0), RegistrationNo = Str(r, 1), Type = Str(r, 2),
                        CapacityTons = r.GetDouble(3), HomeWarehouse = Str(r, 4), Status = Str(r, 5)
                    });
                }
            }
            return list;
        }

        public void UpsertVehicle(Vehicle v)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "IF EXISTS (SELECT 1 FROM dbo.Vehicles WHERE VehicleId = @Id OR RegistrationNo = @Reg) " +
                "UPDATE dbo.Vehicles SET RegistrationNo=@Reg, VehicleType=@Type, CapacityTons=@Cap, HomeWarehouse=@Wh, Status=@Status WHERE VehicleId=@Id OR RegistrationNo=@Reg " +
                "ELSE INSERT INTO dbo.Vehicles (VehicleId, RegistrationNo, VehicleType, CapacityTons, HomeWarehouse, Status) VALUES (@Id, @Reg, @Type, @Cap, @Wh, @Status);", conn))
            {
                cmd.Parameters.AddWithValue("@Id", v.Id);
                cmd.Parameters.AddWithValue("@Reg", v.RegistrationNo ?? "");
                cmd.Parameters.AddWithValue("@Type", v.Type ?? "Heavy Truck");
                cmd.Parameters.AddWithValue("@Cap", v.CapacityTons);
                cmd.Parameters.AddWithValue("@Wh", (object)v.HomeWarehouse ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Status", string.IsNullOrWhiteSpace(v.Status) ? "Active" : v.Status);
                cmd.ExecuteNonQuery();
            }
        }

        // ---------------- USERS ----------------
        public List<AppUser> LoadUsers()
        {
            List<AppUser> list = new List<AppUser>();
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "SELECT UserId, FullName, Email, Company, Phone, RoleId, PasswordHash, PasswordSalt, IsActive, MustChangePassword, CreatedAtUtc, LastLoginUtc, SavedContainersJson " +
                "FROM dbo.Users;", conn))
            using (SqlDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(ReadUser(r));
                }
            }
            return list;
        }

        public AppUser GetUserByEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return null;
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "SELECT TOP 1 UserId, FullName, Email, Company, Phone, RoleId, PasswordHash, PasswordSalt, IsActive, MustChangePassword, CreatedAtUtc, LastLoginUtc, SavedContainersJson " +
                "FROM dbo.Users WHERE LOWER(Email) = LOWER(@Email);", conn))
            {
                cmd.Parameters.AddWithValue("@Email", email.Trim());
                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    return r.Read() ? ReadUser(r) : null;
                }
            }
        }

        private static AppUser ReadUser(SqlDataReader r)
        {
            string savedJson = Str(r, 12);
            List<string> saved = new List<string>();
            if (!string.IsNullOrWhiteSpace(savedJson))
            {
                try { saved = JsonConvert.DeserializeObject<List<string>>(savedJson) ?? new List<string>(); } catch { }
            }
            return new AppUser
            {
                Id = Str(r, 0),
                FullName = Str(r, 1),
                Email = Str(r, 2),
                Company = Str(r, 3),
                Phone = Str(r, 4),
                Role = CargoLinkRoles.Normalize(Str(r, 5)),
                PasswordHash = Str(r, 6),
                PasswordSalt = Str(r, 7),
                IsActive = r.GetBoolean(8),
                MustChangePassword = r.GetBoolean(9),
                CreatedAtUtc = DateTime.SpecifyKind(r.GetDateTime(10), DateTimeKind.Utc),
                LastLoginUtc = r.IsDBNull(11) ? (DateTime?)null : DateTime.SpecifyKind(r.GetDateTime(11), DateTimeKind.Utc),
                SavedContainers = saved
            };
        }

        public void UpsertUser(AppUser u)
        {
            string savedJson = JsonConvert.SerializeObject(u.SavedContainers ?? new List<string>());
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "IF EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @Id) " +
                "UPDATE dbo.Users SET FullName=@FullName, Email=@Email, Company=@Company, Phone=@Phone, RoleId=@RoleId, PasswordHash=@Hash, PasswordSalt=@Salt, IsActive=@Active, MustChangePassword=@MustChange, LastLoginUtc=@LastLogin, SavedContainersJson=@Saved WHERE UserId=@Id " +
                "ELSE INSERT INTO dbo.Users (UserId, FullName, Email, Company, Phone, RoleId, PasswordHash, PasswordSalt, IsActive, MustChangePassword, CreatedAtUtc, LastLoginUtc, SavedContainersJson) " +
                "VALUES (@Id, @FullName, @Email, @Company, @Phone, @RoleId, @Hash, @Salt, @Active, @MustChange, @Created, @LastLogin, @Saved);", conn))
            {
                cmd.Parameters.AddWithValue("@Id", u.Id);
                cmd.Parameters.AddWithValue("@FullName", u.FullName ?? u.Email);
                cmd.Parameters.AddWithValue("@Email", u.Email);
                cmd.Parameters.AddWithValue("@Company", (object)u.Company ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Phone", (object)u.Phone ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@RoleId", CargoLinkRoles.Normalize(u.Role));
                cmd.Parameters.AddWithValue("@Hash", u.PasswordHash ?? "");
                cmd.Parameters.AddWithValue("@Salt", u.PasswordSalt ?? "");
                cmd.Parameters.AddWithValue("@Active", u.IsActive);
                cmd.Parameters.AddWithValue("@MustChange", u.MustChangePassword);
                cmd.Parameters.AddWithValue("@Created", u.CreatedAtUtc == default(DateTime) ? DateTime.UtcNow : u.CreatedAtUtc);
                cmd.Parameters.AddWithValue("@LastLogin", u.LastLoginUtc.HasValue ? (object)u.LastLoginUtc.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@Saved", savedJson);
                cmd.ExecuteNonQuery();
            }
        }

        public bool DeleteUser(string userId)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand("DELETE FROM dbo.Users WHERE UserId = @Id;", conn))
            {
                cmd.Parameters.AddWithValue("@Id", userId);
                return cmd.ExecuteNonQuery() > 0;
            }
        }

        // ---------------- SHIPMENTS (+ CONTAINERS, EVENTS, DOCUMENTS) ----------------
        public List<Shipment> LoadShipments()
        {
            List<Shipment> list = new List<Shipment>();
            Dictionary<string, Shipment> byId = new Dictionary<string, Shipment>(StringComparer.OrdinalIgnoreCase);

            using (SqlConnection conn = OpenConnection())
            {
                using (SqlCommand cmd = new SqlCommand(
                    "SELECT ShipmentId, ContainerId, ManifestNo, CustomerName, CustomerEmail, ReceiverName, OriginWarehouse, DestinationWarehouse, " +
                    "Carrier, CargoDescription, ContainerType, WeightTons, DockBay, Priority, Status, CurrentLocation, DispatcherName, AssignedDriver, " +
                    "VehicleDetails, SealNumber, TemperatureC, DispatchTimeUtc, EtaUtc, ActualArrivalUtc, PodSignedBy, PodDeliveredAtUtc, PodNote, " +
                    "OperationalNotes, IsArchived, CreatedAtUtc, LastUpdatedUtc FROM dbo.Shipments ORDER BY LastUpdatedUtc DESC;", conn))
                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        Shipment s = new Shipment
                        {
                            ShipmentId = Str(r, 0),
                            ContainerId = Str(r, 1),
                            ManifestNo = Str(r, 2),
                            CustomerName = Str(r, 3),
                            CustomerEmail = Str(r, 4),
                            ReceiverName = Str(r, 5),
                            OriginWarehouse = Str(r, 6),
                            DestinationWarehouse = Str(r, 7),
                            Carrier = Str(r, 8),
                            CargoDescription = Str(r, 9),
                            ContainerType = Str(r, 10),
                            WeightTons = r.GetDouble(11),
                            DockBay = Str(r, 12),
                            Priority = Str(r, 13),
                            Status = Str(r, 14),
                            CurrentLocation = Str(r, 15),
                            DispatcherName = Str(r, 16),
                            AssignedDriver = Str(r, 17),
                            VehicleDetails = Str(r, 18),
                            SealNumber = Str(r, 19),
                            TemperatureC = r.IsDBNull(20) ? (double?)null : r.GetDouble(20),
                            DispatchTimeUtc = DateTime.SpecifyKind(r.GetDateTime(21), DateTimeKind.Utc),
                            EtaUtc = DateTime.SpecifyKind(r.GetDateTime(22), DateTimeKind.Utc),
                            ActualArrivalUtc = r.IsDBNull(23) ? (DateTime?)null : DateTime.SpecifyKind(r.GetDateTime(23), DateTimeKind.Utc),
                            PodSignedBy = Str(r, 24),
                            PodDeliveredAtUtc = r.IsDBNull(25) ? (DateTime?)null : DateTime.SpecifyKind(r.GetDateTime(25), DateTimeKind.Utc),
                            PodNote = Str(r, 26),
                            OperationalNotes = Str(r, 27),
                            IsArchived = r.GetBoolean(28),
                            CreatedAtUtc = DateTime.SpecifyKind(r.GetDateTime(29), DateTimeKind.Utc),
                            LastUpdatedUtc = DateTime.SpecifyKind(r.GetDateTime(30), DateTimeKind.Utc),
                            Events = new List<TrackingEvent>(),
                            Documents = new List<ShipmentDocument>()
                        };
                        list.Add(s);
                        byId[s.ShipmentId] = s;
                    }
                }

                if (byId.Count > 0)
                {
                    using (SqlCommand evCmd = new SqlCommand(
                        "SELECT ShipmentId, TimestampUtc, Location, Status, Note FROM dbo.ShipmentEvents ORDER BY TimestampUtc DESC, EventId DESC;", conn))
                    using (SqlDataReader r = evCmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            Shipment owner;
                            if (byId.TryGetValue(Str(r, 0), out owner))
                            {
                                owner.Events.Add(new TrackingEvent
                                {
                                    TimestampUtc = DateTime.SpecifyKind(r.GetDateTime(1), DateTimeKind.Utc),
                                    Location = Str(r, 2),
                                    Status = Str(r, 3),
                                    Note = Str(r, 4)
                                });
                            }
                        }
                    }

                    using (SqlCommand docCmd = new SqlCommand(
                        "SELECT DocumentId, ShipmentId, Name, Category, ReferenceCode, UploadedBy, UploadedAtUtc FROM dbo.Documents ORDER BY UploadedAtUtc DESC;", conn))
                    using (SqlDataReader r = docCmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            Shipment owner;
                            if (byId.TryGetValue(Str(r, 1), out owner))
                            {
                                owner.Documents.Add(new ShipmentDocument
                                {
                                    Id = Str(r, 0),
                                    Name = Str(r, 2),
                                    Category = Str(r, 3),
                                    ReferenceCode = Str(r, 4),
                                    UploadedBy = Str(r, 5),
                                    UploadedAtUtc = DateTime.SpecifyKind(r.GetDateTime(6), DateTimeKind.Utc)
                                });
                            }
                        }
                    }
                }
            }
            return list;
        }

        public void UpsertShipment(Shipment s)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlTransaction tx = conn.BeginTransaction())
            {
                try
                {
                    // Ensure Container row exists first
                    using (SqlCommand cCmd = new SqlCommand(
                        "IF EXISTS (SELECT 1 FROM dbo.Containers WHERE ContainerId = @Cid) " +
                        "UPDATE dbo.Containers SET ContainerType=@Ctype, SealNumber=@Seal WHERE ContainerId=@Cid " +
                        "ELSE INSERT INTO dbo.Containers (ContainerId, ContainerType, SealNumber, MaxWeightTons) VALUES (@Cid, @Ctype, @Seal, 30.0);", conn, tx))
                    {
                        cCmd.Parameters.AddWithValue("@Cid", s.ContainerId);
                        cCmd.Parameters.AddWithValue("@Ctype", string.IsNullOrWhiteSpace(s.ContainerType) ? "40ft High Cube" : s.ContainerType);
                        cCmd.Parameters.AddWithValue("@Seal", (object)s.SealNumber ?? DBNull.Value);
                        cCmd.ExecuteNonQuery();
                    }

                    // Upsert Shipment row
                    using (SqlCommand cmd = new SqlCommand(
                        "IF EXISTS (SELECT 1 FROM dbo.Shipments WHERE ShipmentId = @Sid) " +
                        "UPDATE dbo.Shipments SET ContainerId=@Cid, ManifestNo=@Manifest, CustomerName=@CustName, CustomerEmail=@CustEmail, ReceiverName=@Receiver, " +
                        "OriginWarehouse=@Origin, DestinationWarehouse=@Dest, Carrier=@Carrier, CargoDescription=@Cargo, ContainerType=@Ctype, WeightTons=@Weight, " +
                        "DockBay=@Dock, Priority=@Priority, Status=@Status, CurrentLocation=@Loc, DispatcherName=@Disp, AssignedDriver=@Driver, VehicleDetails=@Veh, " +
                        "SealNumber=@Seal, TemperatureC=@Temp, DispatchTimeUtc=@DispTime, EtaUtc=@Eta, ActualArrivalUtc=@Actual, PodSignedBy=@PodBy, " +
                        "PodDeliveredAtUtc=@PodAt, PodNote=@PodNote, OperationalNotes=@OpNotes, IsArchived=@Archived, LastUpdatedUtc=@Updated WHERE ShipmentId=@Sid " +
                        "ELSE INSERT INTO dbo.Shipments (ShipmentId, ContainerId, ManifestNo, CustomerName, CustomerEmail, ReceiverName, OriginWarehouse, DestinationWarehouse, " +
                        "Carrier, CargoDescription, ContainerType, WeightTons, DockBay, Priority, Status, CurrentLocation, DispatcherName, AssignedDriver, VehicleDetails, " +
                        "SealNumber, TemperatureC, DispatchTimeUtc, EtaUtc, ActualArrivalUtc, PodSignedBy, PodDeliveredAtUtc, PodNote, OperationalNotes, IsArchived, CreatedAtUtc, LastUpdatedUtc) " +
                        "VALUES (@Sid, @Cid, @Manifest, @CustName, @CustEmail, @Receiver, @Origin, @Dest, @Carrier, @Cargo, @Ctype, @Weight, @Dock, @Priority, @Status, @Loc, " +
                        "@Disp, @Driver, @Veh, @Seal, @Temp, @DispTime, @Eta, @Actual, @PodBy, @PodAt, @PodNote, @OpNotes, @Archived, @Created, @Updated);", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@Sid", s.ShipmentId);
                        cmd.Parameters.AddWithValue("@Cid", s.ContainerId);
                        cmd.Parameters.AddWithValue("@Manifest", s.ManifestNo ?? s.ShipmentId);
                        cmd.Parameters.AddWithValue("@CustName", (object)s.CustomerName ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@CustEmail", (object)s.CustomerEmail ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Receiver", (object)s.ReceiverName ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Origin", s.OriginWarehouse);
                        cmd.Parameters.AddWithValue("@Dest", s.DestinationWarehouse);
                        cmd.Parameters.AddWithValue("@Carrier", s.Carrier ?? "");
                        cmd.Parameters.AddWithValue("@Cargo", s.CargoDescription ?? "");
                        cmd.Parameters.AddWithValue("@Ctype", string.IsNullOrWhiteSpace(s.ContainerType) ? "40ft High Cube" : s.ContainerType);
                        cmd.Parameters.AddWithValue("@Weight", s.WeightTons);
                        cmd.Parameters.AddWithValue("@Dock", (object)s.DockBay ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Priority", string.IsNullOrWhiteSpace(s.Priority) ? "Standard" : s.Priority);
                        cmd.Parameters.AddWithValue("@Status", string.IsNullOrWhiteSpace(s.Status) ? ShipmentStatuses.Scheduled : s.Status);
                        cmd.Parameters.AddWithValue("@Loc", (object)s.CurrentLocation ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Disp", (object)s.DispatcherName ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Driver", (object)s.AssignedDriver ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Veh", (object)s.VehicleDetails ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Seal", (object)s.SealNumber ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Temp", s.TemperatureC.HasValue ? (object)s.TemperatureC.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@DispTime", s.DispatchTimeUtc == default(DateTime) ? DateTime.UtcNow : s.DispatchTimeUtc);
                        cmd.Parameters.AddWithValue("@Eta", s.EtaUtc == default(DateTime) ? DateTime.UtcNow.AddDays(2) : s.EtaUtc);
                        cmd.Parameters.AddWithValue("@Actual", s.ActualArrivalUtc.HasValue ? (object)s.ActualArrivalUtc.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@PodBy", (object)s.PodSignedBy ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@PodAt", s.PodDeliveredAtUtc.HasValue ? (object)s.PodDeliveredAtUtc.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@PodNote", (object)s.PodNote ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@OpNotes", (object)s.OperationalNotes ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Archived", s.IsArchived);
                        cmd.Parameters.AddWithValue("@Created", s.CreatedAtUtc == default(DateTime) ? DateTime.UtcNow : s.CreatedAtUtc);
                        cmd.Parameters.AddWithValue("@Updated", s.LastUpdatedUtc == default(DateTime) ? DateTime.UtcNow : s.LastUpdatedUtc);
                        cmd.ExecuteNonQuery();
                    }

                    // Sync events cleanly
                    using (SqlCommand delEv = new SqlCommand("DELETE FROM dbo.ShipmentEvents WHERE ShipmentId = @Sid;", conn, tx))
                    {
                        delEv.Parameters.AddWithValue("@Sid", s.ShipmentId);
                        delEv.ExecuteNonQuery();
                    }
                    if (s.Events != null)
                    {
                        foreach (TrackingEvent ev in s.Events)
                        {
                            using (SqlCommand insEv = new SqlCommand(
                                "INSERT INTO dbo.ShipmentEvents (ShipmentId, TimestampUtc, Location, Status, Note) VALUES (@Sid, @Ts, @Loc, @Status, @Note);", conn, tx))
                            {
                                insEv.Parameters.AddWithValue("@Sid", s.ShipmentId);
                                insEv.Parameters.AddWithValue("@Ts", ev.TimestampUtc == default(DateTime) ? DateTime.UtcNow : ev.TimestampUtc);
                                insEv.Parameters.AddWithValue("@Loc", ev.Location ?? "");
                                insEv.Parameters.AddWithValue("@Status", ev.Status ?? "");
                                insEv.Parameters.AddWithValue("@Note", (object)ev.Note ?? DBNull.Value);
                                insEv.ExecuteNonQuery();
                            }
                        }
                    }

                    // Sync documents cleanly
                    using (SqlCommand delDoc = new SqlCommand("DELETE FROM dbo.Documents WHERE ShipmentId = @Sid;", conn, tx))
                    {
                        delDoc.Parameters.AddWithValue("@Sid", s.ShipmentId);
                        delDoc.ExecuteNonQuery();
                    }
                    if (s.Documents != null)
                    {
                        foreach (ShipmentDocument doc in s.Documents)
                        {
                            using (SqlCommand insDoc = new SqlCommand(
                                "INSERT INTO dbo.Documents (DocumentId, ShipmentId, Name, Category, ReferenceCode, UploadedBy, UploadedAtUtc) VALUES (@Id, @Sid, @Name, @Cat, @Ref, @By, @At);", conn, tx))
                            {
                                insDoc.Parameters.AddWithValue("@Id", string.IsNullOrWhiteSpace(doc.Id) ? "DOC-" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant() : doc.Id);
                                insDoc.Parameters.AddWithValue("@Sid", s.ShipmentId);
                                insDoc.Parameters.AddWithValue("@Name", doc.Name ?? "Document");
                                insDoc.Parameters.AddWithValue("@Cat", doc.Category ?? "Manifest");
                                insDoc.Parameters.AddWithValue("@Ref", (object)doc.ReferenceCode ?? DBNull.Value);
                                insDoc.Parameters.AddWithValue("@By", doc.UploadedBy ?? "system");
                                insDoc.Parameters.AddWithValue("@At", doc.UploadedAtUtc == default(DateTime) ? DateTime.UtcNow : doc.UploadedAtUtc);
                                insDoc.ExecuteNonQuery();
                            }
                        }
                    }

                    tx.Commit();
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        public bool DeleteShipment(string containerId)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlTransaction tx = conn.BeginTransaction())
            {
                try
                {
                    int rows;
                    using (SqlCommand cmd = new SqlCommand("DELETE FROM dbo.Shipments WHERE UPPER(ContainerId) = UPPER(@Cid);", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@Cid", containerId);
                        rows = cmd.ExecuteNonQuery();
                    }
                    using (SqlCommand cDel = new SqlCommand("DELETE FROM dbo.Containers WHERE UPPER(ContainerId) = UPPER(@Cid);", conn, tx))
                    {
                        cDel.Parameters.AddWithValue("@Cid", containerId);
                        cDel.ExecuteNonQuery();
                    }
                    tx.Commit();
                    return rows > 0;
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        // ---------------- DISPATCHES ----------------
        public List<DispatchRecord> LoadDispatches()
        {
            List<DispatchRecord> list = new List<DispatchRecord>();
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "SELECT DispatchId, ShipmentId, ContainerId, WarehouseCode, DestinationCode, DockBay, DriverName, VehicleReg, DepartureUtc, ExpectedArrivalUtc, Status, Notes, UpdatedAtUtc " +
                "FROM dbo.Dispatches ORDER BY DepartureUtc;", conn))
            using (SqlDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(new DispatchRecord
                    {
                        Id = Str(r, 0),
                        ShipmentId = Str(r, 1),
                        ContainerId = Str(r, 2),
                        WarehouseCode = Str(r, 3),
                        DestinationCode = Str(r, 4),
                        DockBay = Str(r, 5),
                        DriverName = Str(r, 6),
                        VehicleReg = Str(r, 7),
                        DepartureUtc = DateTime.SpecifyKind(r.GetDateTime(8), DateTimeKind.Utc),
                        ExpectedArrivalUtc = DateTime.SpecifyKind(r.GetDateTime(9), DateTimeKind.Utc),
                        Status = Str(r, 10),
                        Notes = Str(r, 11),
                        UpdatedAtUtc = DateTime.SpecifyKind(r.GetDateTime(12), DateTimeKind.Utc)
                    });
                }
            }
            return list;
        }

        public void UpsertDispatch(DispatchRecord d)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "IF EXISTS (SELECT 1 FROM dbo.Dispatches WHERE DispatchId = @Id) " +
                "UPDATE dbo.Dispatches SET ShipmentId=@Sid, ContainerId=@Cid, WarehouseCode=@Wh, DestinationCode=@Dest, DockBay=@Dock, DriverName=@Driver, VehicleReg=@Veh, DepartureUtc=@Dep, ExpectedArrivalUtc=@Eta, Status=@Status, Notes=@Notes, UpdatedAtUtc=@Upd WHERE DispatchId=@Id " +
                "ELSE INSERT INTO dbo.Dispatches (DispatchId, ShipmentId, ContainerId, WarehouseCode, DestinationCode, DockBay, DriverName, VehicleReg, DepartureUtc, ExpectedArrivalUtc, Status, Notes, UpdatedAtUtc) " +
                "VALUES (@Id, @Sid, @Cid, @Wh, @Dest, @Dock, @Driver, @Veh, @Dep, @Eta, @Status, @Notes, @Upd);", conn))
            {
                cmd.Parameters.AddWithValue("@Id", d.Id);
                cmd.Parameters.AddWithValue("@Sid", d.ShipmentId);
                cmd.Parameters.AddWithValue("@Cid", d.ContainerId);
                cmd.Parameters.AddWithValue("@Wh", d.WarehouseCode);
                cmd.Parameters.AddWithValue("@Dest", d.DestinationCode);
                cmd.Parameters.AddWithValue("@Dock", d.DockBay ?? "Bay A1");
                cmd.Parameters.AddWithValue("@Driver", (object)d.DriverName ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Veh", (object)d.VehicleReg ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Dep", d.DepartureUtc == default(DateTime) ? DateTime.UtcNow : d.DepartureUtc);
                cmd.Parameters.AddWithValue("@Eta", d.ExpectedArrivalUtc == default(DateTime) ? DateTime.UtcNow.AddDays(1) : d.ExpectedArrivalUtc);
                cmd.Parameters.AddWithValue("@Status", d.Status ?? "Pending");
                cmd.Parameters.AddWithValue("@Notes", (object)d.Notes ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Upd", d.UpdatedAtUtc == default(DateTime) ? DateTime.UtcNow : d.UpdatedAtUtc);
                cmd.ExecuteNonQuery();
            }
        }

        // ---------------- NOTIFICATIONS ----------------
        public List<AppNotification> LoadNotifications()
        {
            List<AppNotification> list = new List<AppNotification>();
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "SELECT TOP 150 NotificationId, Category, Title, Message, TargetRef, Severity, IsRead, CreatedAtUtc FROM dbo.Notifications ORDER BY CreatedAtUtc DESC;", conn))
            using (SqlDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(new AppNotification
                    {
                        Id = Str(r, 0), Category = Str(r, 1), Title = Str(r, 2), Message = Str(r, 3),
                        TargetRef = Str(r, 4), Severity = Str(r, 5), IsRead = r.GetBoolean(6),
                        CreatedAtUtc = DateTime.SpecifyKind(r.GetDateTime(7), DateTimeKind.Utc)
                    });
                }
            }
            return list;
        }

        public int GetUnreadNotificationCount()
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.Notifications WHERE IsRead = 0;", conn))
            {
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        public void InsertNotification(AppNotification n)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "IF NOT EXISTS (SELECT 1 FROM dbo.Notifications WHERE NotificationId = @Id) " +
                "INSERT INTO dbo.Notifications (NotificationId, Category, Title, Message, TargetRef, Severity, IsRead, CreatedAtUtc) " +
                "VALUES (@Id, @Cat, @Title, @Msg, @Ref, @Sev, @Read, @At);", conn))
            {
                cmd.Parameters.AddWithValue("@Id", n.Id);
                cmd.Parameters.AddWithValue("@Cat", n.Category ?? "Info");
                cmd.Parameters.AddWithValue("@Title", n.Title ?? "");
                cmd.Parameters.AddWithValue("@Msg", n.Message ?? "");
                cmd.Parameters.AddWithValue("@Ref", (object)n.TargetRef ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Sev", n.Severity ?? "Info");
                cmd.Parameters.AddWithValue("@Read", n.IsRead);
                cmd.Parameters.AddWithValue("@At", n.CreatedAtUtc == default(DateTime) ? DateTime.UtcNow : n.CreatedAtUtc);
                cmd.ExecuteNonQuery();
            }
        }

        public void MarkNotificationRead(string id)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand("UPDATE dbo.Notifications SET IsRead = 1 WHERE NotificationId = @Id;", conn))
            {
                cmd.Parameters.AddWithValue("@Id", id);
                cmd.ExecuteNonQuery();
            }
        }

        public void MarkAllNotificationsRead()
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand("UPDATE dbo.Notifications SET IsRead = 1 WHERE IsRead = 0;", conn))
            {
                cmd.ExecuteNonQuery();
            }
        }

        public void ClearReadNotifications()
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand("DELETE FROM dbo.Notifications WHERE IsRead = 1;", conn))
            {
                cmd.ExecuteNonQuery();
            }
        }

        // ---------------- AUDIT & INQUIRIES ----------------
        public List<AuditEntry> LoadAudits(int take)
        {
            List<AuditEntry> list = new List<AuditEntry>();
            int safeTake = take <= 0 ? 100 : Math.Min(take, 500);
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "SELECT TOP (@Take) AuditId, TimestampUtc, ActorEmail, ActorRole, Action, Target, Details, Severity FROM dbo.AuditLogs ORDER BY TimestampUtc DESC;", conn))
            {
                cmd.Parameters.AddWithValue("@Take", safeTake);
                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new AuditEntry
                        {
                            Id = Str(r, 0),
                            TimestampUtc = DateTime.SpecifyKind(r.GetDateTime(1), DateTimeKind.Utc),
                            ActorEmail = Str(r, 2), ActorRole = Str(r, 3), Action = Str(r, 4),
                            Target = Str(r, 5), Details = Str(r, 6), Severity = Str(r, 7)
                        });
                    }
                }
            }
            return list;
        }

        public void InsertAudit(AuditEntry e)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "INSERT INTO dbo.AuditLogs (AuditId, TimestampUtc, ActorEmail, ActorRole, Action, Target, Details, Severity) " +
                "VALUES (@Id, @Ts, @Email, @Role, @Action, @Target, @Details, @Sev);", conn))
            {
                cmd.Parameters.AddWithValue("@Id", e.Id);
                cmd.Parameters.AddWithValue("@Ts", e.TimestampUtc == default(DateTime) ? DateTime.UtcNow : e.TimestampUtc);
                cmd.Parameters.AddWithValue("@Email", e.ActorEmail ?? "system");
                cmd.Parameters.AddWithValue("@Role", e.ActorRole ?? "System");
                cmd.Parameters.AddWithValue("@Action", e.Action ?? "");
                cmd.Parameters.AddWithValue("@Target", (object)e.Target ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Details", (object)e.Details ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Sev", e.Severity ?? "Info");
                cmd.ExecuteNonQuery();
            }
        }

        public List<ShipmentInquiry> LoadInquiries()
        {
            List<ShipmentInquiry> list = new List<ShipmentInquiry>();
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "SELECT InquiryId, UserEmail, UserName, ContainerId, Category, Subject, Message, Status, ResponseNote, RespondedBy, CreatedAtUtc, UpdatedAtUtc " +
                "FROM dbo.ShipmentInquiries ORDER BY UpdatedAtUtc DESC;", conn))
            using (SqlDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(new ShipmentInquiry
                    {
                        Id = Str(r, 0), UserEmail = Str(r, 1), UserName = Str(r, 2), ContainerId = Str(r, 3),
                        Category = Str(r, 4), Subject = Str(r, 5), Message = Str(r, 6), Status = Str(r, 7),
                        ResponseNote = Str(r, 8), RespondedBy = Str(r, 9),
                        CreatedAtUtc = DateTime.SpecifyKind(r.GetDateTime(10), DateTimeKind.Utc),
                        UpdatedAtUtc = DateTime.SpecifyKind(r.GetDateTime(11), DateTimeKind.Utc)
                    });
                }
            }
            return list;
        }

        public void UpsertInquiry(ShipmentInquiry q)
        {
            using (SqlConnection conn = OpenConnection())
            using (SqlCommand cmd = new SqlCommand(
                "IF EXISTS (SELECT 1 FROM dbo.ShipmentInquiries WHERE InquiryId = @Id) " +
                "UPDATE dbo.ShipmentInquiries SET Status=@Status, ResponseNote=@Resp, RespondedBy=@By, UpdatedAtUtc=@Upd WHERE InquiryId=@Id " +
                "ELSE INSERT INTO dbo.ShipmentInquiries (InquiryId, UserEmail, UserName, ContainerId, Category, Subject, Message, Status, ResponseNote, RespondedBy, CreatedAtUtc, UpdatedAtUtc) " +
                "VALUES (@Id, @Email, @Name, @Cid, @Cat, @Subj, @Msg, @Status, @Resp, @By, @Created, @Upd);", conn))
            {
                cmd.Parameters.AddWithValue("@Id", q.Id);
                cmd.Parameters.AddWithValue("@Email", q.UserEmail ?? "");
                cmd.Parameters.AddWithValue("@Name", (object)q.UserName ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Cid", (object)q.ContainerId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Cat", q.Category ?? "General");
                cmd.Parameters.AddWithValue("@Subj", q.Subject ?? "");
                cmd.Parameters.AddWithValue("@Msg", q.Message ?? "");
                cmd.Parameters.AddWithValue("@Status", q.Status ?? "Open");
                cmd.Parameters.AddWithValue("@Resp", (object)q.ResponseNote ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@By", (object)q.RespondedBy ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Created", q.CreatedAtUtc == default(DateTime) ? DateTime.UtcNow : q.CreatedAtUtc);
                cmd.Parameters.AddWithValue("@Upd", q.UpdatedAtUtc == default(DateTime) ? DateTime.UtcNow : q.UpdatedAtUtc);
                cmd.ExecuteNonQuery();
            }
        }

        private static string Str(SqlDataReader r, int i)
        {
            return r.IsDBNull(i) ? null : r.GetString(i);
        }
    }
}
