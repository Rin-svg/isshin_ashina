using System;
using System.Collections.Generic;
using System.Text;


namespace IsshinAsshina.App.Views.Pages;

using System.Linq;
using System.Windows;
using System.Windows.Controls;

public partial class SeatSelectionPage : UserControl
{
    public SeatSelectionPage()
    {
        InitializeComponent();
        // Démo : 10 rangées, quelques sièges déjà occupés
        Map.Load(10, new[] { 3, 4, 9, 14, 15, 22, 30, 31 });
    }

    private void OnConfirm(object sender, RoutedEventArgs e)
    {
        var text = Map.SelectedSeats.Count == 0
            ? "Choisis au moins un siège."
            : $"Sièges choisis : {string.Join(", ", Map.SelectedSeats.OrderBy(n => n))}";
        MessageBox.Show(text, "IsshinAsshina");
    }
}
