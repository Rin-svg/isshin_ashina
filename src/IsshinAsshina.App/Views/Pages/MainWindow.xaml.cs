using System;
using System.Collections.Generic;
using System.Text;

using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using IsshinAsshina.App.Controls;
using IsshinAsshina.App.Views.Pages;

namespace IsshinAsshina.App
{
    public partial class MainWindow : Window
    {
        public object NavDashboard { get; private set; }

        public MainWindow()
        {
            InitializeComponent();
            // Page d'accueil : déclenche Checked -> Navigate
            Loaded += (_, _) => NavDashboard.IsChecked = true;
        }

        private void InitializeComponent()
        {
            throw new NotImplementedException();
        }

        private void OnNavChecked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton { Tag: string key })
                Navigate(key);
        }

        // Associe une clé de menu à une page (remplacer les placeholders au fil des blocs)
        private void Navigate(string key)
        {
            FrameworkElement page = key switch
            {
                "Dashboard" => new PlaceholderPage("Tableau de bord"),
                "Reservations" => new PlaceholderPage("Réservations"),
                "Billets" => new PlaceholderPage("Billets"),
                "PlanBus" => new SeatSelectionPage(),
                "Flotte" => new PlaceholderPage("Flotte et trajets"),
                "Parametres" => new PlaceholderPage("Paramètres"),
                _ => new PlaceholderPage("Page introuvable")
            };

            PageTransition.Show(PageHost, page);
        }
    }
}

