# Asset Tracking System

A C# and .NET 10 console application for managing company assets, employees, asset assignments, maintenance records, and inventory statistics.

The application uses PostgreSQL as its authoritative data store and Entity Framework Core for database access.

## Project Overview

The Asset Tracking System manages company assets across multiple international offices.

It supports the asset lifecycle from registration and updates through employee assignment, maintenance tracking, and logical archiving.

The project retains its original asset-management functionality while extending it with relational database persistence and additional management workflows.

## Features

### 1. Asset Management

- Register computers and mobile phones.
- Store asset brand, model, purchase date, purchase price, and office.
- Store purchase currency and currency conversion information.
- Record serial numbers and warranty expiration dates.
- Generate and maintain asset IDs.
- Update existing asset information.
- Display active assets and group them by office.
- Calculate asset age and end-of-life information based on a three-year lifecycle.
- Archive assets without physically deleting their database records.
- Prevent archiving an asset while it has an active employee assignment.
- Maintain audit records for asset changes.

### 2. International Office and Currency Support

The application includes four office locations:

| Office | Country | Currency |
|---|---|---|
| Sweden | Sweden | SEK |
| USA | United States | USD |
| Germany | Germany | EUR |
| Turkey | Turkey | TRY |

Exchange rates are retrieved from the Frankfurter API.

The application includes fallback handling for unavailable exchange-rate requests. German asset creation and updates are disabled when the required EUR exchange rate cannot be retrieved.

### 3. Employee Management

Employee records contain:

- Employee ID
- Full name
- Department
- Email address
- Active/inactive status

Available operations include:

- Add employees.
- Display all employees.
- Search employees.
- Update employee information.
- Deactivate employees.
- Reactivate employees.
- View an employee's currently assigned assets.
- View an employee's assignment history.

Employees cannot be deactivated while they still have active asset assignments.

### 4. Asset Assignment Management

The assignment system connects assets and employees.

Available operations include:

- Assign an asset to an employee.
- Return an assigned asset.
- Reassign an asset to another employee.
- Display all current assignments.
- View asset assignment history.
- View an employee's current assets.
- View an employee's historical assignments.

Assignment rules:

- An asset can have only one active employee assignment at a time.
- An employee can have multiple assigned assets.
- Returning an asset closes the active assignment without deleting its history.
- Reassignment retains the previous assignment record and creates a new assignment.
- Database constraints protect against multiple active assignments for the same asset.

### 5. Maintenance Management

Maintenance records are stored in PostgreSQL and associated with assets.

Each record can contain:

- Maintenance date
- Next maintenance date
- Maintenance type
- Maintenance notes
- Maintenance cost
- Person who performed the maintenance
- Record creation timestamp

Available operations include:

- Record completed maintenance.
- Update a maintenance record.
- View an asset's maintenance history.
- Find upcoming and overdue maintenance.

The upcoming and overdue report uses the latest maintenance record for each active asset. Older maintenance records remain available in the full maintenance history.

Maintenance changes are recorded in the asset audit trail.

### 6. Dashboard and Statistics

The dashboard calculates its statistics from database records using Entity Framework Core and LINQ.

The dashboard includes:

- Total registered assets.
- Total registered employees.
- Total company asset value in USD.
- Assets approaching their end-of-life date.
- Currently assigned assets.
- Most common asset type.

Additional information includes active and archived assets, active and inactive employees, expired assets, and the asset-type breakdown.

The company asset value is calculated from recorded USD purchase values for active assets.

The dashboard does not use hardcoded result values.

### 7. Data Export and Snapshots

The application supports:

- CSV inventory export.
- Excel inventory export (`.xlsx`).
- PostgreSQL inventory snapshot generation.

The PostgreSQL snapshot is written to:

`assets-postgresql-snapshot.json`

This snapshot is an export of database inventory data. It is not the application's authoritative data store.

## Data Storage

### PostgreSQL

PostgreSQL is the authoritative data store.

Entity Framework Core manages the application's relational data model, including:

