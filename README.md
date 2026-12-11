# CampusLost — Campus Lost & Found Management System

CampusLost is a centralized ASP.NET Core Web API and Bootstrap 5 web portal designed for college campuses. Students can report lost or found belongings, upload item photographs, discover potential matches via a transparent rule-based matching algorithm, submit verified ownership claims, and receive in-app notifications while campus administrators moderate reports and manage claims.

---

## Technology Stack

- **Backend:** C# (.NET 8), ASP.NET Core Web API, Entity Framework Core 8, ASP.NET Core Identity, JWT Bearer Authentication, LINQ, Swagger (Swashbuckle)
- **Database:** Microsoft SQL Server (LocalDB or SQL Server Express)
- **Frontend:** HTML5, CSS3, Vanilla JavaScript, Bootstrap 5
- **Development Tools:** Visual Studio Code, .NET 8 SDK, `dotnet-ef`, Git

---

## Project Folder Structure

```text
CampusLost/
├── Controllers/
│   ├── AdminController.cs
│   ├── AuthController.cs
│   ├── ClaimsController.cs
│   ├── ItemsController.cs
│   ├── LookupsController.cs
│   └── NotificationsController.cs
├── Data/
│   ├── ApplicationDbContext.cs
│   └── DbSeeder.cs
├── DTOs/
│   ├── AuthDtos.cs
│   ├── ClaimDtos.cs
│   ├── ItemDtos.cs
│   └── LookupDtos.cs
├── Migrations/
│   └── ... (EF Core InitialCreate migration)
├── Models/
│   ├── ApplicationUser.cs
│   ├── Category.cs
│   ├── Claim.cs
│   ├── Item.cs
│   ├── Location.cs
│   └── Notification.cs
├── Services/
│   ├── ImageStorageService.cs
│   ├── ItemMatchingService.cs
│   └── JwtTokenService.cs
├── wwwroot/
│   ├── css/styles.css
│   ├── images/
│   │   ├── placeholder.svg
│   │   ├── samples/ (real local sample item photographs)
│   │   └── uploads/ (user-uploaded item photographs)
│   ├── js/app.js
│   ├── admin.html
│   ├── browse.html
│   ├── dashboard.html
│   ├── index.html
│   ├── login.html
│   ├── register.html
│   └── report.html
├── appsettings.json
├── appsettings.Development.json
├── CampusLost.csproj
└── Program.cs
```

---

## Prerequisites

1. [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
2. **SQL Server LocalDB** or **SQL Server Express**
3. EF Core CLI tool (optional if running migrations manually; the app also runs `MigrateAsync()` on startup):
   ```powershell
   dotnet tool install --global dotnet-ef --version 8.0.11
   ```

---

## Setup & Configuration

### 1. Configure Secrets Safely (Do Not Commit Passwords or Keys)

Navigate into the `CampusLost` project directory and configure `Jwt:Key` and initial seed passwords via **ASP.NET Core User Secrets** (or environment variables):

```powershell
cd CampusLost
dotnet user-secrets set "Jwt:Key" "ReplaceWithASecureRandomKeyAtLeast32CharactersLong"
dotnet user-secrets set "SeedData:AdminPassword" "CampusAdmin@2026"
dotnet user-secrets set "SeedData:StudentPassword" "Student@2026"
```

### 2. Configure Database Connection

`appsettings.json` defaults to **SQL Server Express**:

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=.\\SQLEXPRESS;Database=CampusLostDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
}
```

If using **SQL Server LocalDB** instead, update `DefaultConnection` to `Server=(localdb)\\mssqllocaldb;Database=CampusLostDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True`.

### 3. Apply Database Migrations

```powershell
dotnet ef database update
```

*(Note: `DbSeeder.SeedAsync()` also automatically applies pending migrations and seeds roles, categories, campus locations, configured accounts, and sample item reports on startup.)*

### 4. Run the Application

```powershell
dotnet run
```

- **Web Portal:** `http://localhost:5082/`
- **Swagger API Documentation:** `http://localhost:5082/swagger`

---

## Free Cloud Deployment from GitHub (MonsterASP.NET)

**CampusLost** requires **.NET 8** and **Microsoft SQL Server** (GitHub Pages only hosts static HTML/JS/CSS and cannot run ASP.NET Core or SQL Server). A free host that supports both without a credit card is **[MonsterASP.NET](https://www.monsterasp.net/)** (Free plan: .NET 8 + 1 MS SQL Server database + GitHub Deploy):

1. Create a free account at **monsterasp.net** and create a **Website (.NET 8)** and a **SQL Server Database** in the control panel.
2. Under Website **Environment Variables**, set:
   - `ConnectionStrings__DefaultConnection` = *(your MonsterASP SQL Server connection string)*
   - `Jwt__Key` = *(a random string of 32+ characters)*
   - `SeedData__AdminPassword` = *(your chosen admin password)*
   - `SeedData__StudentPassword` = *(your chosen demo student password)*
3. Under **Git / GitHub Deploy**, authorize GitHub, select **`SarathChandra26/CampusLost-`**, branch **`main`**, and click **Pull and Publish**.
4. Open your assigned `*.runasp.net` / `*.tryasp.net` URL — `DbSeeder.SeedAsync()` automatically runs EF Core migrations and seeds roles, categories, locations, and sample items on startup.

---

## Key Features

- **Role-Based Authentication:** Student registration, Student & Admin login using ASP.NET Core Identity password hashing and JWT tokens.
- **Lost & Found Reporting:** Authenticated students submit Lost or Found reports with categories, campus locations, incident dates, and validated image uploads (`.jpg`, `.jpeg`, `.png`, `.webp` up to 5 MB with magic-byte checks and GUID filenames).
- **Browse & Search:** LINQ-powered filtering by keyword, category, campus location, and report type (`Lost`/`Found`), sorted by newest first.
- **Rule-Based Matching Engine:** Compares new reports against active opposite-type reports using weighted rules:
  - Category match (35%)
  - Location match (25%)
  - Description/title keyword overlap (up to 25%)
  - Incident date proximity (up to 15%)
- **Claim Management & Privacy:** Students submit ownership claims with a `PrivateVerificationDetail` that is hidden from public endpoints and visible only to Admins.
- **Admin Moderation Portal:** Admins review pending claims with remarks, approve or reject claims, mark items as `Recovered`, and remove inappropriate/duplicate reports.
- **In-App Notifications:** Database-backed alerts for potential matches, claim approvals/rejections, and recovery updates.
