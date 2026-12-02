using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using IsshinAsshina.App.ViewModels;
using IsshinAsshina.Core.Domain;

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
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Loaded += (_, _) =>
        {
            _sessionTimer.Start();
            AnimateActivePanel();
        };
        Closed += (_, _) =>
        {
            _sessionTimer.Stop();
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        };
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

    private async void OnAddBus(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).AddBusAsync();

    private async void OnAddRoute(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).AddRouteAsync();

    private async void OnScheduleDeparture(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).ScheduleDepartureAsync();

    private async void OnSetBusAvailable(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).SetSelectedBusStatusAsync(BusStatus.Available);

    private async void OnSetBusMaintenance(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).SetSelectedBusStatusAsync(BusStatus.InMaintenance);

    private async void OnSetBusOutOfService(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).SetSelectedBusStatusAsync(BusStatus.OutOfService);

    private async void OnReserveSeat(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).ReserveSelectedSeatAsync();

    private async void OnMarkReservationPaid(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).MarkSelectedReservationPaidAsync();

    private async void OnCancelReservation(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).CancelSelectedReservationAsync();

    private async void OnMarkReservationBoarded(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).MarkSelectedReservationBoardedAsync();

    private async void OnGenerateTicketPdf(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).GenerateSelectedTicketPdfAsync();

    private async void OnAskAssistant(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).AskAssistantAsync();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.IsAuthenticated)
            or nameof(MainWindowViewModel.RequiresSetup))
        {
            Dispatcher.BeginInvoke(AnimateActivePanel, DispatcherPriority.Render);
        }
    }

    private void AnimateActivePanel()
    {
        FrameworkElement panel = SetupPanel.Visibility == Visibility.Visible
            ? SetupPanel
            : LoginPanel.Visibility == Visibility.Visible
                ? LoginPanel
                : AuthenticatedPanel;

        panel.Opacity = 0;
        panel.RenderTransform = new TranslateTransform(0, 10);
        panel.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        panel.RenderTransform.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(0, TimeSpan.FromMilliseconds(260))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
    }

    private void OnUserActivity(object sender, InputEventArgs e) =>
        ((MainWindowViewModel)DataContext).RecordActivity();
}
