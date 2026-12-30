using AssetTrackingSystem;
using AssetTrackingSystem.Data;
using AssetTrackingSystem.Models;
using AssetTrackingSystem.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Text.Json;

// ============================================================
// 1. APPLICATION INITIALIZATION
// ============================================================

Directory.SetCurrentDirectory(AppContext.BaseDirectory);

AssetFileManager fileManager = new();

CurrencyExchangeService currencyService = new();

decimal sekRate = 10m;
decimal tryRate = 30m;
bool eurRateAvailable = false;

try
{
    sekRate = await currencyService.GetExchangeRateAsync("SEK");
    Console.WriteLine($"USD/SEK: {sekRate}");
}
catch (Exception ex)
{
    Console.WriteLine($"SEK API unavailable; using fallback rate. {ex.Message}");
}

try
{
    tryRate = await currencyService.GetExchangeRateAsync("TRY");
    Console.WriteLine($"USD/TRY: {tryRate}");
}
catch (Exception ex)
{
    Console.WriteLine($"TRY API unavailable; using fallback rate. {ex.Message}");
}

Asset.SetExchangeRates(sekRate, tryRate);

try
{
    decimal eurRate = await currencyService.GetExchangeRateAsync("EUR");

    Asset.SetExchangeRates(sekRate, tryRate, eurRate);
    eurRateAvailable = true;

    Console.WriteLine($"USD/EUR: {eurRate}");
}
catch (Exception ex)
{
    Console.WriteLine($"EUR API unavailable. German asset creation is disabled. {ex.Message}");
}

// PostgreSQL is the authoritative inventory.
// The original assets.json is retained exclusively as legacy source data.

// ============================================================
// 2. MAIN MENU
// ============================================================

bool running = true;

while (running)
{
    Console.WriteLine();
    Console.WriteLine("========== ASSET TRACKING SYSTEM ==========");
    Console.WriteLine("ASSET MANAGEMENT");
    Console.WriteLine("1. Display all assets");
    Console.WriteLine("2. Exit");
    Console.WriteLine("3. Add a new asset");
    Console.WriteLine("4. Save all assets now");
    Console.WriteLine("5. Archive asset");
    Console.WriteLine("6. Display assets by office");
    Console.WriteLine("7. Export assets to CSV");
    Console.WriteLine("8. Export assets to Excel");
    Console.WriteLine("9. Import legacy JSON inventory into PostgreSQL");
    Console.WriteLine("10. View PostgreSQL assets");
    Console.WriteLine("11. Update an existing asset");

    Console.WriteLine();
    Console.WriteLine("EMPLOYEE MANAGEMENT");
    Console.WriteLine("12. Display all employees");
    Console.WriteLine("13. Add a new employee");
    Console.WriteLine("14. Search employees");
    Console.WriteLine("15. Update employee");
    Console.WriteLine("16. Deactivate employee");
    Console.WriteLine("17. Reactivate employee");
    Console.WriteLine("18. View employee's currently assigned assets");
    Console.WriteLine("19. View employee assignment history");

    Console.WriteLine();
    Console.WriteLine("ASSET ASSIGNMENT MANAGEMENT");
    Console.WriteLine("20. Assign an asset to an employee");
    Console.WriteLine("21. Return an assigned asset");
    Console.WriteLine("22. Reassign an asset");
    Console.WriteLine("23. Display all current assignments");
    Console.WriteLine("24. View asset assignment history");
    Console.WriteLine("25. Display archived assets");

    Console.WriteLine();
    Console.WriteLine("MAINTENANCE MANAGEMENT");
    Console.WriteLine("26. Record maintenance");
    Console.WriteLine("27. Update maintenance record");
    Console.WriteLine("28. View asset maintenance history");
    Console.WriteLine("29. View upcoming and overdue maintenance");

    Console.WriteLine();
    Console.WriteLine("DASHBOARD");
    Console.WriteLine("30. View dashboard and statistics");

    Console.WriteLine("===========================================");
    Console.Write("Choose an option: ");

    string choice = Console.ReadLine() ?? "";

    switch (choice)
    {
        case "1":
            await RunDatabaseOperationAsync(DisplayAllAssetsAsync);
            break;

        case "2":
            running = false;
            Console.WriteLine("Exiting application...");
            break;

        case "3":
            await RunDatabaseOperationAsync(AddAssetAsync);
            break;

        case "4":
            await RunDatabaseOperationAsync(SaveDatabaseSnapshotAsync);
            break;

        case "5":
            await RunDatabaseOperationAsync(ArchiveAssetAsync);
            break;

        case "6":
            await RunDatabaseOperationAsync(DisplayAssetsByOfficeAsync);
            break;

        case "7":
            await RunDatabaseOperationAsync(ExportAssetsToCsvAsync);
            break;

        case "8":
            await RunDatabaseOperationAsync(ExportAssetsToExcelAsync);
            break;

        case "9":
            await RunDatabaseOperationAsync(ImportLegacyAssetsToDatabaseAsync);
            break;

        case "10":
            await RunDatabaseOperationAsync(ViewPostgreSqlAssetsAsync);
            break;

        case "11":
            await RunDatabaseOperationAsync(UpdateAssetAsync);
            break;

        case "12":
            await RunDatabaseOperationAsync(DisplayEmployeesAsync);
            break;

        case "13":
            await RunDatabaseOperationAsync(AddEmployeeAsync);
            break;

        case "14":
            await RunDatabaseOperationAsync(SearchEmployeesAsync);
            break;

        case "15":
            await RunDatabaseOperationAsync(UpdateEmployeeAsync);
            break;

        case "16":
            await RunDatabaseOperationAsync(DeactivateEmployeeAsync);
            break;

        case "17":
            await RunDatabaseOperationAsync(ReactivateEmployeeAsync);
            break;

        case "18":
            await RunDatabaseOperationAsync(DisplayEmployeeCurrentAssetsAsync);
            break;

        case "19":
            await RunDatabaseOperationAsync(DisplayEmployeeAssignmentHistoryAsync);
            break;

        case "20":
            await RunDatabaseOperationAsync(AssignAssetAsync);
            break;

        case "21":
            await RunDatabaseOperationAsync(ReturnAssetAsync);
            break;

        case "22":
            await RunDatabaseOperationAsync(ReassignAssetAsync);
            break;

        case "23":
            await RunDatabaseOperationAsync(DisplayAllCurrentAssignmentsAsync);
            break;

        case "24":
            await RunDatabaseOperationAsync(DisplayAssetAssignmentHistoryAsync);
            break;

        case "25":
            await RunDatabaseOperationAsync(DisplayArchivedAssetsAsync);
            break;

        case "26":
            await RunDatabaseOperationAsync(RecordMaintenanceAsync);
            break;

        case "27":
            await RunDatabaseOperationAsync(UpdateMaintenanceAsync);
            break;

        case "28":
            await RunDatabaseOperationAsync(DisplayAssetMaintenanceHistoryAsync);
            break;

        case "29":
            await RunDatabaseOperationAsync(DisplayUpcomingMaintenanceAsync);
            break;

        case "30":
            await RunDatabaseOperationAsync(DisplayDashboardAsync);
            break;

        default:
            Console.WriteLine("Invalid option. Try again.");
            break;
    }
}

