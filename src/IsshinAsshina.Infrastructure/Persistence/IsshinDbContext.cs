using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ReservationEntity = IsshinAsshina.Core.Domain.Reservation;

namespace IsshinAsshina.Infrastructure.Persistence;

public sealed class IsshinDbContext(
    DbContextOptions<IsshinDbContext> options,
    IPassengerDataProtector passengerDataProtector) : DbContext(options)
{
    public DbSet<Bus> Buses => Set<Bus>();
    public DbSet<TravelClass> TravelClasses => Set<TravelClass>();
    public DbSet<Route> Routes => Set<Route>();
    public DbSet<Departure> Departures => Set<Departure>();
    public DbSet<ReservationEntity> Reservations => Set<ReservationEntity>();
    public DbSet<ReservationRefund> ReservationRefunds => Set<ReservationRefund>();
    public DbSet<ReservationRefundTransaction> ReservationRefundTransactions => Set<ReservationRefundTransaction>();
    public DbSet<ReservationPayment> ReservationPayments => Set<ReservationPayment>();
    public DbSet<DepartureWaitlistEntry> DepartureWaitlistEntries => Set<DepartureWaitlistEntry>();
    public DbSet<DailyAiReport> DailyAiReports => Set<DailyAiReport>();
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<AuditLogEntry> AuditLogEntries => Set<AuditLogEntry>();

    public override int SaveChanges() => SaveChanges(acceptAllChangesOnSuccess: true);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        UpdateMySqlActiveSeatKeys();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        UpdateMySqlActiveSeatKeys();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var isMySql = Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true;
        string Quote(string identifier) => isMySql ? $"`{identifier}`" : $"\"{identifier}\"";

        modelBuilder.Entity<Bus>(entity =>
        {
            entity.HasKey(bus => bus.Id);
            entity.Property(bus => bus.Registration).HasMaxLength(20).IsRequired();
            entity.HasIndex(bus => bus.Registration).IsUnique();
            entity.Property(bus => bus.Status).HasConversion<int>();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Bus_Status",
                $"{Quote("Status")} BETWEEN 0 AND 2"));
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Bus_SeatCapacity",
                $"{Quote("SeatCapacity")} BETWEEN 4 AND 100"));
        });

        modelBuilder.Entity<TravelClass>(entity =>
        {
            entity.HasKey(travelClass => travelClass.Id);
            var travelClassName = entity.Property(travelClass => travelClass.Name)
                .HasMaxLength(40)
                .IsRequired();
            if (Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
            {
                travelClassName.UseCollation("NOCASE");
            }

            entity.HasIndex(travelClass => travelClass.Name).IsUnique();
            entity.Property(travelClass => travelClass.BaseFare).HasPrecision(12, 2);
            entity.Property(travelClass => travelClass.Category).HasConversion<int>();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_TravelClass_PromotionDiscountPercent",
                $"{Quote("PromotionDiscountPercent")} IS NULL OR "
                + $"{Quote("PromotionDiscountPercent")} BETWEEN 1 AND 90"));
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_TravelClass_BaseFare",
                $"{Quote("BaseFare")} >= 0"));
        });

        modelBuilder.Entity<Route>(entity =>
        {
            entity.HasKey(route => route.Id);
            var origin = entity.Property(route => route.Origin).HasMaxLength(100).IsRequired();
            var destination = entity.Property(route => route.Destination).HasMaxLength(100).IsRequired();
            if (Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
            {
                origin.UseCollation("NOCASE");
                destination.UseCollation("NOCASE");
            }

            entity.HasIndex(route => new { route.Origin, route.Destination }).IsUnique();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Route_DifferentLocations",
                $"{Quote("Origin")} <> {Quote("Destination")}"));
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Route_Duration",
                $"{Quote("DurationMinutes")} BETWEEN 1 AND 2880"));
        });

        modelBuilder.Entity<Departure>(entity =>
        {
            entity.HasKey(departure => departure.Id);
            entity.HasIndex(departure => new { departure.BusId, departure.DepartureAt });
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Departure_TimeRange",
                $"{Quote("ArrivalAt")} > {Quote("DepartureAt")}"));
            entity.HasOne<Bus>()
                .WithMany()
                .HasForeignKey(departure => departure.BusId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Route>()
                .WithMany()
                .HasForeignKey(departure => departure.RouteId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReservationEntity>(entity =>
        {
            entity.HasKey(reservation => reservation.Id);
            entity.Property(reservation => reservation.SeatNumber).HasMaxLength(10).IsRequired();
            entity.Property(reservation => reservation.TotalPaidAmount).HasPrecision(12, 2);
            entity.Property(reservation => reservation.PassengerName)
                .HasConversion(new ValueConverter<string, string>(
                    value => passengerDataProtector.Protect(value),
                    value => passengerDataProtector.Unprotect(value)))
                .IsRequired();
            entity.Property(reservation => reservation.Status).HasConversion<int>();
            entity.Property(reservation => reservation.TicketCategory).HasConversion<int>();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Reservation_Status",
                $"{Quote("Status")} BETWEEN 0 AND 3"));
            if (Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) == true)
            {
                entity.Property<int?>("ActiveSeatKey")
                    .ValueGeneratedNever();
                entity.HasIndex("DepartureId", "SeatNumber", "ActiveSeatKey")
                    .IsUnique()
                    .HasDatabaseName("IX_Reservations_ActiveSeat");
            }
            else
            {
                entity.HasIndex(reservation => new { reservation.DepartureId, reservation.SeatNumber })
                    .IsUnique()
                    .HasFilter("\"Status\" <> 3");
            }

            entity.HasOne<Departure>()
                .WithMany()
                .HasForeignKey(reservation => reservation.DepartureId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReservationRefund>(entity =>
        {
            entity.HasKey(refund => refund.ReservationId);
            entity.Property(refund => refund.Amount).HasPrecision(12, 2);
            entity.ToTable("ReservationRefunds", table => table.HasCheckConstraint(
                "CK_ReservationRefund_Amount",
                $"{Quote("Amount")} > 0"));
        });

        modelBuilder.Entity<ReservationPayment>(entity =>
        {
            entity.HasKey(payment => payment.Id);
            entity.Property(payment => payment.Amount).HasPrecision(12, 2);
            entity.Property(payment => payment.Method).HasConversion<int>();
            entity.HasIndex(payment => new { payment.ReservationId, payment.ProcessedAtUtc });
            entity.HasOne<ReservationEntity>()
                .WithMany()
                .HasForeignKey(payment => payment.ReservationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_ReservationPayment_Amount",
                $"{Quote("Amount")} > 0"));
        });

        modelBuilder.Entity<ReservationRefundTransaction>(entity =>
        {
            entity.HasKey(refund => refund.Id);
            entity.Property(refund => refund.Amount).HasPrecision(12, 2);
            entity.HasIndex(refund => new { refund.ReservationId, refund.ProcessedAtUtc });
            entity.HasOne<ReservationEntity>()
                .WithMany()
                .HasForeignKey(refund => refund.ReservationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_ReservationRefundTransaction_Amount",
                $"{Quote("Amount")} > 0"));
        });

        modelBuilder.Entity<DepartureWaitlistEntry>(entity =>
        {
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.PassengerName)
                .HasConversion(new ValueConverter<string, string>(
                    value => passengerDataProtector.Protect(value),
                    value => passengerDataProtector.Unprotect(value)))
                .IsRequired();
            entity.Property(entry => entry.PassengerName).HasMaxLength(2048);
            entity.Property(entry => entry.TravelClassName).HasMaxLength(40).IsRequired();
            entity.Property(entry => entry.FareAmount).HasPrecision(12, 2);
            entity.Property(entry => entry.TicketCategory).HasConversion<int>();
            entity.HasIndex(entry => new { entry.DepartureId, entry.CreatedAtUtc, entry.PromotedAtUtc })
                .HasDatabaseName("IX_Waitlist_Departure_Created_Promoted");
            entity.HasOne<Departure>()
                .WithMany()
                .HasForeignKey(entry => entry.DepartureId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DailyAiReport>(entity =>
        {
            entity.HasKey(report => report.ReportDate);
            entity.Property(report => report.ReportDate)
                .HasConversion(
                    reportDate => reportDate.ToDateTime(TimeOnly.MinValue),
                    dateTime => DateOnly.FromDateTime(dateTime))
                .HasColumnType(isMySql ? "date" : "TEXT");
            entity.Property(report => report.Content).HasMaxLength(4000).IsRequired();
        });

        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.HasKey(user => user.Id);
            var username = entity.Property(user => user.Username).HasMaxLength(100).IsRequired();
            if (Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
            {
                username.UseCollation("NOCASE");
            }

            entity.Property(user => user.PasswordHash).HasMaxLength(256).IsRequired();
            entity.Property(user => user.Email).HasMaxLength(254);
            entity.Property(user => user.Role).HasConversion<int>();
            entity.HasIndex(user => user.Username).IsUnique();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_User_FailedLoginCount",
                $"{Quote("FailedLoginCount")} BETWEEN 0 AND 11"));
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_User_Role",
                $"{Quote("Role")} BETWEEN 0 AND 2"));
        });

        modelBuilder.Entity<AuditLogEntry>(entity =>
        {
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.Action).HasMaxLength(80).IsRequired();
            entity.Property(entry => entry.EntityType).HasMaxLength(80).IsRequired();
            entity.Property(entry => entry.EntityId).HasMaxLength(100).IsRequired();
            entity.Property(entry => entry.PreviousHash).HasMaxLength(64).IsRequired();
            entity.Property(entry => entry.EntryHash).HasMaxLength(64).IsRequired();
            entity.Property(entry => entry.IntegrityMac).HasMaxLength(64).IsRequired();
            entity.HasIndex(entry => entry.PreviousHash).IsUnique();
            if (!isMySql)
            {
                entity.ToTable(table => table.HasCheckConstraint(
                    "CK_AuditLog_HashLengths",
                    "\"EntryHash\" GLOB '[0-9A-F]*' AND length(\"EntryHash\") = 64 "
                    + "AND \"PreviousHash\" GLOB '[0-9A-F]*' AND length(\"PreviousHash\") = 64"));
            }
        });
    }

    private void UpdateMySqlActiveSeatKeys()
    {
        if (Database.ProviderName?.Contains("MySQL", StringComparison.OrdinalIgnoreCase) != true)
        {
            return;
        }

        foreach (var entry in ChangeTracker.Entries<ReservationEntity>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Property<int?>("ActiveSeatKey").CurrentValue =
                entry.Entity.Status == ReservationStatus.Cancelled ? null : 1;
        }
    }
}
