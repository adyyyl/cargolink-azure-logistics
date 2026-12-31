# CargoLink — Keep It Running Forever + GitHub & LinkedIn Launch Kit

Your Azure account expires on **31 December 2026**. Complete **Part 1 TODAY (30 Dec)** so you never lose your live proof, database, or portfolio links!

---

## Part 1: Backup Before Azure Expires (Do Today — 10 Minutes)

1. **Record a 60–90 second demo video of your REAL live Azure site** (use Windows `Win + G` Xbox Game Bar or OBS):
   - Show the live `https://*.azurewebsites.net` URL in the browser address bar.
   - Scroll the dark cinematic landing page (`Move Smarter. Track Everything.`).
   - Show `/track/CLNK-482910` (public privacy-redacted tracker).
   - Sign in as `admin@cargolink.local` → **Overview Dashboard** → **Live Tracking Map** → **Shipments** → **Waybill Code-39 Barcode** → **Settings → Integrations** showing **`Azure SQL Database (Live)`**.
   - Show `/health` JSON response (`"sqlActive": true`).
2. **Take 6 crisp screenshots** (for your LinkedIn carousel & GitHub README):
   - `rg-cargolink-dev` with tags (`App`, `CostCenter`, `Stage`)
   - IAM showing `CargoLink-Devs` with scoped `Website Contributor`
   - Landing page hero
   - Overview Dashboard (KPIs + Chart.js + Leaflet)
   - Live Tracking Map with active route
   - Azure SQL Database Query Editor showing `SELECT * FROM dbo.Shipments;`
3. **Export your Azure SQL Database** (optional backup):
   - Azure Portal → `sqldb-cargolink-dev` → **Export** (saves a `.bacpac` archive locally) **OR** just note that CargoLink v3.2 auto-creates and re-seeds all 13 tables automatically on any SQL Server / LocalDB!
4. **How to run the FULL real backend locally forever (free!):**
   - Open `CargoLink.sln` in **Visual Studio** (free Community Edition).
   - Press **`F5`** (uses built-in IIS Express + `App_Data/*.json` — or point `CargoLinkDb` in `Web.config` to free **SQL Server LocalDB** / **SQL Server Express** to run all 13 relational tables offline!).

---

## Part 2: Host a Permanent FREE Live Demo Forever (GitHub Pages — 3 Minutes)

Because ASP.NET Framework 4.8 needs Windows IIS, free Linux hosts cannot run the `.csproj` backend. That is why this repo includes **`docs/index.html`** — a **100% standalone, permanent live interactive demo** (zero expiration, zero credit card, free forever!) with all 18 shipments, 8 hubs, Chart.js, Leaflet, Code-39 barcodes, CSV export, dark/light mode, and 5-role switcher.

### Push to GitHub & Turn On GitHub Pages
1. Create a new **Public** repository on GitHub named **`cargolink-azure-logistics`**.
2. Open PowerShell / Command Prompt inside the extracted **`CargoLink`** folder and run:
   ```bash
   git init
   git add .
   git commit -m "feat: CargoLink v3.2 Enterprise Logistics Platform (ASP.NET MVC 5.3 + Azure SQL + Live Demo)"
   git branch -M main
   git remote add origin https://github.com/YOUR-USERNAME/cargolink-azure-logistics.git
   git push -u origin main
   ```
   *(Double-check `.gitignore` is present so `*.PublishSettings`, `*.pubxml.user`, `bin/`, and `obj/` are NEVER pushed!)*
3. On GitHub, go to your repo → **Settings → Pages**:
   - **Source:** `Deploy from a branch`
   - **Branch:** `main` → folder: **`/docs`** → click **Save**.
4. In ~60 seconds, your **permanent live URL** is ready forever:
   ```
   https://YOUR-USERNAME.github.io/cargolink-azure-logistics/
   ```

*(Alternative 10-second option: drag-and-drop `CargoLink-LiveDemo-Static.zip` onto **app.netlify.com/drop** for an instant permanent `*.netlify.app` URL.)*

