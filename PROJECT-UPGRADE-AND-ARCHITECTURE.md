# Asset Tracking System — Complete Upgrade and Technical Architecture Overview

## 1. Project Overview

The Asset Tracking System has been significantly upgraded from its original C# console-based asset management application into a database-driven asset management solution.

The original application provided basic asset registration, computer and mobile phone management, asset lifecycle calculations, international currency conversion, inventory display, and file exports.

The upgraded application preserves that original functionality while introducing PostgreSQL database persistence, Entity Framework Core, employee management, asset assignment workflows, maintenance tracking, audit logging, and a database-driven dashboard.

The application remains within the original .NET console project. The new functionality has been integrated into the existing application instead of creating a separate replacement project.

The main objective of this upgrade was to transform the project from a basic asset register into a more complete system that can manage the lifecycle, ownership, maintenance, and financial information of company assets.

## 2. Original Functionality Preserved and Improved

The existing asset management functionality has been retained and connected to the new database architecture.

The application continues to support:

- Computer and mobile phone registration.
- Asset brand, model, purchase date, and purchase price.
- Asset IDs and asset categorization.
- Multiple international office locations.
- International currency conversion.
- Asset age and three-year end-of-life calculations.
- Asset sorting and display.
- CSV inventory exports.
- Excel inventory exports.

Several parts of the original implementation were modified to support database persistence and the expanded data model.

The existing `Asset`, `Computer`, and `MobilePhone` classes remain central to the application. Their functionality has been extended rather than replaced.

Asset deletion has also evolved into logical archiving. Instead of physically deleting a database record, the application marks it inactive and preserves its historical information.

## 3. PostgreSQL and Entity Framework Core Integration

One of the most important upgrades was introducing PostgreSQL as the application's authoritative data store.

Previously, the original application relied on local JSON storage. The upgraded application uses PostgreSQL to persist its operational data.

Entity Framework Core provides the connection between the C# application and the relational database.

### New database components

**ApplicationDbContext.cs**

This is the central Entity Framework Core database context.

It defines the application's database sets, entity relationships, indexes, constraints, and database configuration.

It connects the application's C# models to their corresponding PostgreSQL tables.

**ApplicationDbContextFactory.cs**

This provides Entity Framework Core with a design-time database context for migration operations.

It allows database migrations to be created without embedding real database credentials in the source code.

**DatabaseConnection.cs**

This centralizes the retrieval of the database connection string from the `ASSET_TRACKING_CONNECTION` environment variable.

The application also checks the configured database identity before performing database-backed operations.

### Database migrations

Two migrations were introduced:

1. `20261229202159_InitialPostgreSqlSchema`
2. `20261229214317_AddAssetArchivingAndAuditTrail`

The first migration creates the initial relational database schema.

The second introduces asset archiving and the audit trail functionality.

The migrations allow the database schema to be version-controlled and updated through Entity Framework Core.

### Database tables and relationships

The database model includes:

- Assets
- Employees
- AssetAssignments
- MaintenanceRecords
- AssetAuditLogs
- Offices
- Currencies
- ExchangeRates

These tables allow the application to connect assets with employees, assignments, maintenance records, offices, currencies, and historical changes.

The relationships make it possible to retrieve information across the system without maintaining separate disconnected data collections.

## 4. New Data Models

Several new model classes were introduced to support the extended application.

### Employee.cs

Represents employees who can receive company assets.

Employee information includes:

- Employee ID
- Full name
- Department
- Email address
- Active/inactive status

### AssetAssignment.cs

Represents the relationship between an asset and an employee.

It stores assignment information and allows the application to preserve assignment history when assets are returned or reassigned.

### MaintenanceRecord.cs

Represents maintenance activities associated with individual assets.

It stores maintenance dates, next maintenance dates, maintenance types, notes, costs, and information about who performed the work.

### AssetAuditLog.cs

Stores historical information about asset-related changes.

It helps preserve a record of what changed, when the change occurred, who performed it, and the previous and updated data where applicable.

### Office.cs

Represents the company's office locations.

Each office is associated with a currency and can have additional information such as its address and contact details.

### Currency.cs

Represents supported currencies and their relationships with offices and exchange rates.

