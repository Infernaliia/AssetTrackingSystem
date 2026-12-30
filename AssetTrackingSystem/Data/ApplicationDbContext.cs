
using AssetTrackingSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace AssetTrackingSystem.Data;

public sealed class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<Computer> Computers => Set<Computer>();
    public DbSet<MobilePhone> MobilePhones => Set<MobilePhone>();
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<Office> Offices => Set<Office>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<AssetAssignment> AssetAssignments => Set<AssetAssignment>();
    public DbSet<MaintenanceRecord> MaintenanceRecords => Set<MaintenanceRecord>();
    public DbSet<AssetAuditLog> AssetAuditLogs => Set<AssetAuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureCurrency(modelBuilder);
        ConfigureOffice(modelBuilder);
        ConfigureExchangeRate(modelBuilder);
        ConfigureAssets(modelBuilder);
        ConfigureEmployee(modelBuilder);
        ConfigureAssignments(modelBuilder);
        ConfigureMaintenance(modelBuilder);
        ConfigureAuditLog(modelBuilder);
    }

    private static void ConfigureCurrency(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Currency>();

        entity.ToTable("Currencies", table =>
            table.HasCheckConstraint(
                "CK_Currencies_Code_Length",
                "char_length(\"Code\") = 3"));

        entity.HasKey(x => x.CurrencyId);

        entity.Property(x => x.Code)
            .HasMaxLength(3)
            .IsRequired();

        entity.Property(x => x.Name)
            .HasMaxLength(80)
            .IsRequired();

        entity.Property(x => x.Symbol)
            .HasMaxLength(8)
            .IsRequired();

        entity.HasAlternateKey(x => x.Code);

        entity.HasData(
            new Currency
            {
                CurrencyId = 1,
                Code = "USD",
                Name = "US Dollar",
                Symbol = "$",
                IsActive = true
            },
            new Currency
            {
                CurrencyId = 2,
                Code = "SEK",
                Name = "Swedish Krona",
                Symbol = "kr",
                IsActive = true
            },
            new Currency
            {
                CurrencyId = 3,
                Code = "EUR",
                Name = "Euro",
                Symbol = "€",
                IsActive = true
            },
            new Currency
            {
                CurrencyId = 4,
                Code = "TRY",
                Name = "Turkish Lira",
                Symbol = "₺",
                IsActive = true
            });
    }

    private static void ConfigureOffice(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Office>();

        entity.ToTable("Offices");

        entity.HasKey(x => x.OfficeId);

        entity.Property(x => x.OfficeName)
            .HasMaxLength(100)
            .IsRequired();

        entity.Property(x => x.Country)
            .HasMaxLength(100)
            .IsRequired();

        entity.Property(x => x.AddressLine1).HasMaxLength(160);
        entity.Property(x => x.AddressLine2).HasMaxLength(160);
        entity.Property(x => x.City).HasMaxLength(100);
        entity.Property(x => x.PostalCode).HasMaxLength(24);
        entity.Property(x => x.Phone).HasMaxLength(40);
        entity.Property(x => x.Email).HasMaxLength(254);

        entity.HasAlternateKey(x => x.OfficeName);

        entity.HasOne(x => x.Currency)
            .WithMany(x => x.Offices)
            .HasForeignKey(x => x.CurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasData(
            new Office
            {
                OfficeId = 1,
                OfficeName = "Sweden",
                Country = "Sweden",
                CurrencyId = 2,
                IsActive = true
            },
            new Office
            {
                OfficeId = 2,
                OfficeName = "USA",
                Country = "United States",
                CurrencyId = 1,
                IsActive = true
            },
            new Office
            {
                OfficeId = 3,
                OfficeName = "Germany",
                Country = "Germany",
                CurrencyId = 3,
                IsActive = true
            },
            new Office
            {
                OfficeId = 4,
                OfficeName = "Turkey",
                Country = "Turkey",
                CurrencyId = 4,
                IsActive = true
            });
    }

    private static void ConfigureExchangeRate(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ExchangeRate>();

        entity.ToTable("ExchangeRates", table =>
        {
            table.HasCheckConstraint(
                "CK_ExchangeRates_Rate_Positive",
                "\"Rate\" > 0");

            table.HasCheckConstraint(
                "CK_ExchangeRates_Different_Currencies",
                "\"BaseCurrencyId\" <> \"TargetCurrencyId\"");
        });

        entity.HasKey(x => x.ExchangeRateId);

        entity.Property(x => x.Rate)
            .HasPrecision(18, 8);

        entity.Property(x => x.EffectiveDate)
            .HasColumnType("date");

        entity.Property(x => x.RetrievedAt)
            .HasColumnType("timestamp with time zone");

        entity.Property(x => x.Source)
            .HasMaxLength(120)
            .IsRequired();

        entity.HasIndex(x => new
        {
            x.BaseCurrencyId,
            x.TargetCurrencyId,
            x.EffectiveDate
        })
            .IsUnique();

        entity.HasOne(x => x.BaseCurrency)
            .WithMany(x => x.BaseExchangeRates)
            .HasForeignKey(x => x.BaseCurrencyId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ExchangeRates_BaseCurrency");

        entity.HasOne(x => x.TargetCurrency)
            .WithMany(x => x.TargetExchangeRates)
            .HasForeignKey(x => x.TargetCurrencyId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ExchangeRates_TargetCurrency");
    }

    private static void ConfigureAssets(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Asset>();

        entity.ToTable("Assets", table =>
        {
            table.HasCheckConstraint(
                "CK_Assets_PriceUSD_NonNegative",
                "\"PurchasePriceUSD\" >= 0");

            table.HasCheckConstraint(
                "CK_Assets_PriceLocal_NonNegative",
                "\"PurchasePriceLocal\" >= 0");
        });

        entity.HasKey(x => x.AssetId);

        entity.Property(x => x.AssetId)
            .ValueGeneratedOnAdd();

        entity.Property(x => x.AssetType)
            .HasMaxLength(32)
            .IsRequired();

        entity.Property(x => x.AssetCategory)
            .HasMaxLength(64)
            .IsRequired();

        entity.Property(x => x.Brand)
            .HasMaxLength(100)
            .IsRequired();

        entity.Property(x => x.Model)
            .HasMaxLength(120)
            .IsRequired();

        entity.Property(x => x.PurchaseDate)
            .HasColumnType("date");

        entity.Property(x => x.PriceUSD)
            .HasPrecision(18, 2)
            .HasColumnName("PurchasePriceUSD");

        entity.Property(x => x.PriceLocal)
            .HasPrecision(18, 4)
            .HasColumnName("PurchasePriceLocal");

        entity.Property(x => x.Office)
            .HasMaxLength(100)
            .IsRequired();

        entity.Property(x => x.SerialNumber)
            .HasMaxLength(100);

        entity.Property(x => x.WarrantyExpirationDate)
            .HasColumnType("date");

        // Existing records become active when this migration is applied.
        entity.Property(x => x.IsActive)
            .HasDefaultValue(true)
            .IsRequired();

        // Normal application queries only return active assets.
        // Historical queries can explicitly use IgnoreQueryFilters().
        entity.HasQueryFilter(x => x.IsActive);

        entity.HasIndex(x => x.Office);
        entity.HasIndex(x => x.PurchaseDate);
        entity.HasIndex(x => x.AssetType);

        entity.HasIndex(x => x.SerialNumber)
            .IsUnique()
            .HasFilter(
                "\"SerialNumber\" IS NOT NULL AND \"SerialNumber\" <> ''");

        entity.HasOne<Office>()
            .WithMany(x => x.Assets)
            .HasForeignKey(x => x.Office)
            .HasPrincipalKey(x => x.OfficeName)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(x => x.PurchaseCurrency)
            .WithMany()
            .HasForeignKey(x => x.PurchaseCurrencyId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(x => x.AppliedExchangeRate)
            .WithMany(x => x.AssetsUsingRate)
            .HasForeignKey(x => x.ExchangeRateId)
            .OnDelete(DeleteBehavior.SetNull);

        // Keep the storage discriminator separate from AssetType.
        entity.HasDiscriminator<string>("AssetDiscriminator")
            .HasValue<Computer>("Computer")
            .HasValue<MobilePhone>("MobilePhone");
    }

    private static void ConfigureEmployee(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Employee>();

        entity.ToTable("Employees");

        entity.HasKey(x => x.EmployeeId);

        entity.Property(x => x.FullName)
            .HasMaxLength(160)
            .IsRequired();

        entity.Property(x => x.Department)
            .HasMaxLength(120)
            .IsRequired();

        entity.Property(x => x.Email)
            .HasMaxLength(254)
            .IsRequired();

        entity.HasIndex(x => x.Email)
            .IsUnique();
    }

    private static void ConfigureAssignments(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<AssetAssignment>();

        entity.ToTable("AssetAssignments", table =>
            table.HasCheckConstraint(
                "CK_AssetAssignments_ReturnedAfterAssigned",
                "\"ReturnedAt\" IS NULL OR \"ReturnedAt\" >= \"AssignedAt\""));

        entity.HasKey(x => x.AssetAssignmentId);

        entity.Property(x => x.AssignedAt)
            .HasColumnType("timestamp with time zone");

        entity.Property(x => x.ReturnedAt)
            .HasColumnType("timestamp with time zone");

        entity.Property(x => x.Notes)
            .HasMaxLength(1000);

        entity.HasIndex(x => x.EmployeeId);

        entity.HasIndex(x => x.AssetId)
            .IsUnique()
            .HasFilter("\"ReturnedAt\" IS NULL");

        entity.HasOne(x => x.Asset)
            .WithMany(x => x.Assignments)
            .HasForeignKey(x => x.AssetId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(x => x.Employee)
            .WithMany(x => x.AssetAssignments)
            .HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureMaintenance(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<MaintenanceRecord>();

        entity.ToTable("MaintenanceRecords", table =>
        {
            table.HasCheckConstraint(
                "CK_MaintenanceRecords_NextDate_NotBeforeMaintenanceDate",
                "\"NextMaintenanceDate\" IS NULL OR \"NextMaintenanceDate\" >= \"MaintenanceDate\"");

            table.HasCheckConstraint(
                "CK_MaintenanceRecords_Cost_NonNegative",
                "\"Cost\" IS NULL OR \"Cost\" >= 0");
        });

        entity.HasKey(x => x.MaintenanceRecordId);

        entity.Property(x => x.MaintenanceDate)
            .HasColumnType("date");

        entity.Property(x => x.NextMaintenanceDate)
            .HasColumnType("date");

        entity.Property(x => x.MaintenanceType)
            .HasMaxLength(80)
            .IsRequired();

        entity.Property(x => x.MaintenanceNotes)
            .HasMaxLength(4000)
            .IsRequired();

        entity.Property(x => x.Cost)
            .HasPrecision(18, 2);

        entity.Property(x => x.PerformedBy)
            .HasMaxLength(160);

        entity.Property(x => x.CreatedAt)
            .HasColumnType("timestamp with time zone");

        entity.HasIndex(x => new
        {
            x.AssetId,
            x.MaintenanceDate
        });

        entity.HasOne(x => x.Asset)
            .WithMany(x => x.MaintenanceRecords)
            .HasForeignKey(x => x.AssetId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureAuditLog(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<AssetAuditLog>();

        entity.ToTable("AssetAuditLogs");

        entity.HasKey(x => x.AssetAuditLogId);

        entity.Property(x => x.Action)
            .HasMaxLength(40)
            .IsRequired();

        entity.Property(x => x.ChangedAt)
            .HasColumnType("timestamp with time zone");

        entity.Property(x => x.ChangedBy)
            .HasMaxLength(160)
            .IsRequired();

        entity.Property(x => x.OldValuesJson)
            .HasColumnType("jsonb");

        entity.Property(x => x.NewValuesJson)
            .HasColumnType("jsonb");

        entity.HasIndex(x => new
        {
            x.AssetId,
            x.ChangedAt
        });

        entity.HasOne(x => x.Asset)
            .WithMany(x => x.AuditEntries)
            .HasForeignKey(x => x.AssetId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
