using System;

namespace IsshinAsshina.Core.Reservations.Services;

using IsshinAsshina.Core.Reservations.Domain;

/// <summary>
/// Exemple simple d'utilisation du module Réservations + Billets.
/// À appeler depuis un contrôleur, un ViewModel ou un test.
/// </summary>
public class ReservationExample
{
    private readonly ReservationService _reservationService;
    private readonly BilletService _billetService;
    private readonly BilletPdfGenerator _pdfGenerator;

    public ReservationExample(
        ReservationService reservationService,
        BilletService billetService,
        BilletPdfGenerator pdfGenerator)
    {
        _reservationService = reservationService;
        _billetService = billetService;
        _pdfGenerator = pdfGenerator;
    }

    public async Task RunDemoAsync()
    {
        // 1. Créer une réservation
        var reservation = await _reservationService.CreateAsync(
            clientId: 12,
            trajetId: 5,
            nombrePlaces: 2,
            prixTotal: 15000);

        Console.WriteLine($"Réservation créée : Id={reservation.Id}, Statut={reservation.Statut}");

        // 2. Confirmer la réservation
        await _reservationService.ConfirmerAsync(reservation.Id);
        Console.WriteLine("Réservation confirmée");

        // 3. Créer deux billets liés
        var billet1 = await _billetService.CreateAsync(
            reservationId: reservation.Id,
            nomPassager: "Jean Mbarga",
            numeroSiege: 12,
            busId: 3,
            prix: 7500);

        var billet2 = await _billetService.CreateAsync(
            reservationId: reservation.Id,
            nomPassager: "Marie Ngo",
            numeroSiege: 13,
            busId: 3,
            prix: 7500);

        Console.WriteLine($"Billets créés : {billet1.NumeroBillet} et {billet2.NumeroBillet}");

        // 4. Générer le PDF du premier billet
        // (départ / destination / dateHeure viennent normalement du module Trajets via Id)
        var pdfBytes = _pdfGenerator.Generate(
            billet: billet1,
            depart: "Yaoundé",
            destination: "Douala",
            dateHeureDepart: DateTime.Today.AddHours(8));

        var outputPath = Path.Combine(Path.GetTempPath(), $"{billet1.NumeroBillet}.pdf");
        await File.WriteAllBytesAsync(outputPath, pdfBytes);

        Console.WriteLine($"PDF généré : {outputPath}");
    }
}
