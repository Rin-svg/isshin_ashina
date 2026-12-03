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
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<AuditLogEntry> AuditLogEntries => Set<AuditLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Bus>(entity =>
        {
            entity.HasKey(bus => bus.Id);
            entity.Property(bus => bus.Registration).HasMaxLength(20).IsRequired();
            entity.HasIndex(bus => bus.Registration).IsUnique();
            entity.Property(bus => bus.Status).HasConversion<int>();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Bus_Status",
                "\"Status\" BETWEEN 0 AND 2"));
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Bus_SeatCapacity",
                "\"SeatCapacity\" BETWEEN 4 AND 100"));
        });

        modelBuilder.Entity<TravelClass>(entity =>
        {
            entity.HasKey(travelClass => travelClass.Id);
            entity.Property(travelClass => travelClass.Name)
                .HasMaxLength(40)
                .UseCollation("NOCASE")
                .IsRequired();
            entity.HasIndex(travelClass => travelClass.Name).IsUnique();
            entity.Property(travelClass => travelClass.BaseFare).HasPrecision(12, 2);
            entity.Property(travelClass => travelClass.Category).HasConversion<int>();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_TravelClass_BaseFare",
                "\"BaseFare\" >= 0"));
        });

        modelBuilder.Entity<Route>(entity =>
        {
            entity.HasKey(route => route.Id);
            entity.Property(route => route.Origin).HasMaxLength(100).UseCollation("NOCASE").IsRequired();
            entity.Property(route => route.Destination).HasMaxLength(100).UseCollation("NOCASE").IsRequired();
            entity.HasIndex(route => new { route.Origin, route.Destination }).IsUnique();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Route_DifferentLocations",
                "\"Origin\" <> \"Destination\""));
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Route_Duration",
                "\"DurationMinutes\" BETWEEN 1 AND 2880"));
        });

        modelBuilder.Entity<Departure>(entity =>
        {
            entity.HasKey(departure => departure.Id);
            entity.HasIndex(departure => new { departure.BusId, departure.DepartureAt });
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Departure_TimeRange",
                "\"ArrivalAt\" > \"DepartureAt\""));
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
            entity.Property(reservation => reservation.PassengerName)
                .HasConversion(new ValueConverter<string, string>(
                    value => passengerDataProtector.Protect(value),
                    value => passengerDataProtector.Unprotect(value)))
                .IsRequired();
            entity.Property(reservation => reservation.Status).HasConversion<int>();
            entity.Property(reservation => reservation.TicketCategory).HasConversion<int>();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_Reservation_Status",
                "\"Status\" BETWEEN 0 AND 3"));
            entity.HasIndex(reservation => new { reservation.DepartureId, reservation.SeatNumber })
                .IsUnique()
                .HasFilter("\"Status\" <> 3");
            entity.HasOne<Departure>()
                .WithMany()
                .HasForeignKey(reservation => reservation.DepartureId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Username).HasMaxLength(100).UseCollation("NOCASE").IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(256).IsRequired();
            entity.Property(user => user.Role).HasConversion<int>();
            entity.HasIndex(user => user.Username).IsUnique();
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_User_FailedLoginCount",
                "\"FailedLoginCount\" BETWEEN 0 AND 11"));
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_User_Role",
                "\"Role\" BETWEEN 0 AND 2"));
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
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_AuditLog_HashLengths",
                "\"EntryHash\" GLOB '[0-9A-F]*' AND length(\"EntryHash\") = 64 "
                + "AND \"PreviousHash\" GLOB '[0-9A-F]*' AND length(\"PreviousHash\") = 64"));
        });
    }
}
