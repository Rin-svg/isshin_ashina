using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using IsshinAsshina.App.ViewModels;
using IsshinAsshina.Core.Domain;

namespace IsshinAsshina.App;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _sessionTimer;
    private readonly DispatcherTimer _busTimer;
    private readonly AxisAngleRotation3D _busRotation = new(new Vector3D(0, 1, 0), -18);
    private readonly RotateTransform3D _busTransform;
    private bool _isSynchronizingSeatMap;

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        SidebarColumn.Width = viewModel.IsAuthenticated ? new GridLength(228) : new GridLength(0);
        _sessionTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _busTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(50)
        };
        _busTimer.Tick += (_, _) =>
        {
            _busRotation.Angle = (_busRotation.Angle + 0.7) % 360;
        };
        _sessionTimer.Tick += (_, _) => viewModel.RefreshSession();
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Loaded += (_, _) =>
        {
            _sessionTimer.Start();
            _busTimer.Start();
            AnimateActivePanel();
        };
        Closed += (_, _) =>
        {
            _sessionTimer.Stop();
            _busTimer.Stop();
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        };
        _busTransform = new RotateTransform3D(_busRotation);
        BuildBus3D();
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

    private void OnOpenRouteInGoogleMaps(object sender, RoutedEventArgs e)
    {
        var route = ((MainWindowViewModel)DataContext).SelectedRoute;
        if (route is null)
        {
            MessageBox.Show(
                "Sélectionnez un trajet pour afficher son itinéraire.",
                "Google Maps",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (!Uri.TryCreate(route.GoogleMapsUrl, UriKind.Absolute, out var mapUri)
            || mapUri.Scheme != Uri.UriSchemeHttps
            || mapUri.Host != "www.google.com")
        {
            throw new InvalidOperationException("L'adresse de l'itinéraire Google Maps est invalide.");
        }

        Process.Start(new ProcessStartInfo(mapUri.AbsoluteUri) { UseShellExecute = true });
    }

    private async void OnAddTravelClass(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).AddTravelClassAsync();

    private async void OnUpdateTravelClass(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).UpdateSelectedTravelClassAsync();

    private async void OnDeleteTravelClass(object sender, RoutedEventArgs e)
    {
        var confirmation = MessageBox.Show(
            "Supprimer la classe sélectionnée ? Cette action est définitive.",
            "Confirmer la suppression",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirmation == MessageBoxResult.Yes)
        {
            await ((MainWindowViewModel)DataContext).DeleteSelectedTravelClassAsync();
        }
    }

    private async void OnScheduleDeparture(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).ScheduleDepartureAsync();

    private async void OnSetBusAvailable(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).SetSelectedBusStatusAsync(BusStatus.Available);

    private async void OnSetBusMaintenance(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).SetSelectedBusStatusAsync(BusStatus.InMaintenance);

    private async void OnSetBusOutOfService(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).SetSelectedBusStatusAsync(BusStatus.OutOfService);

    private async void OnSetBusMaintenanceDue(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).SetSelectedBusMaintenanceDueAsync();

    private async void OnReserveSeat(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).ReserveSelectedSeatAsync();

    private async void OnJoinWaitlist(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).JoinSelectedDepartureWaitlistAsync();

    private async void OnExportDepartureManifest(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).ExportSelectedDepartureManifestAsync();

    private async void OnCheckPassengerLoyalty(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).RefreshLoyaltyProfileAsync();

    private async void OnMarkReservationPaid(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).MarkSelectedReservationPaidAsync();

    private async void OnRecordReservationPayment(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).RecordPaymentForSelectedReservationAsync();

    private async void OnRefundPartialAmount(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).RefundPartialAmountAsync();

    private async void OnLoadAuditHistory(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).LoadAuditHistoryAsync();

    private async void OnCancelReservation(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).CancelSelectedReservationAsync();

    private async void OnRefundReservation(object sender, RoutedEventArgs e)
    {
        var viewModel = (MainWindowViewModel)DataContext;
        if (viewModel.SelectedReservation is not { } reservation)
        {
            return;
        }

        var confirmation = MessageBox.Show(
            $"Confirmer le remboursement intégral de {reservation.FareAmount:N0} FCFA ? "
            + "Le billet sera annulé et son siège libéré.",
            "Confirmer le remboursement",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirmation == MessageBoxResult.Yes)
        {
            await viewModel.RefundSelectedReservationAsync();
        }
    }

    private async void OnSearchPassengerHistory(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).SearchPassengerHistoryAsync();

    private async void OnValidateAndBoardTicket(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).ValidateAndBoardTicketAsync();

    private async void OnGenerateTicketPdf(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).GenerateSelectedTicketPdfAsync();

    private async void OnEmailInvoice(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).EmailSelectedInvoiceAsync();

    private async void OnAskAssistant(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).AskAssistantAsync();

    private void OnNavigateOverview(object sender, RoutedEventArgs e) =>
        ScrollToSection(OverviewSection);

    private void OnNavigateFleet(object sender, RoutedEventArgs e) =>
        ScrollToSection(FleetSection);

    private void OnNavigateReservations(object sender, RoutedEventArgs e) =>
        ScrollToSection(ReservationSection);

    private void OnNavigateSeatPlan(object sender, RoutedEventArgs e) =>
        ScrollToSection(SeatPlanSection);

    private void OnNavigateAssistant(object sender, RoutedEventArgs e) =>
        ScrollToSection(AssistantSection);

    private void OnNavigateAccounts(object sender, RoutedEventArgs e) =>
        ScrollToSection(AccountSection);

    private async void OnCreateAccount(object sender, RoutedEventArgs e)
    {
        var viewModel = (MainWindowViewModel)DataContext;
        viewModel.NewAccountRole = AccountRoleCombo.SelectedIndex switch
        {
            1 => UserRole.Controller,
            2 => UserRole.Administrator,
            _ => UserRole.Cashier
        };
        viewModel.NewAccountPassword = NewAccountPassword.Password;
        viewModel.NewAccountConfirmation = NewAccountConfirmation.Password;
        await viewModel.CreateAccountAsync();
        NewAccountPassword.Clear();
        NewAccountConfirmation.Clear();
    }

    private async void OnDashboardFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        var viewModel = (MainWindowViewModel)DataContext;
        if (viewModel.IsAuthenticated)
        {
            await viewModel.ApplyDashboardFiltersAsync();
        }
    }

    private async void OnGenerateDailyReport(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).GenerateAgencyReportAsync(1);

    private async void OnGenerateWeeklyReport(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).GenerateAgencyReportAsync(7);

    private async void OnGenerateDailyAiReport(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).GenerateDailyAiReportAsync();

    private async void OnGenerateDailySalesCsvReport(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).GenerateSalesCsvReportAsync(1);

    private async void OnGenerateWeeklySalesCsvReport(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).GenerateSalesCsvReportAsync(7);

    private void ScrollToSection(FrameworkElement section)
    {
        var position = section.TranslatePoint(new Point(0, 0), AuthenticatedPanel);
        AuthenticatedPanel.ScrollToVerticalOffset(
            Math.Max(0, AuthenticatedPanel.VerticalOffset + position.Y - 20));
    }

    private void BuildBus3D()
    {
        var bus = new Model3DGroup();
        bus.Children.Add(CreateBoxModel(
            new Point3D(-3.8, 0.1, -1.35),
            new Point3D(3.8, 2.45, 1.35),
            new SolidColorBrush(Color.FromRgb(0x20, 0x7A, 0x68))));
        bus.Children.Add(CreateBoxModel(
            new Point3D(-3.55, 2.45, -1.18),
            new Point3D(2.8, 3.15, 1.18),
            new SolidColorBrush(Color.FromRgb(0xD8, 0xEC, 0xE7))));

        var windowBrush = new SolidColorBrush(Color.FromRgb(0xA9, 0xDB, 0xF2));
        for (var index = 0; index < 5; index++)
        {
            var left = -3.2 + index * 1.25;
            bus.Children.Add(CreateBoxModel(
                new Point3D(left, 2.58, 1.185),
                new Point3D(left + 0.82, 3.02, 1.205),
                windowBrush));
        }

        bus.Children.Add(CreateBoxModel(
            new Point3D(-3.82, 0.85, -1.36),
            new Point3D(-3.55, 1.55, 1.36),
            new SolidColorBrush(Color.FromRgb(0xF2, 0xB8, 0x64))));

        var wheelBrush = new SolidColorBrush(Color.FromRgb(0x18, 0x21, 0x25));
        foreach (var position in new[]
        {
            new Point3D(-2.5, 0.15, -1.42),
            new Point3D(2.45, 0.15, -1.42),
            new Point3D(-2.5, 0.15, 1.42),
            new Point3D(2.45, 0.15, 1.42)
        })
        {
            bus.Children.Add(CreateSphereModel(position, 0.58, wheelBrush));
        }

        var bodyTransform = new Transform3DGroup();
        bodyTransform.Children.Add(_busTransform);
        bodyTransform.Children.Add(new TranslateTransform3D(0.25, -0.15, 0));
        bus.Transform = bodyTransform;

        var visual = new ModelVisual3D
        {
            Content = bus
        };
        BusViewport.Children.Add(visual);
        BusViewport.Children.Add(new ModelVisual3D
        {
            Content = new DirectionalLight(
                Color.FromRgb(0xFF, 0xF7, 0xD6),
                new Vector3D(-1, -1, -1))
        });
    }

    private static GeometryModel3D CreateBoxModel(Point3D minimum, Point3D maximum, Brush brush)
    {
        var mesh = new MeshGeometry3D();
        mesh.Positions.Add(new Point3D(minimum.X, minimum.Y, minimum.Z));
        mesh.Positions.Add(new Point3D(maximum.X, minimum.Y, minimum.Z));
        mesh.Positions.Add(new Point3D(maximum.X, maximum.Y, minimum.Z));
        mesh.Positions.Add(new Point3D(minimum.X, maximum.Y, minimum.Z));
        mesh.Positions.Add(new Point3D(minimum.X, minimum.Y, maximum.Z));
        mesh.Positions.Add(new Point3D(maximum.X, minimum.Y, maximum.Z));
        mesh.Positions.Add(new Point3D(maximum.X, maximum.Y, maximum.Z));
        mesh.Positions.Add(new Point3D(minimum.X, maximum.Y, maximum.Z));

        var triangles = new[]
        {
            0,2,1, 0,3,2,
            4,5,6, 4,6,7,
            0,1,5, 0,5,4,
            3,7,6, 3,6,2,
            0,4,7, 0,7,3,
            1,2,6, 1,6,5
        };
        foreach (var index in triangles)
        {
            mesh.TriangleIndices.Add(index);
        }

        return new GeometryModel3D(mesh, new DiffuseMaterial(brush))
        {
            BackMaterial = new DiffuseMaterial(brush)
        };
    }

    private static GeometryModel3D CreateSphereModel(Point3D center, double radius, Brush brush)
    {
        var mesh = new MeshGeometry3D();
        const int segments = 16;
        const int stacks = 8;
        for (var stack = 0; stack <= stacks; stack++)
        {
            var phi = Math.PI / 2 - stack * Math.PI / stacks;
            var y = radius * Math.Sin(phi);
            var ringRadius = radius * Math.Cos(phi);
            for (var segment = 0; segment <= segments; segment++)
            {
                var theta = segment * 2 * Math.PI / segments;
                mesh.Positions.Add(new Point3D(
                    center.X + ringRadius * Math.Cos(theta),
                    center.Y + y,
                    center.Z + ringRadius * Math.Sin(theta)));
            }
        }

        for (var stack = 0; stack < stacks; stack++)
        {
            for (var segment = 0; segment < segments; segment++)
            {
                var first = stack * (segments + 1) + segment;
                var second = first + segments + 1;
                mesh.TriangleIndices.Add(first);
                mesh.TriangleIndices.Add(second);
                mesh.TriangleIndices.Add(first + 1);
                mesh.TriangleIndices.Add(second);
                mesh.TriangleIndices.Add(second + 1);
                mesh.TriangleIndices.Add(first + 1);
            }
        }

        return new GeometryModel3D(mesh, new DiffuseMaterial(brush))
        {
            BackMaterial = new DiffuseMaterial(brush)
        };
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.IsAuthenticated))
        {
            SidebarColumn.Width = ((MainWindowViewModel)DataContext).IsAuthenticated
                ? new GridLength(228)
                : new GridLength(0);
        }

        if (e.PropertyName is nameof(MainWindowViewModel.SelectedSaleDeparture)
            or nameof(MainWindowViewModel.AvailableSeatNumbers))
        {
            RefreshSeatMap();
        }
        else if (e.PropertyName == nameof(MainWindowViewModel.SelectedSeatNumber)
                 && !_isSynchronizingSeatMap)
        {
            SeatMap.SelectSeat(ParseSeatNumber(((MainWindowViewModel)DataContext).SelectedSeatNumber));
        }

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

    private void OnSeatMapSelectionChanged(object? sender, EventArgs e)
    {
        if (_isSynchronizingSeatMap)
        {
            return;
        }

        var seatNumber = SeatMap.SelectedSeats.SingleOrDefault();
        ((MainWindowViewModel)DataContext).SelectedSeatNumber =
            seatNumber == 0 ? null : $"A{seatNumber.ToString("D2", CultureInfo.InvariantCulture)}";
    }

    private void RefreshSeatMap()
    {
        var viewModel = (MainWindowViewModel)DataContext;
        if (viewModel.SelectedSaleDeparture is not { } departure || !viewModel.CanSellTickets)
        {
            SeatMap.Visibility = Visibility.Collapsed;
            SeatMapHint.Visibility = Visibility.Visible;
            SeatMapHint.Text = "Sélectionnez un départ pour afficher le plan.";
            viewModel.SelectedSeatNumber = null;
            return;
        }

        var availableSeats = new HashSet<int>();
        foreach (var seat in viewModel.AvailableSeatNumbers)
        {
            var seatNumber = ParseSeatNumber(seat);
            if (seatNumber.HasValue)
            {
                availableSeats.Add(seatNumber.Value);
            }
        }

        var occupiedSeats = Enumerable.Range(1, departure.SeatCapacity)
            .Where(seatNumber => !availableSeats.Contains(seatNumber));
        _isSynchronizingSeatMap = true;
        try
        {
            SeatMap.Load((departure.SeatCapacity + 3) / 4, occupiedSeats, departure.SeatCapacity);
            SeatMap.Visibility = Visibility.Visible;
            SeatMapHint.Visibility = Visibility.Visible;
            SeatMapHint.Text = departure.DisplayName;

            var selectedSeat = ParseSeatNumber(viewModel.SelectedSeatNumber);
            if (selectedSeat.HasValue && availableSeats.Contains(selectedSeat.Value))
            {
                SeatMap.SelectSeat(selectedSeat);
            }
            else
            {
                viewModel.SelectedSeatNumber = null;
            }
        }
        finally
        {
            _isSynchronizingSeatMap = false;
        }
    }

    private static int? ParseSeatNumber(string? seatNumber) =>
        seatNumber is { Length: > 1 }
        && int.TryParse(seatNumber.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
}
