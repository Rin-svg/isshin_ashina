using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure.Persistence;

public sealed class DatabaseInitializer(IsshinDbContext context, IAuditIntegrityKey auditIntegrityKey)
{
    private static readonly (string Registration, int Capacity)[] SampleBuses =
    [
        ("AA-101-AA", 50),
        ("AA-102-AA", 48),
        ("AA-103-AA", 44),
        ("AA-104-AA", 40),
        ("AA-105-AA", 36)
    ];

    private static readonly (string Name, decimal Fare, TicketCategory Category, int BaggageKg)[] SampleClasses =
    [
        ("Simple", 5000m, TicketCategory.Standard, 0),
        ("Confort", 8500m, TicketCategory.Standard, 20),
        ("VIP", 12000m, TicketCategory.Vip, 30),
        ("Enfant", 2500m, TicketCategory.Child, 0),
        ("Simple sans bagage", 4500m, TicketCategory.Standard, 0),
        ("Simple avec bagage", 6000m, TicketCategory.Standard, 20)
    ];

    private static readonly (string Origin, string Destination, int DurationMinutes)[] SampleRoutes =
    [
        ("Abidjan", "Yamoussoukro", 180),
        ("Abidjan", "Bouaké", 360),
        ("Abidjan", "Daloa", 360),
        ("Yamoussoukro", "Bouaké", 180),
        ("Bouaké", "Korhogo", 240),
        ("Abidjan", "San-Pédro", 420)
    ];

    public async Task InitializeAsync(
        CancellationToken cancellationToken = default,
        bool applyMigrations = true)
    {
        if (applyMigrations)
        {
            await context.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await context.Database.EnsureCreatedAsync(cancellationToken);
        }

        await EnsureMariaDbTransactionalTablesAsync(cancellationToken);
        await EnsureRefundTableAsync(cancellationToken);
        await EnsureRefundTransactionTableAsync(cancellationToken);
        await EnsurePaymentTableAsync(cancellationToken);
        await EnsureWaitlistTableAsync(cancellationToken);
        await EnsureDailyAiReportsTableAsync(cancellationToken);
        await EnsureUserEmailColumnAsync(cancellationToken);
        await EnsureDailyAiReportEmailColumnAsync(cancellationToken);
        await EnsureAuditLogTimestampTicksColumnAsync(cancellationToken);
        await EnsureReservationOperationalColumnsAsync(cancellationToken);
        await EnsureTravelClassPromotionColumnsAsync(cancellationToken);
        await InitializeAuditIntegrityAsync(cancellationToken);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await ProtectLegacyPassengerNamesAsync(cancellationToken);
        var isUnconfiguredDemoDatabase =
            !await context.Users.AnyAsync(cancellationToken)
            && !await context.Reservations.AnyAsync(cancellationToken);

        if (!await context.Buses.AnyAsync(cancellationToken))
        {
            context.Buses.AddRange(SampleBuses.Select(bus => new Bus(bus.Registration, bus.Capacity)));
        }

        if (!await context.TravelClasses.AnyAsync(cancellationToken))
        {
            context.TravelClasses.AddRange(SampleClasses.Select(travelClass =>
                new TravelClass(
                    travelClass.Name,
                    travelClass.Fare,
                    travelClass.Category,
                    travelClass.BaggageKg)));
        }

        if (!await context.Routes.AnyAsync(cancellationToken))
        {
            context.Routes.AddRange(SampleRoutes.Select(route =>
                new Route(route.Origin, route.Destination, route.DurationMinutes)));
        }

        await context.SaveChangesAsync(cancellationToken);
        var existingTravelClassNames = await context.TravelClasses
            .Select(travelClass => travelClass.Name)
            .ToListAsync(cancellationToken);
        var missingTicketOptions = SampleClasses
            .Where(ticketClass => !existingTravelClassNames.Contains(
                ticketClass.Name,
                StringComparer.OrdinalIgnoreCase))
            .Select(ticketClass => new TravelClass(
                ticketClass.Name,
                ticketClass.Fare,
                ticketClass.Category,
                ticketClass.BaggageKg))
            .ToArray();
        if (missingTicketOptions.Length > 0)
        {
            context.TravelClasses.AddRange(missingTicketOptions);
            await context.SaveChangesAsync(cancellationToken);
        }

        if (!await context.Departures.AnyAsync(cancellationToken))
        {
            var buses = await context.Buses.OrderBy(bus => bus.Registration).ToListAsync(cancellationToken);
            var routes = await context.Routes.OrderBy(route => route.Origin).ThenBy(route => route.Destination)
                .ToListAsync(cancellationToken);
            var firstDepartureDay = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(1), TimeSpan.Zero);

            for (var day = 0; day < 7; day++)
            {
                for (var busIndex = 0; busIndex < buses.Count; busIndex++)
                {
                    var route = routes[busIndex % routes.Count];
                    var departureAt = firstDepartureDay.AddDays(day).AddHours(6 + busIndex);
                    var arrivalAt = departureAt.AddMinutes(route.DurationMinutes);
                    context.Departures.Add(new Departure(route.Id, buses[busIndex].Id, departureAt, arrivalAt));
                }
            }

            await context.SaveChangesAsync(cancellationToken);
        }

