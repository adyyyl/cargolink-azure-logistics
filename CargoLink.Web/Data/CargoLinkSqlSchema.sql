-- CargoLink Enterprise Logistics & Shipment Tracking (v3.2 — Azure SQL Ready)
-- Idempotent Production Azure SQL Database / SQL Server Schema (13 Relational Tables)
-- Safe to run multiple times in Azure Portal Query Editor or SQL Server Management Studio (SSMS).
-- Note: CargoLink.Web also runs this schema automatically on first startup when the CargoLinkDb
-- connection string is configured.

IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Roles (
        RoleId          NVARCHAR(32) NOT NULL PRIMARY KEY,
        DisplayName     NVARCHAR(64) NOT NULL,
        Description     NVARCHAR(256) NULL
    );
END

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleId = N'Administrator')
    INSERT INTO dbo.Roles (RoleId, DisplayName, Description) VALUES (N'Administrator', N'Administrator', N'Full system, security, RBAC, fleet, and audit access.');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleId = N'LogisticsManager')
    INSERT INTO dbo.Roles (RoleId, DisplayName, Description) VALUES (N'LogisticsManager', N'Logistics Manager', N'Manage shipments, dispatches, warehouses, fleet, and analytics.');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleId = N'Dispatcher')
    INSERT INTO dbo.Roles (RoleId, DisplayName, Description) VALUES (N'Dispatcher', N'Dispatcher', N'Manage daily dispatch schedules and shipment statuses.');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleId = N'WarehouseOperator')
    INSERT INTO dbo.Roles (RoleId, DisplayName, Description) VALUES (N'WarehouseOperator', N'Warehouse Operator', N'Update warehouse-specific cargo movements and milestones.');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleId = N'TrackingViewer')
    INSERT INTO dbo.Roles (RoleId, DisplayName, Description) VALUES (N'TrackingViewer', N'Tracking Viewer', N'Read-only shipment tracking and personal watchlist access.');

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users (
        UserId              NVARCHAR(32) NOT NULL PRIMARY KEY,
        FullName            NVARCHAR(100) NOT NULL,
        Email               NVARCHAR(150) NOT NULL UNIQUE,
        Company             NVARCHAR(100) NULL,
        Phone               NVARCHAR(32) NULL,
        RoleId              NVARCHAR(32) NOT NULL FOREIGN KEY REFERENCES dbo.Roles(RoleId),
        PasswordHash        NVARCHAR(256) NOT NULL,
        PasswordSalt        NVARCHAR(128) NOT NULL,
        IsActive            BIT NOT NULL DEFAULT 1,
        MustChangePassword  BIT NOT NULL DEFAULT 0,
        CreatedAtUtc        DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        LastLoginUtc        DATETIME2 NULL,
        SavedContainersJson NVARCHAR(MAX) NULL
    );
END

IF OBJECT_ID(N'dbo.Warehouses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Warehouses (
        WarehouseCode       NVARCHAR(16) NOT NULL PRIMARY KEY,
        Name                NVARCHAR(120) NOT NULL,
        City                NVARCHAR(80) NOT NULL,
        Region              NVARCHAR(60) NOT NULL,
        Address             NVARCHAR(200) NULL,
        ManagerName         NVARCHAR(100) NULL,
        OperationalStatus   NVARCHAR(32) NOT NULL DEFAULT N'Operational',
        Latitude            FLOAT NOT NULL,
        Longitude           FLOAT NOT NULL,
        CapacityTeu         INT NOT NULL DEFAULT 250,
        UtilizedUnits       INT NOT NULL DEFAULT 0
    );
END

IF OBJECT_ID(N'dbo.Drivers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Drivers (
        DriverId            NVARCHAR(32) NOT NULL PRIMARY KEY,
        FullName            NVARCHAR(100) NOT NULL,
        LicenseNo           NVARCHAR(60) NOT NULL,
        Phone               NVARCHAR(32) NULL,
        AssignedWarehouse   NVARCHAR(16) NULL,
        Status              NVARCHAR(32) NOT NULL DEFAULT N'Available'
    );
END