- Assets
- Employees
- Asset assignments
- Maintenance records
- Asset audit logs
- Offices
- Currencies
- Exchange rates

The database also uses constraints and indexes to enforce important data-integrity rules.

### Legacy JSON Import

The original `assets.json` file is retained as legacy source data.

It is not the live inventory database.

Menu option 9 imports the original JSON inventory into PostgreSQL.

Before importing, the application:

1. Reads the original JSON file without modifying it.
2. Verifies its SHA-256 integrity hash.
3. Validates the JSON structure and asset IDs.
4. Checks the database for existing records.
5. Prevents an unintended import when conflicting records exist.
6. Imports the records transactionally.

A repeated import is handled safely when the existing database records match the original source.

The original JSON file is not modified or deleted by the import process.

**Important:** The importer expects `assets.json` in the application's output directory.

## Technologies Used

| Technology | Purpose |
|---|---|
| C# | Application programming language |
| .NET 10 | Application framework |
| PostgreSQL | Relational database |
| Entity Framework Core 10.0.16 | ORM and database access |
| Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4 | PostgreSQL EF Core provider |
| LINQ | Database queries and statistics |
| ClosedXML 0.105.1 | Excel export |
| System.Text.Json | Legacy JSON import and snapshot serialization |
| Frankfurter API | Exchange-rate retrieval |
| Visual Studio | Development environment |

## Project Structure

The project separates persistence, domain models, and application services.

```text
AssetTrackingSystem/
│
├── Data/
│   ├── ApplicationDbContext.cs
│   ├── ApplicationDbContextFactory.cs
│   ├── DatabaseConnection.cs
│   ├── LegacyJsonAssetImporter.cs
│   └── Migrations/
│
├── Models/
│   ├── Asset.cs
│   ├── Computer.cs
│   ├── MobilePhone.cs
│   ├── Employee.cs
│   ├── AssetAssignment.cs
│   ├── MaintenanceRecord.cs
│   ├── AssetAuditLog.cs
│   ├── Office.cs
│   ├── Currency.cs
│   └── ExchangeRate.cs
│
├── Services/
│   ├── AssetService.cs
│   ├── EmployeeService.cs
│   ├── AssetAssignmentService.cs
│   ├── MaintenanceService.cs
│   ├── DashboardService.cs
│   └── DatabaseAssetViewer.cs
│
├── Program.cs
├── CurrencyExchangeService.cs
├── AssetTrackingSystem.csproj
└── README.md
```

## Application Menu

The console application currently provides 30 menu options.

| Option | Function |
|---:|---|
| 1 | Display all assets |
| 2 | Exit |
| 3 | Add a new asset |
| 4 | Save all assets now (PostgreSQL inventory snapshot) |
| 5 | Archive asset |
| 6 | Display assets by office |
| 7 | Export assets to CSV |
| 8 | Export assets to Excel |
| 9 | Import legacy JSON inventory into PostgreSQL |
| 10 | View PostgreSQL assets |
| 11 | Update an existing asset |
| 12 | Display all employees |
| 13 | Add a new employee |
| 14 | Search employees |
| 15 | Update employee |
| 16 | Deactivate employee |
| 17 | Reactivate employee |
| 18 | View employee's currently assigned assets |
| 19 | View employee assignment history |
| 20 | Assign an asset to an employee |
| 21 | Return an assigned asset |
| 22 | Reassign an asset |
| 23 | Display all current assignments |
| 24 | View asset assignment history |
| 25 | Display archived assets |
| 26 | Record maintenance |
| 27 | Update maintenance record |
| 28 | View asset maintenance history |
| 29 | View upcoming and overdue maintenance |
| 30 | View dashboard and statistics |

## Requirements

- Windows
- Visual Studio or the .NET 10 SDK
- PostgreSQL
- A database named `asset_tracking_system`
- A PostgreSQL application role named `asset_tracking_app`
- The `dotnet-ef` command-line tool compatible with Entity Framework Core 10

The application checks the database name and database user when establishing its connection.

