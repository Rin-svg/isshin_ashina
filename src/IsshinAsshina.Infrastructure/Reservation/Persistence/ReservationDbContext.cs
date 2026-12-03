using System;

namespace IsshinAsshina.Infrastructure.Reservation.Persistence;

using IsshinAsshina.Core.Reservation.Domain;
using ReservationEntity = IsshinAsshina.Core.Reservation.Domain.Reservation;
using Microsoft.EntityFrameworkCore;

public class ReservationDbContext : DbContext
{
    public ReservationDbContext(DbContextOptions<ReservationDbContext> options) : base(options) { }

    public DbSet<ReservationEntity> Reservations => Set<ReservationEntity>();
    public DbSet<Billet> Billets => Set<Billet>();
}