        if (isUnconfiguredDemoDatabase)
        {
            await SeedHistoricalDashboardDataAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private async Task EnsureDailyAiReportsTableAsync(CancellationToken cancellationToken)
    {
        if (context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS `DailyAiReports` (
                    `ReportDate` date NOT NULL,
                    `GeneratedAtUtc` datetime(6) NOT NULL,
                    `Content` varchar(4000) NOT NULL,
                    `EmailSentAtUtc` datetime(6) NULL,
                    CONSTRAINT `PK_DailyAiReports` PRIMARY KEY (`ReportDate`)
                ) ENGINE=InnoDB;
                """,
                cancellationToken);
            return;
        }

        if (context.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS "DailyAiReports" (
                    "ReportDate" TEXT NOT NULL CONSTRAINT "PK_DailyAiReports" PRIMARY KEY,
                    "GeneratedAtUtc" TEXT NOT NULL,
                    "Content" TEXT NOT NULL,
                    "EmailSentAtUtc" TEXT NULL
                );
                """,
                cancellationToken);
            return;
        }

        throw new InvalidOperationException("Le fournisseur ne prend pas en charge les rapports IA quotidiens.");
    }

    private Task EnsureUserEmailColumnAsync(CancellationToken cancellationToken) =>
        EnsureColumnAsync("Users", "Email", cancellationToken);

    private Task EnsureDailyAiReportEmailColumnAsync(CancellationToken cancellationToken) =>
        EnsureColumnAsync(
            "DailyAiReports",
            "EmailSentAtUtc",
            cancellationToken);

    private Task EnsureAuditLogTimestampTicksColumnAsync(CancellationToken cancellationToken) =>
        EnsureColumnAsync(
            "AuditLogEntries",
            "OccurredAtUtcTicks",
            cancellationToken);

