# CargoLink — Next-Generation Enterprise Logistics & Shipment Tracking Platform (v3.0)

> **Move Smarter. Track Everything.**

A commercial-grade **ASP.NET MVC 5.3 (.NET Framework 4.8)** logistics management and shipment tracking platform engineered for **Microsoft Azure App Service (Windows)**.

## Hybrid Design System
- **Public Website (`/`, `/Track`, `/Account/*`)**: Dark cinematic aesthetic (`#080D1B`, `#111827`, Electric Blue `#2563EB`, Cyan `#22D3EE`), custom SVG logo mark, glassmorphism, and **GSAP + ScrollTrigger** choreographed motion.
- **Internal Enterprise Application (`/Dashboard`, `/Shipments`, `/Tracking`, `/Dispatch`, `/Warehouses`, `/Analytics`, `/Reports`, `/Notifications`, `/Settings`)**: Refined neutral SaaS dashboard with collapsible left sidebar, top global search (`/` shortcut), Dark/Light mode toggle, notification centre badge, Chart.js visualizations, and Leaflet corridor tracking map.

## 5 Enterprise RBAC Roles (Backend-Enforced)

All accounts use **PBKDF2-HMAC-SHA256** (60,000 iterations + per-user random salt), constant-time verification, login throttling (5 failures → 5-min cooldown), `HttpOnly` + `SameSite=Lax` cookies (`requireSSL="true"` in Release), and live role/status verification on every request.

| Role | Demo Email | Demo Password | Permissions |
|---|---|---|---|
| **Administrator** | `admin@cargolink.local` | `Admin@2026!` | Full system access, Users & Roles, Delete Shipments/Hubs, Audit Log |
| **Logistics Manager** | `manager@cargolink.local` | `Manager@2026!` | Shipments (Archive/Restore), Dispatch, Warehouses, Fleet, Analytics, Reports |
| **Dispatcher** | `dispatch@cargolink.local` | `Dispatch@2026!` | Create/Edit Shipments, Dispatch Schedules, Status Transitions, POD |
| **Warehouse Operator** | `warehouse@cargolink.local` | `Warehouse@2026!` | Update Shipment Status, Attach Documents, Record POD |
| **Tracking Viewer** | `viewer@cargolink.local` | `Viewer@2026!` | Read-only Dashboard, Live Tracking Map, Analytics & Public Tracking |

*(Legacy `Owner` / `User` records in `App_Data/users.json` are automatically normalized to `Administrator` / `TrackingViewer` on startup.)*

## Architecture & Integration Boundaries
- **Controllers:** `Home`, `Track`, `Dashboard`, `Shipments`, `Tracking`, `Dispatch`, `Warehouses`, `Analytics`, `Reports`, `Notifications`, `Settings`, `Account`, `Api`, `Error`, plus legacy redirects (`Portal`, `Owner`).
- **Data Layer (Dual-Mode v3.2):**
  - `Data/CargoLinkSqlRepository.cs` — Parameterized **Azure SQL Database** repository using built-in `System.Data.SqlClient` (zero extra NuGet packages). Automatically runs `Data/CargoLinkSqlSchema.sql` (13 relational tables + indexes + 5 roles) and seeds baseline records on first startup when the `CargoLinkDb` connection string is configured.
  - `Data/CargoLinkStore.cs` — Automatic SQL/JSON coordinator: reads and writes live to Azure SQL when `CargoLinkDb` is connected, and safely falls back to atomic persistent JSON stores under `App_Data/` if SQL is not configured or temporarily paused/unreachable.
- **Services:** `TrackingSimulationService` (corridor interpolation — **explicitly labeled as Simulated Tracking / Demo Mode**), `AnalyticsService` (**labeled as Demonstration Analytics**), and `ReportService` (formula-injection-safe CSV exports).

## Phase 3: Connect Azure SQL Database
1. In **Azure Portal**, open resource group **`rg-cargolink-dev`** → **+ Create** → **Azure SQL** → **SQL Database** (Single database).
   - **Database name:** `sqldb-cargolink-dev`
   - **Server:** Create new (e.g., `sql-cargolink-<yourname>` in the same region as your App Service, e.g. `West US 3`) with **SQL authentication** (`cargolinkadmin` + strong password).
   - **Compute + storage:** **Basic** (~5 DTU, lowest steady cost) or **Free tier / Serverless General Purpose** if eligible on your subscription.
   - **Networking:** Set **Allow Azure services and resources to access this server** = **Yes**.
2. Open the database → **Connection strings** → copy the **ADO.NET (SQL authentication)** string and replace `{your_password}`.
3. Open your App Service → **Settings → Environment variables → Connection strings** → **+ Add**:
   - **Name:** `CargoLinkDb`
   - **Value:** *(your ADO.NET connection string)*
   - **Type:** `SQLAzure`
   - Click **Apply** → **Confirm** (App Service restarts automatically).
4. Verify live:
   - Open `https://<your-app>.azurewebsites.net/health` → confirm `"storageMode": "Azure SQL Database (Live)"`, `"sqlConfigured": true`, `"sqlActive": true`.
   - Open **Settings → Integrations** inside CargoLink → confirm the green **`Azure SQL Database (Live)`** badge.
   - *(Optional)* View your 13 tables in Azure Portal → SQL Database → **Query editor** (e.g., `SELECT * FROM dbo.Shipments;`).

## Deploy / Republish to Azure Windows App Service
1. Unzip `CargoLink-VS2022.zip` and open `CargoLink\CargoLink.sln` in **Visual Studio 2022** (purple icon).
2. Right-click the Solution → **Restore NuGet Packages**, then press **Ctrl + Shift + B** to confirm a clean build.
3. Right-click **`CargoLink.Web`** → **Publish...** → select **Release** (leave *"Remove additional files at destination"* **unchecked** so `App_Data/` records persist) → click **Publish**.
4. Immediately sign in as **Administrator** → **Settings → Profile & Password** and replace all default passwords (or override via Azure App Settings: `CargoLink:OwnerEmail` / `CargoLink:OwnerPassword`).