// ============================================================
// 3. DATABASE CONNECTION AND VERIFICATION
// ============================================================

async Task<ApplicationDbContext> CreateVerifiedDatabaseContextAsync()
{
    string configuredConnection =
        DatabaseConnection.GetRequiredConnectionString();

    var connectionBuilder =
        new NpgsqlConnectionStringBuilder(configuredConnection);

    if (connectionBuilder.Database != "asset_tracking_system")
    {
        throw new InvalidOperationException(
            "Connection rejected. Expected database: asset_tracking_system.");
    }

    if (connectionBuilder.Username != "asset_tracking_app")
    {
        throw new InvalidOperationException(
            "Connection rejected. Use the dedicated asset_tracking_app role.");
    }

    var options =
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionBuilder.ConnectionString)
            .Options;

    var dbContext = new ApplicationDbContext(options);

    try
    {
        await dbContext.Database.OpenConnectionAsync();

        try
        {
            await using var command =
                dbContext.Database.GetDbConnection().CreateCommand();

            command.CommandText =
                "SELECT current_database(), current_user;";

            await using var reader =
                await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
            {
                throw new InvalidOperationException(
                    "PostgreSQL did not return connection identity information.");
            }

            string actualDatabase = reader.GetString(0);
            string actualUser = reader.GetString(1);

            if (actualDatabase != "asset_tracking_system" ||
                actualUser != "asset_tracking_app")
            {
                throw new InvalidOperationException(
                    "PostgreSQL returned an unexpected database identity.");
            }
        }
        finally
        {
            await dbContext.Database.CloseConnectionAsync();
        }

        const string requiredMigration =
            "20261229214317_AddAssetArchivingAndAuditTrail";

        var migrations =
            await dbContext.Database.GetAppliedMigrationsAsync();

        if (!migrations.Contains(
                requiredMigration,
                StringComparer.Ordinal))
        {
            throw new InvalidOperationException(
                "The required database migration has not been applied.");
        }

        return dbContext;
    }
    catch
    {
        await dbContext.DisposeAsync();
        throw;
    }
}

// ============================================================
// 4. CENTRALIZED DATABASE ERROR HANDLING
// ============================================================

async Task RunDatabaseOperationAsync(Func<Task> operation)
{
    try
    {
        await operation();
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("Operation cancelled.");
    }
    catch (Exception ex)
    {
        Console.WriteLine();
        Console.WriteLine("The requested operation could not be completed.");
        Console.WriteLine($"Reason: {ex.Message}");
    }
}

// ============================================================
// 5. ASSET MANAGEMENT
// ============================================================

async Task DisplayAllAssetsAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetService service = new(db);

    List<Asset> assets = await service.GetAllAsync();

    Console.WriteLine();
    Console.WriteLine("========== POSTGRESQL ASSET INVENTORY ==========");
    Console.WriteLine($"Total active assets: {assets.Count}");

    if (assets.Count == 0)
    {
        Console.WriteLine("No active assets are registered.");
        return;
    }

    foreach (Asset asset in assets)
    {
        DisplayAssetDetails(asset);
    }

    Console.WriteLine("================================================");
}

void DisplayAssetDetails(Asset asset)
{
    ConsoleColor originalColor = Console.ForegroundColor;

    string status = asset.GetAssetStatus();

    Console.ForegroundColor = status switch
    {
        "Red" => ConsoleColor.Red,
        "Yellow" => ConsoleColor.Yellow,
        _ => ConsoleColor.Green
    };

    Console.WriteLine($"Asset status: {status}");
    Console.ForegroundColor = originalColor;

    Console.WriteLine("----------------------------------------");
    Console.WriteLine($"Asset ID: {asset.AssetId}");
    Console.WriteLine($"Subtype: {asset.GetType().Name}");
    Console.WriteLine($"Asset type: {asset.AssetType}");
    Console.WriteLine($"Category: {asset.GetAssetCategory()}");
    Console.WriteLine($"Brand: {asset.Brand}");
    Console.WriteLine($"Model: {asset.Model}");
    Console.WriteLine($"Purchase date: {asset.PurchaseDate:yyyy-MM-dd}");
    Console.WriteLine($"End of life: {asset.GetEndOfLifeDate():yyyy-MM-dd}");
    Console.WriteLine($"Asset age: {asset.GetAssetAge()} years");
    Console.WriteLine($"Remaining life: {asset.GetRemainingLife().TotalDays:F2} days");
    Console.WriteLine($"Purchase price USD: {asset.PriceUSD:F2}");
    Console.WriteLine($"Purchase price local: {asset.PriceLocal:F4}");
    Console.WriteLine($"Office: {asset.Office}");
    Console.WriteLine($"Currency: {asset.PurchaseCurrency?.Code ?? asset.CurrencyCode}");
    Console.WriteLine($"Serial number: {asset.SerialNumber ?? "Not registered"}");

    Console.WriteLine(
        $"Warranty expiration: " +
        $"{asset.WarrantyExpirationDate?.ToString("yyyy-MM-dd") ?? "Not registered"}");

    // Maintenance information is calculated from the latest
    // maintenance record loaded through the Asset navigation property.

    Console.WriteLine();
    Console.WriteLine("MAINTENANCE INFORMATION");

    Console.WriteLine(
        $"Last maintenance: {asset.LastMaintenanceDate?.ToString("yyyy-MM-dd") ?? "Not recorded"}");

    Console.WriteLine(
        $"Next maintenance: {asset.NextMaintenanceDate?.ToString("yyyy-MM-dd") ?? "Not scheduled"}");

    Console.WriteLine(
        $"Maintenance notes: {asset.MaintenanceNotes ?? "Not recorded"}");
}