IF OBJECT_ID(N'dbo.Vehicles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Vehicles (
        VehicleId           NVARCHAR(32) NOT NULL PRIMARY KEY,
        RegistrationNo      NVARCHAR(40) NOT NULL UNIQUE,
        VehicleType         NVARCHAR(60) NOT NULL,
        CapacityTons        FLOAT NOT NULL,
        HomeWarehouse       NVARCHAR(16) NULL,
        Status              NVARCHAR(32) NOT NULL DEFAULT N'Active'
    );
END

IF OBJECT_ID(N'dbo.Containers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Containers (
        ContainerId         NVARCHAR(20) NOT NULL PRIMARY KEY,
        ContainerType       NVARCHAR(40) NOT NULL,
        SealNumber          NVARCHAR(40) NULL,
        MaxWeightTons       FLOAT NOT NULL DEFAULT 30.0
    );
END

IF OBJECT_ID(N'dbo.Shipments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Shipments (
        ShipmentId           NVARCHAR(32) NOT NULL PRIMARY KEY,
        ContainerId          NVARCHAR(20) NOT NULL UNIQUE FOREIGN KEY REFERENCES dbo.Containers(ContainerId),
        ManifestNo           NVARCHAR(40) NOT NULL,
        CustomerName         NVARCHAR(120) NULL,
        CustomerEmail        NVARCHAR(150) NULL,
        ReceiverName         NVARCHAR(120) NULL,
        OriginWarehouse      NVARCHAR(16) NOT NULL FOREIGN KEY REFERENCES dbo.Warehouses(WarehouseCode),
        DestinationWarehouse NVARCHAR(16) NOT NULL FOREIGN KEY REFERENCES dbo.Warehouses(WarehouseCode),
        Carrier              NVARCHAR(100) NOT NULL,
        CargoDescription     NVARCHAR(240) NOT NULL,
        ContainerType        NVARCHAR(40) NULL,
        WeightTons           FLOAT NOT NULL,
        DockBay              NVARCHAR(32) NULL,
        Priority             NVARCHAR(24) NOT NULL DEFAULT N'Standard',
        Status               NVARCHAR(32) NOT NULL DEFAULT N'Scheduled',
        CurrentLocation      NVARCHAR(160) NULL,
        DispatcherName       NVARCHAR(100) NULL,
        AssignedDriver       NVARCHAR(100) NULL,
        VehicleDetails       NVARCHAR(80) NULL,
        SealNumber           NVARCHAR(40) NULL,
        TemperatureC         FLOAT NULL,
        DispatchTimeUtc      DATETIME2 NOT NULL,
        EtaUtc               DATETIME2 NOT NULL,
        ActualArrivalUtc     DATETIME2 NULL,
        PodSignedBy          NVARCHAR(120) NULL,
        PodDeliveredAtUtc    DATETIME2 NULL,
        PodNote              NVARCHAR(400) NULL,
        OperationalNotes     NVARCHAR(MAX) NULL,
        IsArchived           BIT NOT NULL DEFAULT 0,
        CreatedAtUtc         DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        LastUpdatedUtc       DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
END

IF OBJECT_ID(N'dbo.Dispatches', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Dispatches (
        DispatchId          NVARCHAR(32) NOT NULL PRIMARY KEY,
        ShipmentId          NVARCHAR(32) NOT NULL FOREIGN KEY REFERENCES dbo.Shipments(ShipmentId) ON DELETE CASCADE,
        ContainerId         NVARCHAR(20) NOT NULL,
        WarehouseCode       NVARCHAR(16) NOT NULL FOREIGN KEY REFERENCES dbo.Warehouses(WarehouseCode),
        DestinationCode     NVARCHAR(16) NOT NULL FOREIGN KEY REFERENCES dbo.Warehouses(WarehouseCode),
        DockBay             NVARCHAR(32) NOT NULL,
        DriverName          NVARCHAR(100) NULL,
        VehicleReg          NVARCHAR(60) NULL,
        DepartureUtc        DATETIME2 NOT NULL,
        ExpectedArrivalUtc  DATETIME2 NOT NULL,
        Status              NVARCHAR(32) NOT NULL DEFAULT N'Pending',
        Notes               NVARCHAR(400) NULL,
        UpdatedAtUtc        DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
END

IF OBJECT_ID(N'dbo.ShipmentEvents', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ShipmentEvents (
        EventId             BIGINT IDENTITY(1,1) PRIMARY KEY,
        ShipmentId          NVARCHAR(32) NOT NULL FOREIGN KEY REFERENCES dbo.Shipments(ShipmentId) ON DELETE CASCADE,
        TimestampUtc        DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        Location            NVARCHAR(160) NOT NULL,
        Status              NVARCHAR(32) NOT NULL,
        Note                NVARCHAR(400) NULL
    );
END

IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Notifications (
        NotificationId      NVARCHAR(32) NOT NULL PRIMARY KEY,
        Category            NVARCHAR(32) NOT NULL,
        Title               NVARCHAR(160) NOT NULL,
        Message             NVARCHAR(400) NOT NULL,
        TargetRef           NVARCHAR(64) NULL,
        Severity            NVARCHAR(24) NOT NULL DEFAULT N'Info',
        IsRead              BIT NOT NULL DEFAULT 0,
        CreatedAtUtc        DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
END

IF OBJECT_ID(N'dbo.Documents', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Documents (
        DocumentId          NVARCHAR(32) NOT NULL PRIMARY KEY,
        ShipmentId          NVARCHAR(32) NOT NULL FOREIGN KEY REFERENCES dbo.Shipments(ShipmentId) ON DELETE CASCADE,
        Name                NVARCHAR(160) NOT NULL,
        Category            NVARCHAR(40) NOT NULL,
        ReferenceCode       NVARCHAR(64) NULL,
        UploadedBy          NVARCHAR(120) NOT NULL,
        UploadedAtUtc       DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
END

IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs (
        AuditId             NVARCHAR(32) NOT NULL PRIMARY KEY,
        TimestampUtc        DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        ActorEmail          NVARCHAR(150) NOT NULL,
        ActorRole           NVARCHAR(40) NOT NULL,
        Action              NVARCHAR(120) NOT NULL,
        Target              NVARCHAR(160) NULL,
        Details             NVARCHAR(500) NULL,
        Severity            NVARCHAR(24) NOT NULL DEFAULT N'Info'
    );
END

IF OBJECT_ID(N'dbo.ShipmentInquiries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ShipmentInquiries (
        InquiryId           NVARCHAR(32) NOT NULL PRIMARY KEY,
        UserEmail           NVARCHAR(150) NOT NULL,
        UserName            NVARCHAR(100) NULL,
        ContainerId         NVARCHAR(20) NULL,
        Category            NVARCHAR(40) NOT NULL,
        Subject             NVARCHAR(160) NOT NULL,
        Message             NVARCHAR(MAX) NOT NULL,
        Status              NVARCHAR(32) NOT NULL DEFAULT N'Open',
        ResponseNote        NVARCHAR(MAX) NULL,
        RespondedBy         NVARCHAR(150) NULL,
        CreatedAtUtc        DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        UpdatedAtUtc        DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Shipments_Status' AND object_id = OBJECT_ID(N'dbo.Shipments'))
    CREATE INDEX IX_Shipments_Status ON dbo.Shipments(Status, IsArchived);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Shipments_Eta' AND object_id = OBJECT_ID(N'dbo.Shipments'))
    CREATE INDEX IX_Shipments_Eta ON dbo.Shipments(EtaUtc);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ShipmentEvents_Shipment' AND object_id = OBJECT_ID(N'dbo.ShipmentEvents'))
    CREATE INDEX IX_ShipmentEvents_Shipment ON dbo.ShipmentEvents(ShipmentId, TimestampUtc DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Dispatches_Warehouse' AND object_id = OBJECT_ID(N'dbo.Dispatches'))
    CREATE INDEX IX_Dispatches_Warehouse ON dbo.Dispatches(WarehouseCode, Status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notifications_Unread' AND object_id = OBJECT_ID(N'dbo.Notifications'))
    CREATE INDEX IX_Notifications_Unread ON dbo.Notifications(IsRead, CreatedAtUtc DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_Timestamp' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
    CREATE INDEX IX_AuditLogs_Timestamp ON dbo.AuditLogs(TimestampUtc DESC);