### ExchangeRate.cs

Stores exchange-rate information used by the application's currency-related functionality.

Together, these models provide the foundation for the application's relational data architecture.

## 5. New Application Services

The new services separate business logic from the console interface and database configuration.

Rather than placing every operation directly inside `Program.cs`, the application delegates specific responsibilities to dedicated service classes.

This improves organization, maintainability, and the ability to extend individual features without unnecessarily changing unrelated functionality.

### AssetService.cs

Responsible for the main asset-management operations.

It connects the asset models to PostgreSQL through Entity Framework Core.

Its responsibilities include:

- Retrieving assets.
- Creating assets.
- Updating asset information.
- Retrieving individual assets.
- Archiving assets.
- Validating asset operations.
- Recording relevant audit information.

The service ensures that the asset-management functionality operates against the database rather than relying on a local JSON file as the live inventory.

### EmployeeService.cs

Responsible for employee management.

It handles:

- Creating employees.
- Retrieving employees.
- Searching for employees.
- Updating employee information.
- Deactivating employees.
- Reactivating employees.
- Retrieving assignment information.

It also prevents employees from being deactivated while they still have active asset assignments.

### AssetAssignmentService.cs

Responsible for the assignment lifecycle.

It provides operations for:

- Assigning assets.
- Returning assets.
- Reassigning assets.
- Listing current assignments.
- Retrieving assignment history.

Assignment operations are performed transactionally so that related database changes remain consistent.

The database also enforces an important rule: an asset cannot have multiple active employee assignments simultaneously.

An employee, however, can have multiple assets assigned to them.

### MaintenanceService.cs

Responsible for maintenance operations.

It provides functionality for:

- Recording completed maintenance.
- Updating maintenance records.
- Retrieving maintenance history.
- Finding upcoming maintenance.
- Identifying overdue maintenance.

The maintenance report uses the latest maintenance record for each active asset so that an older maintenance schedule does not incorrectly remain overdue after a newer maintenance record has superseded it.

Historical maintenance records remain available.

### DashboardService.cs

Responsible for calculating the application's dashboard statistics.

It uses Entity Framework Core and LINQ to retrieve and calculate information from PostgreSQL.

The dashboard includes:

- Total registered assets.
- Total registered employees.
- Total company asset value in USD.
- Assets approaching expiration.
- Currently assigned assets.
- Most common asset type.

It also provides additional breakdowns, including active and archived assets, employee status, expired assets, and asset-type statistics.

The calculations are database-driven rather than based on hardcoded statistics.

### DatabaseAssetViewer.cs

Provides a dedicated database-backed asset viewing capability.

It allows asset information to be queried and displayed directly from PostgreSQL.

## 6. Asset and Employee Assignment Architecture

The assignment system connects two important parts of the application: assets and employees.

The relationship is managed through the `AssetAssignments` database table.

For example, when an asset is assigned to an employee:

1. The application identifies the asset.
2. It validates that the asset is active and available.
3. It identifies and validates the employee.
4. It creates the assignment record in PostgreSQL.
5. The assignment becomes the current active relationship between the employee and asset.

When the asset is returned, the application closes the active assignment by recording its return information.

When an asset is reassigned, the previous assignment is retained as historical data and a new assignment is created.

This design allows the application to answer questions such as:

- Which employee currently owns an asset?
- Which assets are assigned to a particular employee?
- Which assets has an employee previously used?
- Who previously received a particular asset?
- When was an asset returned?
- How many assets are currently assigned?

The system does not need to discard historical records to represent the current state.

## 7. Maintenance Tracking Architecture

Maintenance management is integrated directly into the asset model through the relationship between `Asset` and `MaintenanceRecord`.

An asset can have multiple maintenance records throughout its lifetime.

This creates a one-to-many relationship:

**One asset → Multiple maintenance records**

When maintenance is recorded, the application stores the new record in PostgreSQL.

When maintenance information is displayed, the application retrieves the appropriate records through Entity Framework Core.

The asset display can also show the latest maintenance date, next scheduled maintenance date, and maintenance notes.

The maintenance history provides the complete historical view, while the upcoming and overdue report uses the newest record for each active asset.

This separates historical maintenance information from the asset's current maintenance schedule.