async Task AddAssetAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetService service = new(db);

    List<Office> offices = await GetAvailableOfficesAsync(db);

    if (offices.Count == 0)
    {
        Console.WriteLine("No active offices are available.");
        return;
    }

    Console.WriteLine();
    Console.WriteLine("===== ADD NEW ASSET =====");
    Console.WriteLine("1. Computer");
    Console.WriteLine("2. Mobile Phone");

    string assetChoice = GetValidChoice(
        "Select asset type: ",
        new[] { "1", "2" });

    string brand = GetValidText("Brand", 100);
    string model = GetValidText("Model", 120);
    DateTime purchaseDate = GetValidPurchaseDate();
    decimal priceUSD = GetValidPrice();
    Office office = SelectOffice(offices);

    string serialNumber = GetValidSerialNumber();
    DateOnly? warrantyDate =
        GetOptionalWarrantyDate(purchaseDate);

    Asset newAsset = assetChoice switch
    {
        "1" => new Computer(
            brand,
            model,
            purchaseDate,
            priceUSD,
            office.OfficeName,
            "Computer"),

        "2" => new MobilePhone(
            brand,
            model,
            purchaseDate,
            priceUSD,
            office.OfficeName,
            "Mobile Phone"),

        _ => throw new InvalidOperationException(
            "Unsupported asset type.")
    };

    newAsset.SerialNumber = serialNumber;
    newAsset.WarrantyExpirationDate = warrantyDate;

    Asset createdAsset = await service.CreateAsync(newAsset);

    Console.WriteLine();
    Console.WriteLine("Asset successfully created in PostgreSQL.");
    Console.WriteLine($"Generated asset ID: {createdAsset.AssetId}");
    Console.WriteLine($"Office: {createdAsset.Office}");
    Console.WriteLine($"Currency: {office.Currency.Code}");
    Console.WriteLine($"Price USD: {createdAsset.PriceUSD:F2}");
    Console.WriteLine($"Price local: {createdAsset.PriceLocal:F4}");
    Console.WriteLine("Audit entry created.");
}

async Task UpdateAssetAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetService service = new(db);

    int assetId = GetValidId("asset");

    Asset? existingAsset = await service.GetByIdAsync(assetId);

    if (existingAsset is null)
    {
        Console.WriteLine($"No active asset exists with ID {assetId}.");
        return;
    }

    if (existingAsset.Office == "Germany" && !eurRateAvailable)
    {
        Console.WriteLine(
            "German asset update is unavailable because the EUR rate could not be retrieved.");
        return;
    }

    Console.WriteLine();
    Console.WriteLine("===== CURRENT ASSET =====");
    DisplayAssetDetails(existingAsset);

    Console.WriteLine();
    Console.WriteLine("Enter replacement information.");

    List<Office> offices = await GetAvailableOfficesAsync(db);

    string brand = GetValidText("Brand", 100);
    string model = GetValidText("Model", 120);
    DateTime purchaseDate = GetValidPurchaseDate();
    decimal priceUSD = GetValidPrice();
    Office office = SelectOffice(offices);

    string serialNumber = GetValidSerialNumber();
    DateOnly? warrantyDate =
        GetOptionalWarrantyDate(purchaseDate);

    Asset replacement = existingAsset switch
    {
        Computer => new Computer(
            brand, model, purchaseDate, priceUSD,
            office.OfficeName, "Computer"),

        MobilePhone => new MobilePhone(
            brand, model, purchaseDate, priceUSD,
            office.OfficeName, "Mobile Phone"),

        _ => throw new InvalidOperationException(
            "Unsupported asset subtype.")
    };

    replacement.SerialNumber = serialNumber;
    replacement.WarrantyExpirationDate = warrantyDate;

    Asset updatedAsset =
        await service.UpdateAsync(assetId, replacement);

    Console.WriteLine("Asset successfully updated.");
    Console.WriteLine($"Asset ID retained: {updatedAsset.AssetId}");
    Console.WriteLine("Update audit entry created.");
}

async Task ArchiveAssetAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetService service = new(db);

    int assetId = GetValidId("asset");

    Asset? asset = await service.GetByIdAsync(assetId);

    if (asset is null)
    {
        Console.WriteLine($"No active asset exists with ID {assetId}.");
        return;
    }

    Console.WriteLine();
    Console.WriteLine("===== ASSET SELECTED FOR ARCHIVING =====");
    Console.WriteLine($"Asset ID: {asset.AssetId}");
    Console.WriteLine($"Brand: {asset.Brand}");
    Console.WriteLine($"Model: {asset.Model}");
    Console.WriteLine($"Office: {asset.Office}");

    Console.WriteLine();
    Console.WriteLine(
        "Archiving removes the asset from the active inventory but retains its history.");

    Console.Write(
        $"Type ARCHIVE {assetId} to archive this asset: ");

    string confirmation = Console.ReadLine() ?? "";

    if (!string.Equals(
            confirmation,
            $"ARCHIVE {assetId}",
            StringComparison.Ordinal))
    {
        Console.WriteLine("Archiving cancelled.");
        return;
    }

    await service.DeleteAsync(assetId);

    Console.WriteLine($"Asset {assetId} was archived successfully.");
    Console.WriteLine("Asset data and historical records remain in PostgreSQL.");
    Console.WriteLine("Archive audit entry created.");
}

async Task DisplayAssetsByOfficeAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetService service = new(db);

    List<Asset> assets = await service.GetAllAsync();

    Console.WriteLine();
    Console.WriteLine("===== ACTIVE ASSETS BY OFFICE =====");

    foreach (var group in assets
                 .OrderBy(asset => asset.Office)
                 .ThenBy(asset => asset.PurchaseDate)
                 .GroupBy(asset => asset.Office))
    {
        Console.WriteLine();
        Console.WriteLine($"OFFICE: {group.Key}");

        foreach (Asset asset in group)
        {
            Console.WriteLine(
                $"ID: {asset.AssetId} | " +
                $"{asset.Brand} {asset.Model} | " +
                $"{asset.AssetType} | " +
                $"{asset.PriceLocal:F4} " +
                $"{asset.PurchaseCurrency?.Code ?? asset.CurrencyCode}");
        }

        Console.WriteLine($"Assets in office: {group.Count()}");
    }

    if (assets.Count == 0)
    {
        Console.WriteLine("No active assets are registered.");
    }
}

async Task ExportAssetsToCsvAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetService service = new(db);

    List<Asset> assets = await service.GetAllAsync();

    string path = GetOutputFilePath("CSV");

    fileManager.ExportAssetsToCsv(assets, path);
}

async Task ExportAssetsToExcelAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetService service = new(db);

    List<Asset> assets = await service.GetAllAsync();

    string path = GetOutputFilePath("Excel");

    fileManager.ExportAssetsToExcel(assets, path);
}

async Task SaveDatabaseSnapshotAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetService service = new(db);

    List<Asset> assets = await service.GetAllAsync();

    string snapshotPath = Path.Combine(
        AppContext.BaseDirectory,
        "assets-postgresql-snapshot.json");

    string json = JsonSerializer.Serialize(
        assets,
        new JsonSerializerOptions
        {
            WriteIndented = true
        });

    await File.WriteAllTextAsync(
        snapshotPath,
        json,
        new UTF8Encoding(false));

    Console.WriteLine("PostgreSQL asset snapshot saved.");
    Console.WriteLine(snapshotPath);
    Console.WriteLine($"Active assets included: {assets.Count}");
    Console.WriteLine("The original assets.json file was not modified.");
}

async Task ViewPostgreSqlAssetsAsync()
{
    string connectionString =
        DatabaseConnection.GetRequiredConnectionString();

    await DatabaseAssetViewer.DisplayAsync(connectionString);
}

async Task DisplayArchivedAssetsAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    List<Asset> archivedAssets = await db.Assets
        .IgnoreQueryFilters()
        .AsNoTracking()
        .Include(asset => asset.PurchaseCurrency)
        .Where(asset => !asset.IsActive)
        .OrderBy(asset => asset.AssetId)
        .ToListAsync();

    Console.WriteLine();
    Console.WriteLine("===== ARCHIVED ASSETS =====");
    Console.WriteLine($"Archived assets: {archivedAssets.Count}");

    foreach (Asset asset in archivedAssets)
    {
        Console.WriteLine("----------------------------------------");
        Console.WriteLine($"Asset ID: {asset.AssetId}");
        Console.WriteLine($"Brand: {asset.Brand}");
        Console.WriteLine($"Model: {asset.Model}");
        Console.WriteLine($"Office: {asset.Office}");
        Console.WriteLine($"Asset type: {asset.AssetType}");
        Console.WriteLine("Status: Archived");
    }

    if (archivedAssets.Count == 0)
    {
        Console.WriteLine("No archived assets exist.");
    }
}

// ============================================================
// 6. LEGACY JSON IMPORT
// ============================================================

async Task ImportLegacyAssetsToDatabaseAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    string jsonPath = Path.Combine(
        AppContext.BaseDirectory,
        "assets.json");

    if (!File.Exists(jsonPath))
    {
        throw new FileNotFoundException(
            "The original legacy assets.json file was not found.",
            jsonPath);
    }

    Console.WriteLine($"Legacy source: {jsonPath}");
    Console.WriteLine("Verifying original file integrity...");

    LegacyJsonAssetImporter importer = new(db);

    LegacyAssetImportResult result =
        await importer.ImportAsync(jsonPath);

    if (result.AlreadyImported)
    {
        Console.WriteLine("Legacy inventory has already been imported.");
        Console.WriteLine($"Matching assets: {result.SourceAssetCount}");
    }
    else
    {
        Console.WriteLine("Legacy inventory imported successfully.");
        Console.WriteLine($"Assets imported: {result.ImportedCount}");
    }

    Console.WriteLine($"SHA-256: {result.Sha256}");
    Console.WriteLine("Original JSON file was not modified.");
}

// ============================================================
// 7. EMPLOYEE MANAGEMENT
// ============================================================

async Task DisplayEmployeesAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    // Deliberately do not filter on IsActive.
    // The assignment requires displaying all employees.

    List<Employee> employees = await db.Employees
        .AsNoTracking()
        .OrderBy(employee => employee.IsActive ? 0 : 1)
        .ThenBy(employee => employee.FullName)
        .ThenBy(employee => employee.EmployeeId)
        .ToListAsync();

    int activeCount =
        employees.Count(employee => employee.IsActive);

    int inactiveCount =
        employees.Count - activeCount;

    Console.WriteLine();
    Console.WriteLine("===== ALL EMPLOYEES =====");
    Console.WriteLine($"Total employees: {employees.Count}");
    Console.WriteLine($"Active employees: {activeCount}");
    Console.WriteLine($"Inactive employees: {inactiveCount}");

    foreach (Employee employee in employees)
    {
        DisplayEmployeeDetails(employee);
    }

    if (employees.Count == 0)
    {
        Console.WriteLine("No employees are registered.");
    }
}

void DisplayEmployeeDetails(Employee employee)
{
    Console.WriteLine("----------------------------------------");
    Console.WriteLine($"Employee ID: {employee.EmployeeId}");
    Console.WriteLine($"Full name: {employee.FullName}");
    Console.WriteLine($"Department: {employee.Department}");
    Console.WriteLine($"Email: {employee.Email}");
    Console.WriteLine(
        $"Status: {(employee.IsActive ? "Active" : "Inactive")}");
}

async Task AddEmployeeAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    EmployeeService service = new(db);

    Console.WriteLine();
    Console.WriteLine("===== ADD NEW EMPLOYEE =====");

    string fullName = GetValidText("Full name", 160);
    string department = GetValidText("Department", 120);
    string email = GetValidEmail();

    Employee employee = await service.CreateAsync(
        fullName,
        department,
        email);

    Console.WriteLine();
    Console.WriteLine("Employee successfully created.");
    Console.WriteLine($"Generated employee ID: {employee.EmployeeId}");
    Console.WriteLine($"Name: {employee.FullName}");
    Console.WriteLine($"Department: {employee.Department}");
    Console.WriteLine($"Email: {employee.Email}");
}

async Task SearchEmployeesAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    EmployeeService service = new(db);

    Console.Write("Enter name, department or email to search: ");

    string searchTerm = Console.ReadLine() ?? "";

    List<Employee> results =
        await service.SearchAsync(searchTerm);

    Console.WriteLine();
    Console.WriteLine($"Search results: {results.Count}");

    foreach (Employee employee in results)
    {
        DisplayEmployeeDetails(employee);
    }

    if (results.Count == 0)
    {
        Console.WriteLine("No matching employees found.");
    }
}

async Task UpdateEmployeeAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    EmployeeService service = new(db);

    int employeeId = GetValidId("employee");

    Employee? existingEmployee =
        await service.GetByIdAsync(employeeId);

    if (existingEmployee is null)
    {
        Console.WriteLine("Active employee not found.");
        return;
    }

    Console.WriteLine();
    Console.WriteLine("===== CURRENT EMPLOYEE =====");
    DisplayEmployeeDetails(existingEmployee);

    Console.WriteLine();
    Console.WriteLine("Enter replacement employee information.");

    string fullName = GetValidText("Full name", 160);
    string department = GetValidText("Department", 120);
    string email = GetValidEmail();

    Employee updatedEmployee = await service.UpdateAsync(
        employeeId,
        fullName,
        department,
        email);

    Console.WriteLine("Employee successfully updated.");
    Console.WriteLine($"Employee ID retained: {updatedEmployee.EmployeeId}");
}

