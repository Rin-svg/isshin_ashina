using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using IsshinAsshina.App.ViewModels;

namespace IsshinAsshina.App;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _sessionTimer;

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        _sessionTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _sessionTimer.Tick += (_, _) => viewModel.RefreshSession();
        Loaded += (_, _) => _sessionTimer.Start();
        Closed += (_, _) => _sessionTimer.Stop();
    }

    public Task InitializeAsync() => ((MainWindowViewModel)DataContext).InitializeAsync();

    private async void OnCreateAdministrator(object sender, RoutedEventArgs e)
    {
        var viewModel = (MainWindowViewModel)DataContext;
        await viewModel.CreateAdministratorAsync(
            SetupPassword.Password,
            SetupPasswordConfirmation.Password);
        SetupPassword.Clear();
        SetupPasswordConfirmation.Clear();
        LoginUsername.Text = SetupUsername.Text;
    }

    private async void OnLogin(object sender, RoutedEventArgs e)
    {
        var viewModel = (MainWindowViewModel)DataContext;
        await viewModel.LoginAsync(LoginPassword.Password);
        LoginPassword.Clear();
    }

    private void OnLogout(object sender, RoutedEventArgs e)
    {
        ((MainWindowViewModel)DataContext).Logout();
        LoginPassword.Clear();
    }

    private void OnUserActivity(object sender, InputEventArgs e) =>
        ((MainWindowViewModel)DataContext).RecordActivity();
}