It expects the following database identity:

| Setting | Required value |
|---|---|
| Database | `asset_tracking_system` |
| Username | `asset_tracking_app` |
| Default local host | `localhost` |
| Default local port | `5432` |

The database role must have the required permissions for database operations and migrations.

## Database Configuration

The application reads its database connection string from this environment variable:

`ASSET_TRACKING_CONNECTION`

Database passwords must not be stored in source code, committed to Git, or included in public configuration files.

### PowerShell: configure and run securely

Open PowerShell in the project directory:

```powershell
Set-Location 'C:\Users\elev\source\repos\AssetTrackingSystem\AssetTrackingSystem'
```

Install the EF Core command-line tool if it is not already available:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.16
```

The following example prompts for the PostgreSQL password without putting the password directly into the command.

It applies pending migrations, builds the project, and starts the application.

```powershell
$securePassword = Read-Host 'PostgreSQL password for asset_tracking_app' -AsSecureString
$bstr = [IntPtr]::Zero
$password = $null
$builder = $null

try {
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
    $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)

    $builder = [System.Data.Common.DbConnectionStringBuilder]::new()
    $builder['Host'] = 'localhost'
    $builder['Port'] = 5432
    $builder['Database'] = 'asset_tracking_system'
    $builder['Username'] = 'asset_tracking_app'
    $builder['Password'] = $password

    $env:ASSET_TRACKING_CONNECTION = $builder.ConnectionString

    dotnet ef database update --project '.\AssetTrackingSystem.csproj'
    if ($LASTEXITCODE -ne 0) { throw 'Database migration failed.' }

    dotnet build '.\AssetTrackingSystem.csproj'
    if ($LASTEXITCODE -ne 0) { throw 'Project build failed.' }

    dotnet run --no-build --project '.\AssetTrackingSystem.csproj'
}
finally {
    Remove-Item Env:ASSET_TRACKING_CONNECTION -ErrorAction SilentlyContinue

    if ($bstr -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
    }

    if ($null -ne $builder) {
        $builder.Clear()
    }

    $password = $null
    $securePassword = $null
}
```

The migration command is required when setting up a new database or applying new migrations. It does not need to be run every time the application starts.

For normal application launches, configure the connection using the secure launcher appropriate for your environment.

## Database Migrations

The project contains the following migrations:

- `20261229202159_InitialPostgreSqlSchema`
- `20261229214317_AddAssetArchivingAndAuditTrail`

To apply pending migrations:

```powershell
dotnet ef database update --project '.\AssetTrackingSystem.csproj'
```

The real `ASSET_TRACKING_CONNECTION` environment variable must be configured before running this command.

Do not use the design-time placeholder connection as a production or application connection.

## Build and Run

From the project directory:

Restore packages:

```powershell
dotnet restore
```

Build:

```powershell
dotnet build
```

Run:

```powershell
dotnet run
```

A valid PostgreSQL connection must be configured before database-backed application operations can run.

## Data Integrity and Safety

The application implements several safeguards:

- PostgreSQL is the authoritative inventory store.
- Asset archiving preserves database records.
- Active assignments prevent asset archiving.
- Employees with active assignments cannot be deactivated.
- An asset cannot have multiple active assignments.
- Assignment history is retained after returns and reassignments.
- Maintenance history is retained after updates.
- Asset changes are recorded in the audit trail.
- Legacy JSON import verifies the original file's integrity.
- Database operations use validation and exception handling.
- Database connection identity is checked before application operations.

## Learning Objectives

This project demonstrates practical experience with:

- C# and object-oriented programming.
- Abstract classes, inheritance, and polymorphism.
- Collections and LINQ.
- Entity Framework Core.
- PostgreSQL and relational database design.
- Database migrations and constraints.
- CRUD operations.
- One-to-many and many-to-one relationships.
- Transactional operations.
- Data validation and exception handling.
- Asynchronous programming.
- External API integration.
- JSON serialization and integrity verification.
- CSV and Excel report generation.
- Separation of concerns and service-based architecture.