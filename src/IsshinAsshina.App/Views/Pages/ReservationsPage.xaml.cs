using System;
using System.Collections.Generic;
using System.Text;

// Fichier : src/IsshinAsshina.App/Views/Pages/ReservationsPage.xaml.cs
namespace IsshinAsshina.App.Views.Pages;

using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using IsshinAsshina.App.ViewModels;

public partial class ReservationsPage : UserControl
{
    public ReservationsPage()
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
            var list = await ReservationsDataSource.Reservations.GetAllAsync();
            ListGrid.ItemsSource = list.OrderByDescending(r => r.Id).ToList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Réservations", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static int IdOf(object sender) => (int)((Button)sender).Tag;

    private async void OnCreate(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TxtClient.Text, out var client) ||
            !int.TryParse(TxtTrajet.Text, out var trajet) ||
            !int.TryParse(TxtPlaces.Text, out var places) || places < 1 ||
            !decimal.TryParse(TxtPrix.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var prix) || prix < 0)
        {
            MessageBox.Show("Vérifie les champs : nombres valides, places ≥ 1.", "Réservations");
            return;
        }

        await Run(() => ReservationsDataSource.Reservations.CreateAsync(client, trajet, places, prix));
        TxtPlaces.Text = "1";
    }

    private async void OnConfirm(object sender, RoutedEventArgs e)
        => await Run(() => ReservationsDataSource.Reservations.ConfirmerAsync(IdOf(sender)));

    private async void OnCancel(object sender, RoutedEventArgs e)
        => await Run(() => ReservationsDataSource.Reservations.AnnulerAsync(IdOf(sender)));

    private async void OnDelete(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Supprimer cette réservation ?", "Réservations",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        await Run(() => ReservationsDataSource.Reservations.DeleteAsync(IdOf(sender)));
    }
}
