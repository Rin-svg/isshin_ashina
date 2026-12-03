using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using IsshinAsshina.App.Controls;
using IsshinAsshina.App.ViewModels;
using IsshinAsshina.App.Views.Pages;

namespace IsshinAsshina.App;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer? _sessionTimer;

    public MainWindow()
    {
        InitializeComponent();
        // Page d'accueil : déclenche Checked -> Navigate
        Loaded += (_, _) => NavDashboard.IsChecked = true;
    }

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        _sessionTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _sessionTimer.Tick += (_, _) => viewModel.RefreshSession();
        Loaded += (_, _) =>
        {
            _sessionTimer.Start();
            NavDashboard.IsChecked = true;
        };
        Closed += (_, _) => _sessionTimer.Stop();
    }

    public Task InitializeAsync()
        => DataContext is MainWindowViewModel viewModel
            ? viewModel.InitializeAsync()
            : Task.CompletedTask;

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
            "Flotte" => new ManagementPage(),
            "Parametres" => new PlaceholderPage("Paramètres"),
            _ => new PlaceholderPage("Page introuvable")
        };

        PageTransition.Show(PageHost, page);
    }

    private void OnUserActivity(object sender, InputEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.RecordActivity();
    }
    private void OnSidebarLogout(object sender, RoutedEventArgs e)
    {
        // TODO : déconnexion à brancher avec M2 (sécurité)
    }
}