## 8. Audit Trail and Data Integrity

An additional upgrade was the implementation of an asset audit trail.

The `AssetAuditLog` model and database table preserve information about relevant asset changes.

Audit entries can record:

- The asset involved.
- The operation performed.
- The user or actor responsible.
- The timestamp.
- Previous values.
- Updated values.

This provides traceability and makes it easier to understand how an asset record changed over time.

The database also enforces important integrity rules.

Examples include:

- An asset cannot have more than one active assignment.
- An employee cannot be deactivated while assets remain assigned.
- An asset cannot be archived while an active assignment exists.
- Maintenance dates must satisfy the configured date constraints.
- Maintenance costs cannot be negative.

These controls help ensure that invalid states are prevented at both the application and database levels.

## 9. Legacy JSON Import and Data Preservation

The original `assets.json` file has been preserved.

Rather than removing the original data source or treating it as the live inventory, the project introduces a dedicated legacy import mechanism through `LegacyJsonAssetImporter.cs`.

This importer provides a controlled transition from the original JSON inventory to PostgreSQL.

Before importing, it:

1. Reads the original JSON file.
2. Verifies its SHA-256 integrity hash.
3. Checks the JSON structure.
4. Validates asset IDs.
5. Checks the database for existing records.
6. Prevents conflicting or unintended imports.
7. Imports the information transactionally.

The original JSON file is not modified or deleted by the importer.

PostgreSQL is now the authoritative source for operational asset information.

The application also supports generating a separate PostgreSQL inventory snapshot named `assets-postgresql-snapshot.json`.

This snapshot is an export of database data, not a replacement for the database.

## 10. Currency and International Office Integration

The original currency functionality has been extended to support the expanded office configuration.

The application supports:

- SEK — Swedish krona.
- USD — United States dollar.
- EUR — euro.
- TRY — Turkish lira.

`CurrencyExchangeService.cs` retrieves exchange-rate information from the Frankfurter API.

The application handles unavailable API requests through its configured fallback behaviour.

The office and currency models connect the financial information to the database.

This means that asset purchase prices can be associated with the relevant office and purchase currency.

For dashboard reporting, recorded USD purchase values are used to avoid incorrectly summing amounts denominated in different currencies.

## 11. CSV, Excel, and Database Snapshot Integration

The original reporting functionality has been retained.

The application continues to support:

- CSV exports.
- Excel exports through ClosedXML.
- Database inventory snapshots.

The important change is that inventory data is retrieved from PostgreSQL before being exported.

This ensures that reports reflect the application's current database inventory rather than an outdated local JSON file.

## 12. Program.cs Integration and Application Menu

`Program.cs` remains the main entry point and console interface.

It coordinates the application startup, database connections, currency initialization, menu display, user input, and invocation of the individual services.

The new services are connected through this main application layer.

The menu has expanded from the original eight options to 30 options.

The functionality is organized into five sections:

**Asset Management — Options 1–11**

Asset display, registration, updates, archiving, legacy import, database viewing, and exports.

**Employee Management — Options 12–19**

Employee registration, search, updates, activation status, current assignments, and assignment history.

**Asset Assignment Management — Options 20–25**

Assigning, returning, and reassigning assets, viewing current assignments and assignment history, and displaying archived assets.

**Maintenance Management — Options 26–29**

Recording maintenance, updating maintenance records, viewing maintenance history, and finding upcoming or overdue maintenance.

**Dashboard — Option 30**

Displaying database-driven statistics and inventory information.

The main program therefore acts as the application coordinator, while the services perform the actual business operations.

## 13. How Everything Connects

The overall architecture can be understood as the following flow:

```text
USER
  |
  v
PROGRAM.CS
  |
  +-----------------------------+
  |                             |
  v                             v
CONSOLE MENU              CURRENCY SERVICE
  |                             |
  |                        FRANKFURTER API
  |
  v
APPLICATION SERVICES
  |
  +-------------------------------+
  |              |                |
  v              v                v
ASSET         EMPLOYEE         ASSIGNMENT
SERVICE       SERVICE           SERVICE
  |              |                |
  +--------------+----------------+
                 |
                 v
          MAINTENANCE SERVICE
                 |
                 v
           DASHBOARD SERVICE
                 |
                 v
       APPLICATION DB CONTEXT
                 |
                 v
             POSTGRESQL
                 |
       +---------+----------+
       |         |          |
       v         v          v
     ASSETS   EMPLOYEES   ASSIGNMENTS
       |
       +-------------------------+
       |            |            |
       v            v            v
   MAINTENANCE   AUDIT LOGS   FINANCIAL DATA

                 |
                 v
       REPORTING AND EXPORTS
                 |
          +------+------+
          |             |
          v             v
         CSV          EXCEL
```