    private async Task EnsureColumnAsync(
        string tableName,
        string columnName,
        CancellationToken cancellationToken)
    {
        var provider = context.Database.ProviderName;
        if (provider?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true)
        {
            var connection = context.Database.GetDbConnection();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT COUNT(*)
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = @tableName
                  AND COLUMN_NAME = @columnName;
                """;
            var tableParameter = command.CreateParameter();
            tableParameter.ParameterName = "@tableName";
            tableParameter.Value = tableName;
            command.Parameters.Add(tableParameter);
            var columnParameter = command.CreateParameter();
            columnParameter.ParameterName = "@columnName";
            columnParameter.Value = columnName;
            command.Parameters.Add(columnParameter);
            if (connection.State != System.Data.ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            var exists = Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken),
                System.Globalization.CultureInfo.InvariantCulture) > 0;
            if (!exists)
            {
                var alterStatement = (tableName, columnName) switch
                {
                    ("Users", "Email") => "ALTER TABLE `Users` ADD COLUMN `Email` varchar(254) NULL;",
                    ("DailyAiReports", "EmailSentAtUtc") =>
                        "ALTER TABLE `DailyAiReports` ADD COLUMN `EmailSentAtUtc` datetime(6) NULL;",
                    ("AuditLogEntries", "OccurredAtUtcTicks") =>
                        "ALTER TABLE `AuditLogEntries` ADD COLUMN `OccurredAtUtcTicks` bigint NULL;",
                    _ => throw new InvalidOperationException("Colonne de base de données non autorisée.")
                };
                await context.Database.ExecuteSqlRawAsync(alterStatement, cancellationToken);
            }

            return;
        }

        if (provider?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        {
            var connection = context.Database.GetDbConnection();
            await using var command = connection.CreateCommand();
            command.CommandText = tableName switch
            {
                "Users" => "PRAGMA table_info(\"Users\");",
                "DailyAiReports" => "PRAGMA table_info(\"DailyAiReports\");",
                "AuditLogEntries" => "PRAGMA table_info(\"AuditLogEntries\");",
                _ => throw new InvalidOperationException("Table de base de données non autorisée.")
            };
            if (connection.State != System.Data.ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            var exists = false;
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    exists |= string.Equals(reader.GetString(1), columnName, StringComparison.Ordinal);
                }
            }

            if (!exists)
            {
                var alterStatement = (tableName, columnName) switch
                {
                    ("Users", "Email") => "ALTER TABLE \"Users\" ADD COLUMN \"Email\" TEXT NULL;",
                    ("DailyAiReports", "EmailSentAtUtc") =>
                        "ALTER TABLE \"DailyAiReports\" ADD COLUMN \"EmailSentAtUtc\" TEXT NULL;",
                    ("AuditLogEntries", "OccurredAtUtcTicks") =>
                        "ALTER TABLE \"AuditLogEntries\" ADD COLUMN \"OccurredAtUtcTicks\" INTEGER NULL;",
                    _ => throw new InvalidOperationException("Colonne de base de données non autorisée.")
                };
                await context.Database.ExecuteSqlRawAsync(alterStatement, cancellationToken);
            }

            return;
        }

        throw new InvalidOperationException("Le fournisseur ne prend pas en charge l'évolution du schéma.");
    }

    private async Task EnsureMariaDbTransactionalTablesAsync(CancellationToken cancellationToken)
    {
        if (context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) != true)
        {
            return;
        }

        foreach (var tableName in new[] { "Departures", "Reservations" })
        {
            var connection = context.Database.GetDbConnection();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT ENGINE
                FROM INFORMATION_SCHEMA.TABLES
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = @tableName;
                """;
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@tableName";
            parameter.Value = tableName;
            command.Parameters.Add(parameter);
            if (connection.State != System.Data.ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            var engine = Convert.ToString(
                await command.ExecuteScalarAsync(cancellationToken),
                System.Globalization.CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(engine))
            {
                throw new InvalidOperationException($"La table MariaDB {tableName} est introuvable.");
            }

            if (!string.Equals(engine, "InnoDB", StringComparison.OrdinalIgnoreCase))
            {
                var alterStatement = tableName switch
                {
                    "Departures" => "ALTER TABLE `Departures` ENGINE=InnoDB;",
                    "Reservations" => "ALTER TABLE `Reservations` ENGINE=InnoDB;",
                    _ => throw new InvalidOperationException("Table MariaDB non autorisée.")
                };
                await context.Database.ExecuteSqlRawAsync(alterStatement, cancellationToken);
            }
        }
    }

    private async Task EnsureRefundTableAsync(CancellationToken cancellationToken)
    {
        if (context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS `ReservationRefunds` (
                    `ReservationId` char(36) NOT NULL,
                    `Amount` decimal(12,2) NOT NULL,
                    `ProcessedAtUtc` datetime(6) NOT NULL,
                    CONSTRAINT `PK_ReservationRefunds` PRIMARY KEY (`ReservationId`),
                    CONSTRAINT `CK_ReservationRefund_Amount` CHECK (`Amount` > 0)
                ) ENGINE=InnoDB;
                """,
                cancellationToken);
            return;
        }

        if (context.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS "ReservationRefunds" (
                    "ReservationId" TEXT NOT NULL CONSTRAINT "PK_ReservationRefunds" PRIMARY KEY,
                    "Amount" TEXT NOT NULL,
                    "ProcessedAtUtc" TEXT NOT NULL,
                    CONSTRAINT "CK_ReservationRefund_Amount" CHECK ("Amount" > 0)
                );
                """,
                cancellationToken);
            return;
        }

        throw new InvalidOperationException("Le fournisseur de base de données ne prend pas en charge les remboursements.");
    }

