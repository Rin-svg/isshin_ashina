using System;
using System.Collections.Generic;
using System.Text;

// Fichier : src/IsshinAsshina.App/Views/Pages/BilletsPage.xaml.cs
namespace IsshinAsshina.App.Views.Pages;

using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using IsshinAsshina.App.ViewModels;

public partial class BilletsPage : UserControl
{
    public BilletsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await Run(() => Task.CompletedTask);
    }

    // Exécute une action puis recharge la liste ; affiche l'erreur éventuelle
    private async Task Run(Func<Task> action)
    {
        try
        {
            await action();
            var list = await ReservationsDataSource.Billets.GetAllAsync();
            ListGrid.ItemsSource = list.OrderByDescending(b => b.Id).ToList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Billets", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static int IdOf(object sender) => (int)((Button)sender).Tag;

    private async void OnCreate(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TxtReservation.Text, out var reservation) ||
            string.IsNullOrWhiteSpace(TxtNom.Text) ||
            !int.TryParse(TxtSiege.Text, out var siege) || siege < 1 ||
            !int.TryParse(TxtBus.Text, out var bus) ||
            !decimal.TryParse(TxtPrix.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var prix) || prix < 0)
        {
            MessageBox.Show("Vérifie les champs : nom obligatoire, siège ≥ 1, nombres valides.", "Billets");
            return;
        }

        await Run(() => ReservationsDataSource.Billets.CreateAsync(reservation, TxtNom.Text.Trim(), siege, bus, prix));
        TxtNom.Clear();
    }

    // Génère le billet et l'ouvre avec le programme par défaut
    private async void OnPdf(object sender, RoutedEventArgs e)
    {
        try
        {
            var billet = await ReservationsDataSource.Billets.GetByIdAsync(IdOf(sender));
            if (billet is null) return;

            var path = await BilletPdfBridge.GenerateAsync(billet);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Billets", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void OnDelete(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Supprimer ce billet ?", "Billets",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        await Run(() => ReservationsDataSource.Billets.DeleteAsync(IdOf(sender)));
    }
}