async Task DeactivateEmployeeAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    EmployeeService service = new(db);

    int employeeId = GetValidId("employee");

    Employee? employee = await service.GetByIdAsync(
        employeeId,
        includeInactive: true);

    if (employee is null)
    {
        Console.WriteLine("Employee not found.");
        return;
    }

    if (!employee.IsActive)
    {
        Console.WriteLine("Employee is already inactive.");
        return;
    }

    Console.WriteLine();
    DisplayEmployeeDetails(employee);

    Console.Write(
        $"Type DEACTIVATE {employeeId} to deactivate this employee: ");

    if (Console.ReadLine() != $"DEACTIVATE {employeeId}")
    {
        Console.WriteLine("Deactivation cancelled.");
        return;
    }

    await service.DeactivateAsync(employeeId);

    Console.WriteLine("Employee deactivated successfully.");
    Console.WriteLine("Historical employee and assignment records are retained.");
}

async Task ReactivateEmployeeAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    EmployeeService service = new(db);

    int employeeId = GetValidId("employee");

    Employee employee =
        await service.ReactivateAsync(employeeId);

    Console.WriteLine(
        $"Employee {employee.EmployeeId} ({employee.FullName}) is active again.");
}

// ============================================================
// 8. EMPLOYEE ASSET AND ASSIGNMENT HISTORY
// ============================================================

async Task DisplayEmployeeCurrentAssetsAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    EmployeeService service = new(db);

    int employeeId = GetValidId("employee");

    Employee? employee =
        await service.GetByIdAsync(employeeId);

    if (employee is null)
    {
        Console.WriteLine("Active employee not found.");
        return;
    }

    List<AssetAssignment> assignments =
        await service.GetCurrentAssignmentsAsync(employeeId);

    Console.WriteLine();
    Console.WriteLine($"===== CURRENT ASSETS: {employee.FullName} =====");
    Console.WriteLine($"Employee ID: {employee.EmployeeId}");
    Console.WriteLine($"Assigned assets: {assignments.Count}");

    foreach (AssetAssignment assignment in assignments)
    {
        DisplayAssignmentDetails(assignment);
    }

    if (assignments.Count == 0)
    {
        Console.WriteLine("This employee currently has no assigned assets.");
    }
}

async Task DisplayEmployeeAssignmentHistoryAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetAssignmentService service = new(db);

    int employeeId = GetValidId("employee");

    List<AssetAssignment> history =
        await service.GetHistoryForEmployeeAsync(employeeId);

    Console.WriteLine();
    Console.WriteLine($"===== EMPLOYEE ASSIGNMENT HISTORY: {employeeId} =====");
    Console.WriteLine($"Total assignments: {history.Count}");

    foreach (AssetAssignment assignment in history)
    {
        DisplayAssignmentDetails(assignment);
    }

    if (history.Count == 0)
    {
        Console.WriteLine("No assignment history was found.");
    }
}

// ============================================================
// 9. ASSET ASSIGNMENT OPERATIONS
// ============================================================

async Task AssignAssetAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetAssignmentService service = new(db);
    AssetService assetService = new(db);
    EmployeeService employeeService = new(db);

    int assetId = GetValidId("asset");
    int employeeId = GetValidId("employee");

    Asset? asset = await assetService.GetByIdAsync(assetId);
    Employee? employee =
        await employeeService.GetByIdAsync(employeeId);

    if (asset is null)
    {
        Console.WriteLine("Active asset not found.");
        return;
    }

    if (employee is null)
    {
        Console.WriteLine("Active employee not found.");
        return;
    }

    Console.WriteLine();
    Console.WriteLine($"Asset: {asset.Brand} {asset.Model}");
    Console.WriteLine($"Employee: {employee.FullName}");

    string? notes = GetOptionalNotes();

    AssetAssignment assignment =
        await service.AssignAsync(assetId, employeeId, notes);

    Console.WriteLine();
    Console.WriteLine("Asset assigned successfully.");
    Console.WriteLine($"Assignment ID: {assignment.AssetAssignmentId}");
    Console.WriteLine($"Asset ID: {assignment.AssetId}");
    Console.WriteLine($"Employee ID: {assignment.EmployeeId}");
    Console.WriteLine($"Assigned at: {assignment.AssignedAt:O}");
    Console.WriteLine("Assignment audit entry created.");
}

async Task ReturnAssetAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetAssignmentService service = new(db);

    int assetId = GetValidId("asset");

    AssetAssignment assignment =
        await service.ReturnAsync(assetId);

    Console.WriteLine();
    Console.WriteLine("Asset returned successfully.");
    Console.WriteLine($"Asset ID: {assignment.AssetId}");
    Console.WriteLine(
        $"Previous employee: {assignment.Employee.FullName}");
    Console.WriteLine($"Returned at: {assignment.ReturnedAt:O}");
    Console.WriteLine("Assignment history retained.");
    Console.WriteLine("Return audit entry created.");
}

async Task ReassignAssetAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetAssignmentService service = new(db);
    EmployeeService employeeService = new(db);

    int assetId = GetValidId("asset");
    int newEmployeeId = GetValidId("new employee");

    Employee? newEmployee =
        await employeeService.GetByIdAsync(newEmployeeId);

    if (newEmployee is null)
    {
        Console.WriteLine("Active employee not found.");
        return;
    }

    Console.WriteLine($"New employee: {newEmployee.FullName}");

    string? notes = GetOptionalNotes();

    AssetAssignment assignment =
        await service.ReassignAsync(
            assetId,
            newEmployeeId,
            notes);

    Console.WriteLine();
    Console.WriteLine("Asset reassigned successfully.");
    Console.WriteLine($"Assignment ID: {assignment.AssetAssignmentId}");
    Console.WriteLine($"Asset ID: {assignment.AssetId}");
    Console.WriteLine($"New employee: {assignment.Employee.FullName}");
    Console.WriteLine($"Assigned at: {assignment.AssignedAt:O}");
    Console.WriteLine("Previous assignment retained.");
    Console.WriteLine("Reassignment audit entry created.");
}

async Task DisplayAllCurrentAssignmentsAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetAssignmentService service = new(db);

    List<AssetAssignment> assignments =
        await service.GetAllCurrentAsync();

    Console.WriteLine();
    Console.WriteLine("===== CURRENT ASSET ASSIGNMENTS =====");
    Console.WriteLine($"Active assignments: {assignments.Count}");

    foreach (AssetAssignment assignment in assignments)
    {
        DisplayAssignmentDetails(assignment);
    }

    if (assignments.Count == 0)
    {
        Console.WriteLine("No assets are currently assigned.");
    }
}

async Task DisplayAssetAssignmentHistoryAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetAssignmentService service = new(db);

    int assetId = GetValidId("asset");

    List<AssetAssignment> history =
        await service.GetHistoryForAssetAsync(assetId);

    Console.WriteLine();
    Console.WriteLine($"===== ASSIGNMENT HISTORY FOR ASSET {assetId} =====");
    Console.WriteLine($"Total historical assignments: {history.Count}");

    foreach (AssetAssignment assignment in history)
    {
        DisplayAssignmentDetails(assignment);
    }

    if (history.Count == 0)
    {
        Console.WriteLine("No assignment history was found.");
    }
}

void DisplayAssignmentDetails(AssetAssignment assignment)
{
    Console.WriteLine("----------------------------------------");
    Console.WriteLine($"Assignment ID: {assignment.AssetAssignmentId}");
    Console.WriteLine($"Asset ID: {assignment.AssetId}");
    Console.WriteLine(
        $"Asset: {assignment.Asset?.Brand} {assignment.Asset?.Model}");
    Console.WriteLine($"Asset type: {assignment.Asset?.AssetType}");
    Console.WriteLine($"Employee ID: {assignment.EmployeeId}");
    Console.WriteLine($"Employee: {assignment.Employee?.FullName}");
    Console.WriteLine($"Department: {assignment.Employee?.Department}");
    Console.WriteLine($"Assigned at: {assignment.AssignedAt:yyyy-MM-dd HH:mm:ss} UTC");

    Console.WriteLine(
        $"Returned at: {assignment.ReturnedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "Currently assigned"}");

    Console.WriteLine($"Notes: {assignment.Notes ?? "None"}");
}

// ============================================================
// 10. MAINTENANCE MANAGEMENT
// ============================================================

async Task RecordMaintenanceAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    AssetService assetService = new(db);
    MaintenanceService maintenanceService = new(db);

    int assetId = GetValidId("asset");
    Asset? asset = await assetService.GetByIdAsync(assetId);

    if (asset is null)
    {
        Console.WriteLine("Active asset not found.");
        return;
    }

    Console.WriteLine();
    Console.WriteLine($"Asset: {asset.Brand} {asset.Model}");
    Console.WriteLine($"Asset type: {asset.AssetType}");
    Console.WriteLine($"Office: {asset.Office}");
    Console.WriteLine();

    DateOnly maintenanceDate =
        GetValidMaintenanceDate("maintenance date");

    DateOnly? nextMaintenanceDate =
        GetOptionalNextMaintenanceDate(maintenanceDate);

    string maintenanceType =
        GetValidText("maintenance type", 80);

    string maintenanceNotes =
        GetValidText("maintenance notes", 4000);

    decimal? cost = GetOptionalMaintenanceCost();
    string? performedBy = GetOptionalPerformedBy();

    MaintenanceRecord record = await maintenanceService.CreateAsync(
        assetId,
        maintenanceDate,
        nextMaintenanceDate,
        maintenanceType,
        maintenanceNotes,
        cost,
        performedBy);

    Console.WriteLine();
    Console.WriteLine("Maintenance record created successfully.");
    DisplayMaintenanceRecord(record);
}

async Task UpdateMaintenanceAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    MaintenanceService service = new(db);

    int maintenanceRecordId =
        GetValidId("maintenance record");

    MaintenanceRecord? existingRecord =
        await service.GetByIdAsync(maintenanceRecordId);

    if (existingRecord is null)
    {
        Console.WriteLine("Maintenance record not found.");
        return;
    }

    Console.WriteLine();
    Console.WriteLine("===== CURRENT MAINTENANCE RECORD =====");
    DisplayMaintenanceRecord(existingRecord);

    Console.WriteLine();
    Console.WriteLine("Enter the replacement maintenance information.");

    DateOnly maintenanceDate =
        GetValidMaintenanceDate("maintenance date");

    DateOnly? nextMaintenanceDate =
        GetOptionalNextMaintenanceDate(maintenanceDate);

    string maintenanceType =
        GetValidText("maintenance type", 80);

    string maintenanceNotes =
        GetValidText("maintenance notes", 4000);

    decimal? cost = GetOptionalMaintenanceCost();
    string? performedBy = GetOptionalPerformedBy();

    MaintenanceRecord updatedRecord =
        await service.UpdateAsync(
            maintenanceRecordId,
            maintenanceDate,
            nextMaintenanceDate,
            maintenanceType,
            maintenanceNotes,
            cost,
            performedBy);

    Console.WriteLine();
    Console.WriteLine("Maintenance record updated successfully.");
    DisplayMaintenanceRecord(updatedRecord);
}

async Task DisplayAssetMaintenanceHistoryAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    MaintenanceService service = new(db);

    int assetId = GetValidId("asset");

    List<MaintenanceRecord> history =
        await service.GetHistoryForAssetAsync(assetId);

    Console.WriteLine();
    Console.WriteLine($"===== MAINTENANCE HISTORY FOR ASSET {assetId} =====");
    Console.WriteLine($"Total maintenance records: {history.Count}");

    foreach (MaintenanceRecord record in history)
    {
        DisplayMaintenanceRecord(record);
    }

    if (history.Count == 0)
    {
        Console.WriteLine("No maintenance history was found for this asset.");
    }
}

async Task DisplayUpcomingMaintenanceAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    MaintenanceService service = new(db);
    DateOnly today = DateOnly.FromDateTime(DateTime.Today);
    int daysAhead = GetMaintenanceDaysAhead();

    List<MaintenanceRecord> records =
        await service.GetUpcomingOrOverdueAsync(today, daysAhead);

    DateOnly throughDate = today.AddDays(daysAhead);

    Console.WriteLine();
    Console.WriteLine("===== UPCOMING AND OVERDUE MAINTENANCE =====");
    Console.WriteLine($"Reference date: {today:yyyy-MM-dd}");
    Console.WriteLine($"Upcoming window: through {throughDate:yyyy-MM-dd}");
    Console.WriteLine($"Records found: {records.Count}");
    Console.WriteLine("Overdue records are included in this report.");

    foreach (MaintenanceRecord record in records)
    {
        DisplayMaintenanceRecord(record);
    }

    if (records.Count == 0)
    {
        Console.WriteLine(
            "No overdue or upcoming maintenance was found in this period.");
    }
}