The database context connects the application models and services to PostgreSQL.

The services perform the business operations using that shared database architecture.

The console interface provides the user-facing access to those operations.

The currency service provides external exchange-rate information, while the import and export components handle the controlled movement of data between PostgreSQL and external files.

This structure allows each part of the application to have a defined responsibility while remaining connected through the central data model.

## 14. Technologies and Dependencies

The upgraded project uses:

| Technology | Purpose |
|---|---|
| C# | Application programming language |
| .NET 10 | Application framework |
| PostgreSQL 18 | Relational database |
| Entity Framework Core 10.0.16 | Object-relational mapping |
| Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4 | PostgreSQL integration |
| LINQ | Queries, filtering, and statistics |
| ClosedXML 0.105.1 | Excel report generation |
| System.Text.Json | JSON import and snapshot serialization |
| Frankfurter API | Exchange-rate retrieval |
| Visual Studio | Development environment |
| Git and GitHub | Source control and project hosting |

## 15. Security and Configuration

The database configuration has been improved to avoid embedding real database passwords in application source files.

The application reads its connection string from the `ASSET_TRACKING_CONNECTION` environment variable.

It also verifies that the application is connecting to the expected database and dedicated application user.

The database connection configuration and credentials should remain outside the source-controlled repository.

This makes the application configuration easier to maintain and reduces the risk of exposing database credentials.

## 16. Testing and Verification

The upgraded application has undergone build verification and manual runtime testing.

The recorded verification includes:

- Successful .NET 10 project builds.
- Successful application startup with PostgreSQL.
- Successful execution of the database migrations.
- Asset creation, display, update, and archiving workflows.
- Employee creation, search, update, activation, and deactivation.
- Asset assignment, reassignment, and return workflows.
- Prevention of invalid assignment and employee deactivation states.
- Maintenance creation and updating.
- Maintenance history retrieval.
- Upcoming and overdue maintenance reporting.
- Dashboard statistics and asset-type breakdown.
- CSV and Excel export operations.
- Legacy JSON integrity verification and import behaviour.

The maintenance reporting logic was also corrected so that older maintenance records do not continue to appear as the current overdue schedule after a newer maintenance record has been recorded.

The updated maintenance query was successfully built and tested at runtime.

The completed source changes were committed and pushed to the existing GitHub repository.

The corresponding GitHub Actions workflow also reported successful build, status-reporting, and deployment jobs.

These results demonstrate successful verification of the tested workflows. They should not be interpreted as a claim that every possible input, failure condition, or application feature has undergone exhaustive automated testing.

## 17. Final Project Result

The Asset Tracking System has evolved from a basic console-based inventory application into a more complete relational asset management solution.

The original application remains the foundation.

The new database architecture, models, services, and workflows extend that foundation rather than replacing it.

The most important improvements are:

1. PostgreSQL-based persistent data storage.
2. Entity Framework Core integration and database migrations.
3. Employee management.
4. Full asset assignment, return, and reassignment workflows.
5. Maintenance recording and tracking.
6. Asset audit logging.
7. Database-driven dashboard statistics.
8. Logical asset archiving and data preservation.
9. Controlled legacy JSON import.
10. Improved data integrity and database configuration.
11. Preserved CSV and Excel reporting.
12. Clearer separation between the application interface, business services, domain models, and database layer.

The resulting architecture is more organized, maintainable, and extensible.

It also creates a stronger foundation for future improvements, such as additional reports, more asset categories, richer maintenance workflows, enhanced audit capabilities, and further database-driven features.

**The upgraded project is still the original Asset Tracking System, but with a substantially expanded data model, application architecture, and set of management capabilities.**