---

## Part 3: Ready-to-Post LinkedIn Showcase

> **Tip:** Attach your **60–90s demo video** (or a 4–6 slide image carousel) directly to the LinkedIn post — native video/carousels get 3–5× more reach than plain text links. Put the **GitHub Repo** + **Permanent Live Demo URL** in the post **and** add both to your **LinkedIn Profile → Projects** and **Featured** sections!

### Copy-Paste LinkedIn Post
```text
I built and deployed CargoLink — an Enterprise Logistics & Shipment Tracking Platform powered by Microsoft Azure. 🚀

What started as a cloud computing lab grew into a full end-to-end SaaS-style system covering governance, deployment, security, and relational database architecture:

🔹 Phase 1 — Cloud Governance & IAM
• Scoped Resource Group (rg-cargolink-dev) with App, CostCenter & Stage tagging
• Least-privilege Entra ID group (CargoLink-Devs) assigned Website Contributor over IAM

🔹 Phase 2 — Enterprise Web Platform (.NET Framework 4.8)
• Built with ASP.NET MVC 5.3, Razor, Bootstrap 5, GSAP, Chart.js & Leaflet
• Dual aesthetic: dark cinematic public site + enterprise dashboard (light/dark mode)
• 5-role backend-enforced RBAC: Administrator, Logistics Manager, Dispatcher, Warehouse Operator & Tracking Viewer
• Security hardening: PBKDF2-SHA256 (60k iterations + salt), login throttling, CSRF protection, HttpOnly/SameSite cookies & privacy-redacted public tracker (/track/{id})
• Offline Code-39 SVG waybill barcodes, POD capture & formula-safe CSV reports

🔹 Phase 3 — Azure SQL Database Integration
• Parameterized System.Data.SqlClient repository with transactions
• Idempotent 13-table relational schema (auto-bootstrap & seed on startup)
• Automatic graceful fallback to App_Data JSON + live /health probe monitoring

🐛 Real production debugging lesson learned:
After deploying to Azure Windows App Service, /Account/Login threw an HTTP 500 error that local compilation didn't catch. Turning on Azure App Service Log Stream + Application_Error tracing revealed an HttpParseException caused by unescaped `@` characters before `</span>` in Razor (`admin@</span>` → `admin@@</span>`), plus UTF-8 mojibake fixed via `fileEncoding="utf-8"` and asset cache-busting (`?v=3.2.0`). Huge reminder that observability beats guessing!

⚠️ Note: Simulated demo telemetry & sample analytics are explicitly labeled throughout the UI.

🌐 Permanent Interactive Demo (stays live on GitHub Pages): https://YOUR-USERNAME.github.io/cargolink-azure-logistics/
💻 Full Source Code + 13-Table Azure SQL Schema: https://github.com/YOUR-USERNAME/cargolink-azure-logistics

Feedback, reviews, and cloud architecture suggestions are welcome!

#MicrosoftAzure #CloudComputing #ASPNET #DotNet #AzureSQL #SoftwareEngineering #WebDevelopment #EntraID #PortfolioProject #LogisticsTech
```

### LinkedIn Profile → "Projects" Entry
- **Title:** `CargoLink — Enterprise Logistics & Shipment Tracking Platform (Azure)`
- **Associated with:** *(your college / organization)*
- **Description:** `Built and deployed a full-stack enterprise logistics portal using ASP.NET MVC 5.3 (.NET Framework 4.8), Microsoft Azure App Service (Windows), Entra ID IAM, and a 13-table Azure SQL Database. Implemented 5-role backend RBAC, PBKDF2-SHA256 authentication, privacy-redacted customer tracking, Leaflet route maps, Chart.js analytics, offline Code-39 waybill barcodes, and a permanent GitHub Pages interactive demo.`
- **Skills:** `Microsoft Azure`, `Azure SQL`, `ASP.NET MVC`, `C#`, `.NET Framework`, `SQL Server`, `Entra ID`, `JavaScript`, `Bootstrap`, `Git`