void DisplayMaintenanceRecord(MaintenanceRecord record)
{
    DateOnly today = DateOnly.FromDateTime(DateTime.Today);

    string nextMaintenanceStatus = "Not scheduled";

    if (record.NextMaintenanceDate.HasValue)
    {
        DateOnly nextDate = record.NextMaintenanceDate.Value;

        if (nextDate < today)
        {
            nextMaintenanceStatus = "OVERDUE";
        }
        else if (nextDate == today)
        {
            nextMaintenanceStatus = "DUE TODAY";
        }
        else
        {
            nextMaintenanceStatus =
                $"Due in {nextDate.DayNumber - today.DayNumber} days";
        }
    }

    Console.WriteLine("----------------------------------------");
    Console.WriteLine(
        $"Maintenance record ID: {record.MaintenanceRecordId}");
    Console.WriteLine($"Asset ID: {record.AssetId}");
    Console.WriteLine(
        $"Asset: {record.Asset?.Brand} {record.Asset?.Model}");

    if (record.Asset is not null && !record.Asset.IsActive)
    {
        Console.WriteLine("Asset status: Archived");
    }

    Console.WriteLine(
        $"Maintenance date: {record.MaintenanceDate:yyyy-MM-dd}");
    Console.WriteLine(
        $"Next maintenance: {record.NextMaintenanceDate?.ToString("yyyy-MM-dd") ?? "Not scheduled"}");
    Console.WriteLine($"Next maintenance status: {nextMaintenanceStatus}");
    Console.WriteLine($"Maintenance type: {record.MaintenanceType}");
    Console.WriteLine($"Notes: {record.MaintenanceNotes}");
    Console.WriteLine(
        $"Cost: {record.Cost?.ToString("F2", CultureInfo.CurrentCulture) ?? "Not recorded"}");
    Console.WriteLine($"Performed by: {record.PerformedBy ?? "Not recorded"}");
    Console.WriteLine($"Created at: {record.CreatedAt:yyyy-MM-dd HH:mm:ss} UTC");
}

// ============================================================
// 11. DASHBOARD AND STATISTICS
// ============================================================

async Task DisplayDashboardAsync()
{
    await using ApplicationDbContext db =
        await CreateVerifiedDatabaseContextAsync();

    DashboardService service = new(db);

    DashboardStatistics statistics =
        await service.GetStatisticsAsync();

    Console.WriteLine();
    Console.WriteLine("============== COMPANY DASHBOARD ==============");
    Console.WriteLine($"Report date: {statistics.ReportDate:yyyy-MM-dd}");

    Console.WriteLine();
    Console.WriteLine("ASSET INVENTORY");
    Console.WriteLine($"Total number of assets: {statistics.TotalAssets}");
    Console.WriteLine($"Active assets: {statistics.ActiveAssets}");
    Console.WriteLine($"Archived assets: {statistics.ArchivedAssets}");

    Console.WriteLine();
    Console.WriteLine("EMPLOYEES");
    Console.WriteLine($"Total number of employees: {statistics.TotalEmployees}");
    Console.WriteLine($"Active employees: {statistics.ActiveEmployees}");

    Console.WriteLine();
    Console.WriteLine("ASSET VALUE");
    Console.WriteLine(
        "Total company asset value: " +
        $"{statistics.TotalCompanyAssetValueUsd.ToString("N2", CultureInfo.InvariantCulture)} USD");
    Console.WriteLine(
        "Value basis: recorded purchase prices of active assets.");

    Console.WriteLine();
    Console.WriteLine("ASSET LIFECYCLE");
    Console.WriteLine(
        "Assets close to expiration (within 6 months): " +
        statistics.AssetsCloseToExpiration);
    Console.WriteLine($"Already expired assets: {statistics.ExpiredAssets}");

    Console.WriteLine();
    Console.WriteLine("ASSET ASSIGNMENTS");
    Console.WriteLine(
        "Assets currently assigned to employees: " +
        statistics.AssetsAssignedToEmployees);

    Console.WriteLine();
    Console.WriteLine("MOST COMMON ASSET TYPE");

    if (statistics.MostCommonAssetTypes.Count == 0)
    {
        Console.WriteLine("No active assets are registered.");
    }
    else
    {
        foreach (string assetType in statistics.MostCommonAssetTypes)
        {
            Console.WriteLine(
                $"{assetType}: {statistics.MostCommonAssetTypeCount} assets");
        }
    }

    Console.WriteLine();
    Console.WriteLine("ASSET TYPE BREAKDOWN");

    if (statistics.AssetTypeBreakdown.Count == 0)
    {
        Console.WriteLine("No asset types to display.");
    }
    else
    {
        foreach (AssetTypeStatistic item in statistics.AssetTypeBreakdown)
        {
            Console.WriteLine($"{item.AssetType}: {item.AssetCount}");
        }
    }

    Console.WriteLine();
    Console.WriteLine("================================================");
}

// ============================================================
// 12. OFFICE AND CURRENCY LOOKUP
// ============================================================

async Task<List<Office>> GetAvailableOfficesAsync(
    ApplicationDbContext db)
{
    List<Office> offices = await db.Offices
        .Include(office => office.Currency)
        .Where(office => office.IsActive)
        .OrderBy(office => office.OfficeName)
        .ToListAsync();

    if (!eurRateAvailable)
    {
        offices = offices
            .Where(office => office.Currency.Code != "EUR")
            .ToList();
    }

    return offices;
}

Office SelectOffice(List<Office> offices)
{
    if (offices.Count == 0)
    {
        throw new InvalidOperationException(
            "No active offices are available.");
    }

    Console.WriteLine();
    Console.WriteLine("Available offices:");

    for (int i = 0; i < offices.Count; i++)
    {
        Console.WriteLine(
            $"{i + 1}. {offices[i].OfficeName} ({offices[i].Currency.Code})");
    }

    while (true)
    {
        Console.Write("Select office number: ");

        string input = Console.ReadLine() ?? "";

        if (int.TryParse(input, out int selection) &&
            selection >= 1 &&
            selection <= offices.Count)
        {
            return offices[selection - 1];
        }

        Console.WriteLine("Invalid office selection.");
    }
}

// ============================================================
// 13. INPUT VALIDATION
// ============================================================

string GetValidChoice(
    string prompt,
    IReadOnlyCollection<string> allowedChoices)
{
    while (true)
    {
        Console.Write(prompt);

        string input = Console.ReadLine() ?? "";

        if (allowedChoices.Contains(input))
        {
            return input;
        }

        Console.WriteLine("Invalid selection.");
    }
}

string GetValidText(string fieldName, int maximumLength)
{
    while (true)
    {
        Console.Write($"Enter {fieldName}: ");

        string value = Console.ReadLine()?.Trim() ?? "";

        if (!string.IsNullOrWhiteSpace(value) &&
            value.Length <= maximumLength)
        {
            return value;
        }

        Console.WriteLine(
            $"{fieldName} must contain between 1 and {maximumLength} characters.");
    }
}

