using System;
using System.Collections.Generic;
using System.Text;

// Fichier : src/IsshinAsshina.App/ViewModels/BilletPdfBridge.cs
namespace IsshinAsshina.App.ViewModels;

using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using IsshinAsshina.Core.Reservations.Domain;

// Génère le billet et renvoie le chemin du fichier.
// Version provisoire : page HTML au format 210 x 80 mm, à ouvrir puis
// imprimer en PDF (Ctrl+P). Remplacer le corps par l'appel à IBilletPdfService
// quand sa signature est connue.
public static class BilletPdfBridge
{
    public static Task<string> GenerateAsync(Billet b)
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IsshinAsshina", "Reservations", "Billets");
        Directory.CreateDirectory(dir);

        string E(string s) => WebUtility.HtmlEncode(s);
        var html = $$"""
            <!DOCTYPE html><html lang="fr"><head><meta charset="utf-8"><title>{{E(b.NumeroBillet)}}</title>
            <style>
              @page { size: 210mm 80mm; margin: 0 }
              body { margin: 0; width: 210mm; height: 80mm; box-sizing: border-box; padding: 8mm 10mm;
                     font-family: 'Segoe UI', sans-serif; border: 1px dashed #888 }
              h1 { margin: 0 0 3mm; font-size: 18pt } p { margin: 1.5mm 0; font-size: 11pt }
              .num { font-size: 13pt; font-weight: 600 } .prix { font-size: 14pt; font-weight: 700 }
            </style></head><body>
              <h1>BILLET DE VOYAGE</h1>
              <p class="num">N° {{E(b.NumeroBillet)}}</p>
              <p>Passager : {{E(b.NomPassager)}}</p>
              <p>Siège : {{b.NumeroSiege}} &nbsp;&nbsp; Bus : {{b.BusId}} &nbsp;&nbsp; Réservation : {{b.ReservationId}}</p>
              <p>Émis le : {{b.DateEmission:dd/MM/yyyy HH:mm}}</p>
              <p class="prix">Prix : {{b.Prix:N0}} FCFA</p>
            </body></html>
            """;

        var path = Path.Combine(dir, $"{b.NumeroBillet}.html");
        File.WriteAllText(path, html);
        return Task.FromResult(path);
    }
}