    private async Task EnsureWaitlistTableAsync(CancellationToken cancellationToken)
    {
        if (context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS `DepartureWaitlistEntries` (
                    `Id` char(36) NOT NULL,
                    `DepartureId` char(36) NOT NULL,
                    `PassengerName` varchar(2048) NOT NULL,
                    `CreatedAtUtc` datetime(6) NOT NULL,
                    `TravelClassName` varchar(40) NOT NULL,
                    `FareAmount` decimal(12,2) NOT NULL,
                    `TicketCategory` int NOT NULL,
                    `IncludedBaggageKg` int NOT NULL,
                    `PromotedReservationId` char(36) NULL,
                    `PromotedAtUtc` datetime(6) NULL,
                    CONSTRAINT `PK_DepartureWaitlistEntries` PRIMARY KEY (`Id`),
                    CONSTRAINT `FK_DepartureWaitlistEntries_Departures_DepartureId`
                        FOREIGN KEY (`DepartureId`) REFERENCES `Departures` (`Id`) ON DELETE RESTRICT,
                    INDEX `IX_Waitlist_Departure_Created_Promoted`
                        (`DepartureId`, `CreatedAtUtc`, `PromotedAtUtc`)
                ) ENGINE=InnoDB;
                """,
                cancellationToken);
            return;
        }

        if (context.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS "DepartureWaitlistEntries" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_DepartureWaitlistEntries" PRIMARY KEY,
                    "DepartureId" TEXT NOT NULL,
                    "PassengerName" TEXT NOT NULL,
                    "CreatedAtUtc" TEXT NOT NULL,
                    "TravelClassName" TEXT NOT NULL,
                    "FareAmount" TEXT NOT NULL,
                    "TicketCategory" INTEGER NOT NULL,
                    "IncludedBaggageKg" INTEGER NOT NULL,
                    "PromotedReservationId" TEXT NULL,
                    "PromotedAtUtc" TEXT NULL,
                    CONSTRAINT "FK_DepartureWaitlistEntries_Departures_DepartureId"
                        FOREIGN KEY ("DepartureId") REFERENCES "Departures" ("Id") ON DELETE RESTRICT
                );
                CREATE INDEX IF NOT EXISTS "IX_Waitlist_Departure_Created_Promoted"
                    ON "DepartureWaitlistEntries" ("DepartureId", "CreatedAtUtc", "PromotedAtUtc");
                """,
                cancellationToken);
            return;
        }

