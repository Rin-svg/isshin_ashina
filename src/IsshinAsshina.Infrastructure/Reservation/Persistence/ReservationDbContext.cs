using System;

namespace IsshinAsshina.Infrastructure.Reservations.Persistence;

using IsshinAsshina.Core.Reservations.Domain;
using Microsoft.EntityFrameworkCore;

public class ReservationDbContext : DbContext
{
    public ReservationDbContext(DbContextOptions<ReservationDbContext> options) : base(options) { }

    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Billet> Billets => Set<Billet>();
}
