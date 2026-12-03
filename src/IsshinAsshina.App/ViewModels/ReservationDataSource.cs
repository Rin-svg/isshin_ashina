using System;
using System.Collections.Generic;
using System.Text;

// Fichier : src/IsshinAsshina.App/ViewModels/ReservationsDataSource.cs
namespace IsshinAsshina.App.ViewModels;

using System;
using System.IO;

// Point unique d'accès aux services Réservations/Billets (JSON, code M3 de Grok).
// Pour passer à une autre source (SQLite, DI), seul ce fichier change.
public static class ReservationsDataSource
{
    // Même dossier que l'enregistrement du BilletRepository dans App.xaml.cs
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "IsshinAsshina", "Reservations");

    public static IsshinAsshina.Core.Reservations.Services.ReservationService Reservations { get; } =
        new(new IsshinAsshina.Infrastructure.Reservations.Persistence.ReservationRepository(Folder));

    public static IsshinAsshina.Core.Reservations.Services.BilletService Billets { get; } =
        new(new IsshinAsshina.Infrastructure.Reservations.Persistence.BilletRepository(Folder));
}
