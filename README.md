# Library Management System

An Apple-inspired **Library Management System** built from scratch using **C#**, **ASP.NET Core 8.0 MVC**, **Entity Framework Core**, **PostgreSQL** (production), and **SQLite** (local development/tests) for managing book catalogs, student members, book issue/return circulation, overdue fines, and library reports.

## Technology Stack

- **Runtime & Language:** .NET 8.0, C# 12
- **Web Framework:** ASP.NET Core MVC (Razor Views, Tag Helpers, Model Validation, Anti-Forgery Protection)
- **Data Access:** Entity Framework Core 8.0 (`Npgsql.EntityFrameworkCore.PostgreSQL` for PostgreSQL in production; `Microsoft.EntityFrameworkCore.Sqlite` for local development/tests)
- **Authentication:** ASP.NET Core Cookie Authentication (`HttpOnly`, `SameSite=Lax`, 4-hour sliding session) with `PasswordHasher<AdminUser>` (PBKDF2)
- **Frontend:** Razor Views, Custom Apple-Inspired CSS (`wwwroot/css/site.css`), Bootstrap 5 Grid/Modals, Bootstrap Icons, Vanilla JavaScript
- **Testing:** xUnit + `Microsoft.AspNetCore.Mvc.Testing` + Isolated In-Memory SQLite

## Requirements

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`8.0.x`)
- `dotnet-ef` CLI tool (`dotnet tool install --global dotnet-ef --version 8.0.11`)

## Project Structure

```text
LibraryManagementSystem/
├── LibraryManagementSystem.sln
├── README.md
├── .env.example
├── .gitignore
├── LibraryManagementSystem/
│   ├── Configuration/
│   │   └── LibraryRulesOptions.cs
│   ├── Controllers/
│   │   ├── AccountController.cs
│   │   ├── BooksController.cs
│   │   ├── DashboardController.cs
│   │   ├── IssuesController.cs
│   │   ├── ReportsController.cs
│   │   └── StudentsController.cs
│   ├── Data/
│   │   ├── LibraryDbContext.cs
│   │   └── DbInitializer.cs
│   ├── Migrations/
│   ├── Models/
│   ├── Properties/
│   ├── Services/
│   ├── ViewModels/
│   ├── Views/
│   ├── wwwroot/
│   ├── appsettings.json
│   ├── appsettings.Development.json
│   ├── Program.cs
│   └── LibraryManagementSystem.csproj
└── LibraryManagementSystem.Tests/
    ├── TestHelpers/
    ├── BookServiceTests.cs
    ├── CirculationServiceTests.cs
    ├── DatabaseConstraintsTests.cs
    ├── FineServiceTests.cs
    ├── StudentServiceTests.cs
    ├── WebIntegrationTests.cs
    └── LibraryManagementSystem.Tests.csproj
```

## Setup & Running Locally

### 1. Restore Dependencies
```bash
dotnet restore
```

### 2. Build the Solution
```bash
dotnet build
```

### 3. Apply Database Migrations
```bash
dotnet ef database update --project LibraryManagementSystem
```
*(The application also runs `Database.MigrateAsync()` safely on startup and idempotently seeds sample books and students if the catalog is empty, without overwriting user data or creating default admin passwords.)*

### 4. Create an Administrator Account
No hardcoded or default administrator credentials are included. Create an administrator account using either:

- **CLI command (recommended):**
  ```bash
  dotnet run --project LibraryManagementSystem -- create-admin
  ```
- **Or First-Run Browser Setup:** Start the application and navigate to `http://localhost:5000`. When no administrator exists yet, `/Account/Setup` lets you register the initial administrator account and automatically locks itself once created.

### 5. Run the Application
```bash
dotnet run --project LibraryManagementSystem
```
Open **http://localhost:5000** in your browser.

### 6. Run the Automated Test Suite
```bash
dotnet test
```

## Library Lending Rules

Configurable in `LibraryManagementSystem/appsettings.json` under `LibraryRules`:

| Rule | Default |
|------|---------|
| Maximum books per student | `3` |
| Loan period | `14 days` |
| Overdue fine | `₹5.00 per day` |
| Duplicate active issue | Blocked for same student & book |

## Production & Container Deployment

Publish the Release build:
```bash
dotnet publish LibraryManagementSystem/LibraryManagementSystem.csproj --configuration Release --output ./publish
```

Run the published application in a Linux/container environment with PostgreSQL:
```bash
ASPNETCORE_ENVIRONMENT=Production \
ASPNETCORE_URLS=http://0.0.0.0:8080 \
ConnectionStrings__DefaultConnection="Host=<POSTGRES_HOST>;Port=5432;Database=<DB_NAME>;Username=<DB_USER>;Password=<DB_PASSWORD>" \
LibraryRules__LoanPeriodDays=14 \
LibraryRules__MaxBorrowLimit=3 \
LibraryRules__FinePerDay=5.00 \
dotnet ./publish/LibraryManagementSystem.dll
```

*(EF Core applies `Migrations/PostgreSql` automatically on startup via `Database.MigrateAsync()` and idempotently seeds the sample catalog without overwriting existing records or creating default admin passwords.)*

### Docker / Container Deployment (Railway, Docker, Cloud Run)

Build and run using the multi-stage `Dockerfile`:
```bash
docker build -t library-management-system .
docker run -p 8080:8080 \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e ConnectionStrings__DefaultConnection="Host=<POSTGRES_HOST>;Port=5432;Database=<DB_NAME>;Username=<DB_USER>;Password=<DB_PASSWORD>" \
  library-management-system
```

On **Railway**:
Railway automatically detects the root `Dockerfile` and builds the .NET 8 application using the official Microsoft .NET 8 SDK image, bypassing Node.js/package.json. Ensure the following environment variables are set in the Railway service dashboard:
- `ASPNETCORE_ENVIRONMENT=Production`
- `ConnectionStrings__DefaultConnection` (e.g. `${{Postgres.DATABASE_URL}}` or `Host=...`)

### Environment Variables

| Variable | Purpose | Example |
|----------|---------|---------|
| `ASPNETCORE_ENVIRONMENT` | Runtime environment mode | `Production` |
| `ASPNETCORE_URLS` | Listening URL and port (configured in Dockerfile to `http://+:8080`) | `http://+:8080` |
| `ConnectionStrings__DefaultConnection` | PostgreSQL connection string in production (`Host=...` or `postgresql://...`); SQLite (`Data Source=library.db`) is preconfigured in `appsettings.Development.json` for local dev | `Host=<host>;Port=5432;Database=<db>;Username=<user>;Password=<password>` |
| `LibraryRules__LoanPeriodDays` | Default loan duration in days | `14` |
| `LibraryRules__MaxBorrowLimit` | Maximum active borrows per student | `3` |
| `LibraryRules__FinePerDay` | Daily overdue fine rate | `5.00` |