string GetValidEmail()
{
    while (true)
    {
        Console.Write("Enter employee email: ");

        string email = Console.ReadLine()?.Trim() ?? "";

        if (email.Length <= 254 &&
            new EmailAddressAttribute().IsValid(email))
        {
            return email;
        }

        Console.WriteLine("Enter a valid email address.");
    }
}

string GetOptionalNotes()
{
    Console.Write("Enter optional notes (press Enter to skip): ");

    string notes = Console.ReadLine()?.Trim() ?? "";

    if (notes.Length > 1000)
    {
        throw new ArgumentException(
            "Notes cannot exceed 1000 characters.");
    }

    return notes;
}

DateTime GetValidPurchaseDate()
{
    while (true)
    {
        Console.Write("Enter purchase date (YYYY-MM-DD): ");

        string input = Console.ReadLine() ?? "";

        if (DateTime.TryParseExact(
                input,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime date) &&
            date.Date <= DateTime.Today)
        {
            return date;
        }

        Console.WriteLine(
            "Enter a valid date that is not in the future.");
    }
}

decimal GetValidPrice()
{
    while (true)
    {
        Console.Write("Enter purchase price in USD: ");

        string input = Console.ReadLine() ?? "";

        bool parsed =
            decimal.TryParse(
                input,
                NumberStyles.Number,
                CultureInfo.CurrentCulture,
                out decimal price) ||

            decimal.TryParse(
                input,
                NumberStyles.AllowLeadingSign |
                NumberStyles.AllowDecimalPoint |
                NumberStyles.AllowLeadingWhite |
                NumberStyles.AllowTrailingWhite,
                CultureInfo.InvariantCulture,
                out price);

        if (parsed && price >= 0)
        {
            return price;
        }

        Console.WriteLine(
            "Enter a valid non-negative purchase price.");
    }
}

int GetValidId(string entityName)
{
    while (true)
    {
        Console.Write($"Enter {entityName} ID: ");

        string input = Console.ReadLine() ?? "";

        if (int.TryParse(input, out int id) && id > 0)
        {
            return id;
        }

        Console.WriteLine(
            $"{entityName} ID must be a positive integer.");
    }
}

string GetValidSerialNumber()
{
    while (true)
    {
        Console.Write("Enter serial number: ");

        string serial = Console.ReadLine()?.Trim() ?? "";

        if (!string.IsNullOrWhiteSpace(serial) &&
            serial.Length <= 100)
        {
            return serial;
        }

        Console.WriteLine(
            "Serial number must contain between 1 and 100 characters.");
    }
}

DateOnly? GetOptionalWarrantyDate(DateTime purchaseDate)
{
    while (true)
    {
        Console.Write(
            "Enter warranty expiration (YYYY-MM-DD), or press Enter to skip: ");

        string input = Console.ReadLine()?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        if (DateOnly.TryParseExact(
                input,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly warrantyDate) &&
            warrantyDate >= DateOnly.FromDateTime(purchaseDate))
        {
            return warrantyDate;
        }

        Console.WriteLine(
            "Enter a valid warranty date on or after the purchase date.");
    }
}

DateOnly GetValidMaintenanceDate(string fieldName)
{
    while (true)
    {
        Console.Write($"Enter {fieldName} (YYYY-MM-DD): ");

        string input = Console.ReadLine() ?? "";

        if (DateOnly.TryParseExact(
                input,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly date) &&
            date <= DateOnly.FromDateTime(DateTime.Today))
        {
            return date;
        }

        Console.WriteLine(
            "Enter a valid date that is not in the future.");
    }
}

DateOnly? GetOptionalNextMaintenanceDate(DateOnly maintenanceDate)
{
    while (true)
    {
        Console.Write(
            "Enter next maintenance date (YYYY-MM-DD), or press Enter to skip: ");

        string input = Console.ReadLine()?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        if (DateOnly.TryParseExact(
                input,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly nextDate) &&
            nextDate >= maintenanceDate)
        {
            return nextDate;
        }

        Console.WriteLine(
            "Next maintenance date must be valid and on or after the maintenance date.");
    }
}

decimal? GetOptionalMaintenanceCost()
{
    while (true)
    {
        Console.Write("Enter maintenance cost, or press Enter to skip: ");

        string input = Console.ReadLine()?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        bool parsed =
            decimal.TryParse(
                input,
                NumberStyles.Number,
                CultureInfo.CurrentCulture,
                out decimal cost) ||
            decimal.TryParse(
                input,
                NumberStyles.AllowLeadingSign |
                NumberStyles.AllowDecimalPoint |
                NumberStyles.AllowLeadingWhite |
                NumberStyles.AllowTrailingWhite,
                CultureInfo.InvariantCulture,
                out cost);

        if (parsed &&
            cost >= 0 &&
            cost <= 9999999999999999.99m &&
            decimal.Round(cost, 2) == cost)
        {
            return cost;
        }

        Console.WriteLine(
            "Enter a non-negative cost with no more than two decimal places.");
    }
}

string? GetOptionalPerformedBy()
{
    Console.Write("Enter who performed the maintenance, or press Enter to skip: ");

    string value = Console.ReadLine()?.Trim() ?? "";

    if (value.Length > 160)
    {
        throw new ArgumentException(
            "Performed-by value cannot exceed 160 characters.");
    }

    return string.IsNullOrWhiteSpace(value) ? null : value;
}

int GetMaintenanceDaysAhead()
{
    const int defaultDays = 30;
    const int maximumDays = 3650;

    while (true)
    {
        Console.Write(
            $"Include maintenance due within how many days? (0-{maximumDays}, Enter = {defaultDays}): ");

        string input = Console.ReadLine()?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(input))
        {
            return defaultDays;
        }

        if (int.TryParse(input, out int days) &&
            days >= 0 &&
            days <= maximumDays)
        {
            return days;
        }

        Console.WriteLine(
            $"Enter a whole number between 0 and {maximumDays}.");
    }
}

string GetOutputFilePath(string format)
{
    Console.Write($"Enter the destination path for the {format} export: ");

    string input = Console.ReadLine() ?? "";

    if (string.IsNullOrWhiteSpace(input))
    {
        throw new ArgumentException("Output file path cannot be empty.");
    }

    string path = Path.GetFullPath(input);
    string? directory = Path.GetDirectoryName(path);

    if (string.IsNullOrWhiteSpace(directory))
    {
        throw new ArgumentException("Invalid output file directory.");
    }

    Directory.CreateDirectory(directory);

    return path;
}