        throw new InvalidOperationException("Le fournisseur de base de données ne prend pas en charge la liste d'attente.");
    }

    private async Task EnsurePaymentTableAsync(CancellationToken cancellationToken)
    {
        if (context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS `ReservationPayments` (
                    `Id` char(36) NOT NULL,
                    `ReservationId` char(36) NOT NULL,
                    `Amount` decimal(12,2) NOT NULL,
                    `Method` int NOT NULL,
                    `ProcessedAtUtc` datetime(6) NOT NULL,
                    CONSTRAINT `PK_ReservationPayments` PRIMARY KEY (`Id`),
                    CONSTRAINT `FK_ReservationPayments_Reservations_ReservationId`
                        FOREIGN KEY (`ReservationId`) REFERENCES `Reservations` (`Id`) ON DELETE RESTRICT,
                    CONSTRAINT `CK_ReservationPayment_Amount` CHECK (`Amount` > 0),
                    INDEX `IX_ReservationPayments_ReservationId_ProcessedAtUtc`
                        (`ReservationId`, `ProcessedAtUtc`)
                ) ENGINE=InnoDB;
                """,
                cancellationToken);
            return;
        }

        if (context.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS "ReservationPayments" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_ReservationPayments" PRIMARY KEY,
                    "ReservationId" TEXT NOT NULL,
                    "Amount" TEXT NOT NULL,
                    "Method" INTEGER NOT NULL,
                    "ProcessedAtUtc" TEXT NOT NULL,
                    CONSTRAINT "FK_ReservationPayments_Reservations_ReservationId"
                        FOREIGN KEY ("ReservationId") REFERENCES "Reservations" ("Id") ON DELETE RESTRICT,
                    CONSTRAINT "CK_ReservationPayment_Amount" CHECK ("Amount" > 0)
                );
                CREATE INDEX IF NOT EXISTS "IX_ReservationPayments_ReservationId_ProcessedAtUtc"
                    ON "ReservationPayments" ("ReservationId", "ProcessedAtUtc");
                """,
                cancellationToken);
            return;
        }

        throw new InvalidOperationException("Le fournisseur de base de données ne prend pas en charge les paiements.");
    }

    private async Task EnsureRefundTransactionTableAsync(CancellationToken cancellationToken)
    {
        if (context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS `ReservationRefundTransactions` (
                    `Id` char(36) NOT NULL,
                    `ReservationId` char(36) NOT NULL,
                    `Amount` decimal(12,2) NOT NULL,
                    `ProcessedAtUtc` datetime(6) NOT NULL,
                    CONSTRAINT `PK_ReservationRefundTransactions` PRIMARY KEY (`Id`),
                    CONSTRAINT `FK_ReservationRefundTransactions_Reservations_ReservationId`
                        FOREIGN KEY (`ReservationId`) REFERENCES `Reservations` (`Id`) ON DELETE RESTRICT,
                    CONSTRAINT `CK_ReservationRefundTransaction_Amount` CHECK (`Amount` > 0),
                    INDEX `IX_ReservationRefundTransactions_ReservationId_ProcessedAtUtc`
                        (`ReservationId`, `ProcessedAtUtc`)
                ) ENGINE=InnoDB;
                """,
                cancellationToken);
            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO `ReservationRefundTransactions`
                    (`Id`, `ReservationId`, `Amount`, `ProcessedAtUtc`)
                SELECT refund.`ReservationId`, refund.`ReservationId`, refund.`Amount`, refund.`ProcessedAtUtc`
                FROM `ReservationRefunds` AS refund
                WHERE NOT EXISTS (
                    SELECT 1 FROM `ReservationRefundTransactions` AS tx
                    WHERE tx.`Id` = refund.`ReservationId`);
                """,
                cancellationToken);
            return;
        }

        if (context.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS "ReservationRefundTransactions" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_ReservationRefundTransactions" PRIMARY KEY,
                    "ReservationId" TEXT NOT NULL,
                    "Amount" TEXT NOT NULL,
                    "ProcessedAtUtc" TEXT NOT NULL,
                    CONSTRAINT "FK_ReservationRefundTransactions_Reservations_ReservationId"
                        FOREIGN KEY ("ReservationId") REFERENCES "Reservations" ("Id") ON DELETE RESTRICT,
                    CONSTRAINT "CK_ReservationRefundTransaction_Amount" CHECK ("Amount" > 0)
                );
                CREATE INDEX IF NOT EXISTS "IX_ReservationRefundTransactions_ReservationId_ProcessedAtUtc"
                    ON "ReservationRefundTransactions" ("ReservationId", "ProcessedAtUtc");
                INSERT OR IGNORE INTO "ReservationRefundTransactions"
                    ("Id", "ReservationId", "Amount", "ProcessedAtUtc")
                SELECT "ReservationId", "ReservationId", "Amount", "ProcessedAtUtc"
                FROM "ReservationRefunds";
                """,
                cancellationToken);
            return;
        }

        throw new InvalidOperationException("Le fournisseur ne prend pas en charge l'historique des remboursements.");
    }

    private async Task EnsureReservationOperationalColumnsAsync(CancellationToken cancellationToken)
    {
        if (context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true)
        {
            var columns = new[]
            {
                "CancelledAtUtc",
                "TotalPaidAmount"
            };
            foreach (var columnName in columns)
            {
                var connection = context.Database.GetDbConnection();
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT COUNT(*)
                    FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_SCHEMA = DATABASE()
                      AND TABLE_NAME = 'Reservations'
                      AND COLUMN_NAME = @columnName;
                    """;
                var parameter = command.CreateParameter();
                parameter.ParameterName = "@columnName";
                parameter.Value = columnName;
                command.Parameters.Add(parameter);
                if (connection.State != System.Data.ConnectionState.Open)
                {
                    await connection.OpenAsync(cancellationToken);
                }

                var columnExists = Convert.ToInt32(
                    await command.ExecuteScalarAsync(cancellationToken),
                    System.Globalization.CultureInfo.InvariantCulture) > 0;
                if (!columnExists)
                {
                    var alterStatement = columnName switch
                    {
                        "CancelledAtUtc" =>
                            "ALTER TABLE `Reservations` ADD COLUMN `CancelledAtUtc` datetime(6) NULL;",
                        "TotalPaidAmount" =>
                            "ALTER TABLE `Reservations` ADD COLUMN `TotalPaidAmount` decimal(12,2) NOT NULL DEFAULT 0;",
                        _ => throw new InvalidOperationException("Colonne de réservation non autorisée.")
                    };
                    await context.Database.ExecuteSqlRawAsync(alterStatement, cancellationToken);
                }
            }

            await context.Database.ExecuteSqlRawAsync(
                "UPDATE `Reservations` SET `TotalPaidAmount` = `FareAmount` WHERE `Status` IN (1, 2) AND `TotalPaidAmount` = 0;",
                cancellationToken);
            return;
        }

        if (context.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        {
            var connection = context.Database.GetDbConnection();
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA table_info(\"Reservations\");";
            if (connection.State != System.Data.ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var columns = new HashSet<string>(StringComparer.Ordinal);
            while (await reader.ReadAsync(cancellationToken))
            {
                columns.Add(reader.GetString(1));
            }

            await reader.DisposeAsync();
            if (!columns.Contains("CancelledAtUtc"))
            {
                await context.Database.ExecuteSqlRawAsync(
                    "ALTER TABLE \"Reservations\" ADD COLUMN \"CancelledAtUtc\" TEXT NULL;",
                    cancellationToken);
            }
            if (!columns.Contains("TotalPaidAmount"))
            {
                await context.Database.ExecuteSqlRawAsync(
                    "ALTER TABLE \"Reservations\" ADD COLUMN \"TotalPaidAmount\" TEXT NOT NULL DEFAULT '0';",
                    cancellationToken);
            }
            await context.Database.ExecuteSqlRawAsync(
                "UPDATE \"Reservations\" SET \"TotalPaidAmount\" = \"FareAmount\" WHERE \"Status\" IN (1, 2) AND \"TotalPaidAmount\" = '0';",
                cancellationToken);

            return;
        }

        throw new InvalidOperationException("Le fournisseur de base de données ne prend pas en charge les réservations.");
    }

    private async Task EnsureTravelClassPromotionColumnsAsync(CancellationToken cancellationToken)
    {
        if (context.Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) != true)
        {
            return;
        }

        var columns = new[]
        {
            "PromotionDiscountPercent",
            "PromotionStartsAtUtc",
            "PromotionEndsAtUtc"
        };
        foreach (var columnName in columns)
        {
            var connection = context.Database.GetDbConnection();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT COUNT(*)
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = 'TravelClasses'
                  AND COLUMN_NAME = @columnName;
                """;
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@columnName";
            parameter.Value = columnName;
            command.Parameters.Add(parameter);
            if (connection.State != System.Data.ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            var columnExists = Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken),
                System.Globalization.CultureInfo.InvariantCulture) > 0;
            if (!columnExists)
            {
                var alterStatement = columnName switch
                {
                    "PromotionDiscountPercent" =>
                        "ALTER TABLE `TravelClasses` ADD COLUMN `PromotionDiscountPercent` int NULL;",
                    "PromotionStartsAtUtc" =>
                        "ALTER TABLE `TravelClasses` ADD COLUMN `PromotionStartsAtUtc` datetime(6) NULL;",
                    "PromotionEndsAtUtc" =>
                        "ALTER TABLE `TravelClasses` ADD COLUMN `PromotionEndsAtUtc` datetime(6) NULL;",
                    _ => throw new InvalidOperationException("Colonne de promotion non autorisée.")
                };
                await context.Database.ExecuteSqlRawAsync(alterStatement, cancellationToken);
            }
        }
    }

    private async Task InitializeAuditIntegrityAsync(CancellationToken cancellationToken)
    {
        var entries = await context.AuditLogEntries
            .AsNoTracking()
            .OrderBy(entry => entry.Id)
            .ToListAsync(cancellationToken);
        var expectedPreviousHash = AuditLogEntry.GenesisHash;
        var entriesNeedingMac = new List<AuditLogEntry>();

        foreach (var entry in entries)
        {
            if (entry.OccurredAtUtcTicks is null)
            {
                throw new AuditIntegrityException(
                    "La précision temporelle d'une entrée du journal d'audit est absente.");
            }

            if (!string.Equals(entry.PreviousHash, expectedPreviousHash, StringComparison.Ordinal)
                || !entry.HasValidHash())
            {
                throw new AuditIntegrityException("La chaîne historique du journal d'audit est invalide.");
            }

            if (string.IsNullOrEmpty(entry.IntegrityMac))
            {
                if (auditIntegrityKey.IsInitialized)
                {
                    throw new AuditIntegrityException("Une signature du journal d'audit est absente.");
                }

                entriesNeedingMac.Add(entry);
            }
            else if (!auditIntegrityKey.VerifyMac(entry.EntryHash, entry.IntegrityMac))
            {
                throw new AuditIntegrityException("La signature du journal d'audit est invalide.");
            }

            expectedPreviousHash = entry.EntryHash;
        }

        if (!auditIntegrityKey.IsInitialized)
        {
            foreach (var entry in entriesNeedingMac)
            {
                context.AuditLogEntries.Attach(entry);
                entry.SetIntegrityMac(auditIntegrityKey.CreateMac(entry.EntryHash));
                context.Entry(entry).Property(item => item.IntegrityMac).IsModified = true;
            }

            await context.SaveChangesAsync(cancellationToken);
            auditIntegrityKey.MarkInitialized();
        }
    }

    private async Task ProtectLegacyPassengerNamesAsync(CancellationToken cancellationToken)
    {
        var reservations = await context.Reservations
            .ToListAsync(cancellationToken);
        var legacyReservations = reservations
            .Where(reservation => !reservation.PassengerName.StartsWith("enc:v1:", StringComparison.Ordinal))
            .ToArray();
        foreach (var reservation in legacyReservations)
        {
            context.Entry(reservation).Property(entity => entity.PassengerName).IsModified = true;
        }

        if (legacyReservations.Length > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task SeedHistoricalDashboardDataAsync(CancellationToken cancellationToken)
    {
        var buses = await context.Buses.OrderBy(bus => bus.Registration).ToListAsync(cancellationToken);
        var routes = await context.Routes
            .OrderBy(route => route.Origin)
            .ThenBy(route => route.Destination)
            .ToListAsync(cancellationToken);
        var travelClasses = await context.TravelClasses.OrderBy(travelClass => travelClass.Name)
            .ToListAsync(cancellationToken);
        if (buses.Count == 0 || routes.Count == 0 || travelClasses.Count == 0)
        {
            return;
        }

        var today = DateTimeOffset.UtcNow.Date;
        var departureDates = await context.Departures
            .AsNoTracking()
            .Select(departure => departure.DepartureAt)
            .ToListAsync(cancellationToken);
        var historicalDataExists = departureDates.Any(departureAt => departureAt < today);
        if (historicalDataExists)
        {
            return;
        }

        var sampleDepartures = new List<(Departure Departure, int DayIndex)>();
        for (var dayIndex = 90; dayIndex >= 1; dayIndex--)
        {
            var busIndex = dayIndex % buses.Count;
            var route = routes[dayIndex % routes.Count];
            var departureAt = new DateTimeOffset(today.AddDays(-dayIndex).AddHours(12 + busIndex), TimeSpan.Zero);
            var departure = new Departure(
                route.Id,
                buses[busIndex].Id,
                departureAt,
                departureAt.AddMinutes(route.DurationMinutes));
            sampleDepartures.Add((departure, dayIndex));
            context.Departures.Add(departure);
        }

        await context.SaveChangesAsync(cancellationToken);

        foreach (var (departure, dayIndex) in sampleDepartures)
        {
            for (var ticketIndex = 0; ticketIndex < 3; ticketIndex++)
            {
                var travelClass = travelClasses[(dayIndex + ticketIndex) % travelClasses.Count];
                var reservation = new ReservationEntity(
                    departure.Id,
                    $"A{ticketIndex + 1:D2}",
                    "Passager démonstration",
                    departure.DepartureAt.AddDays(-2),
                    travelClass.Name,
                    travelClass.BaseFare);
                reservation.MarkPaid(departure.DepartureAt.AddHours(-2));
                if (ticketIndex == 2)
                {
                    reservation.Cancel();
                }

                context.Reservations.Add(reservation);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
