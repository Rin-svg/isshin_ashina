using System;
using System.Collections.Generic;
using System.Text;
// Fichier : src/IsshinAsshina.App/ViewModels/ManagementDemoData.cs
namespace IsshinAsshina.App.ViewModels;

using System.Collections.Generic;
using System.Windows.Media;

// Ligne du tableau (couleurs de la pastille incluses, pour rester simple)
public record TripRow(string Route, string Departure, string Bus,
                      int Occupancy, string Status, Brush ChipBg, Brush ChipFg);

// Données factices : à remplacer par les vrais services (M1 / M3)
public static class ManagementDemoData
{
    private static Brush B(string hex)
    {
        var brush = (Brush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    public static IReadOnlyList<TripRow> GetTrips()
    {
        var ok = (Bg: B("#2210B981"), Fg: B("#10B981"));
        var full = (Bg: B("#22EF4444"), Fg: B("#EF4444"));
        var late = (Bg: B("#22F59E0B"), Fg: B("#F59E0B"));

        return new[]
        {
            new TripRow("Yaoundé → Douala",       "03/12  06:30", "BUS-101", 92,  "À l'heure", ok.Bg,   ok.Fg),
            new TripRow("Douala → Bafoussam",     "03/12  08:00", "BUS-204", 100, "Complet",   full.Bg, full.Fg),
            new TripRow("Yaoundé → Bertoua",      "03/12  09:15", "BUS-087", 55,  "À l'heure", ok.Bg,   ok.Fg),
            new TripRow("Bafoussam → Bamenda",    "03/12  11:00", "BUS-312", 70,  "Retardé",   late.Bg, late.Fg),
            new TripRow("Douala → Kribi",         "03/12  13:30", "BUS-145", 38,  "À l'heure", ok.Bg,   ok.Fg),
            new TripRow("Yaoundé → Ngaoundéré",   "03/12  18:00", "BUS-220", 81,  "À l'heure", ok.Bg,   ok.Fg),
        };
    }
}
