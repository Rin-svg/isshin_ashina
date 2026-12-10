using System.ComponentModel;
using System.Collections.Specialized;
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
        _sessionTimer.Tick += (_, _) => viewModel.RefreshSession();
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.SaleDepartures.CollectionChanged += OnSaleDeparturesChanged;
        Loaded += (_, _) =>
        {
            _sessionTimer.Start();
            ApplyResponsiveLayout();
            StartBusAnimation();
            AnimateActivePanel();
        };
        Closed += (_, _) =>
        {
            _sessionTimer.Stop();
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            viewModel.SaleDepartures.CollectionChanged -= OnSaleDeparturesChanged;
        };
        _busTransform = new RotateTransform3D(_busRotation);
        BuildBus3D();
    }

    public Task InitializeAsync() => ((MainWindowViewModel)DataContext).InitializeAsync();

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e) =>
        ApplyResponsiveLayout();

    private void ApplyResponsiveLayout()
    {
        var width = ActualWidth;
        var isCompact = width < 1180;
        var isNarrow = width < 820;
        var isAuthenticated = ((MainWindowViewModel)DataContext).IsAuthenticated;

        SidebarColumn.Width = isAuthenticated && !isCompact
            ? new GridLength(228)
            : new GridLength(0);
        MainContentGrid.Margin = isNarrow
            ? new Thickness(14, 18, 14, 18)
            : isCompact
                ? new Thickness(22, 20, 22, 18)
                : new Thickness(34, 28, 34, 26);

        OverviewLayout.Height = isCompact ? double.NaN : 270;
        OverviewVisualColumn.Width = isCompact ? new GridLength(1, GridUnitType.Star) : new GridLength(1.25, GridUnitType.Star);
        OverviewDetailsColumn.Width = isCompact ? new GridLength(0) : new GridLength(0.75, GridUnitType.Star);
        OverviewLayout.RowDefinitions[0].Height = isCompact
            ? new GridLength(230)
            : new GridLength(1, GridUnitType.Star);
        Grid.SetColumn(OverviewDetails, isCompact ? 0 : 1);
        Grid.SetRow(OverviewDetails, isCompact ? 1 : 0);
        OverviewDetails.Margin = isCompact
            ? new Thickness(20, 18, 20, 12)
            : new Thickness(26, 24, 26, 20);

        SetResponsiveColumns(
            AssistantSectionLayout,
            PerformanceColumn,
            PerformanceGapColumn,
            AssistantColumn,
            PerformancePanel,
            AssistantPanel,
            1.55,
            0.75,
            14,
            isCompact);
        SetResponsiveColumns(
            DashboardChartLayout,
            RevenueChartColumn,
            ChartGapColumn,
            TravelClassChartColumn,
            (FrameworkElement)DashboardChartLayout.Children[0],
            TravelClassChart,
            1.5,
            0.8,
            12,
            isCompact);
        SetResponsiveColumns(
            TravelClassLayout,
            TravelClassFormColumn,
            TravelClassGapColumn,
            TravelClassListColumn,
            (FrameworkElement)TravelClassLayout.Children[0],
            TravelClassList,
            1,
            1,
            20,
            isCompact);
        SetResponsiveColumns(
            FleetRouteLayout,
            FleetColumn,
            FleetRouteGapColumn,
            RoutesColumn,
            (FrameworkElement)FleetRouteLayout.Children[0],
            RoutesPanel,
            1.1,
            0.9,
            14,
            isCompact);
        SetResponsiveColumns(
            ReservationLayout,
            ReservationFormColumn,
            ReservationGapColumn,
            ReservationsListColumn,
            (FrameworkElement)ReservationLayout.Children[0],
            ReservationsList,
            0.9,
            1.1,
            14,
            isCompact);

        DashboardKpis.Columns = isNarrow ? 1 : isCompact ? 2 : 4;
        FleetKpis.Columns = isNarrow ? 1 : isCompact ? 2 : 3;
    }

    private static void SetResponsiveColumns(
        Grid grid,
        ColumnDefinition primaryColumn,
        ColumnDefinition gapColumn,
        ColumnDefinition secondaryColumn,
        FrameworkElement primaryPanel,
        FrameworkElement secondaryPanel,
        double primaryWidth,
        double secondaryWidth,
        double gapWidth,
        bool isCompact)
    {
        primaryColumn.Width = new GridLength(primaryWidth, GridUnitType.Star);
        gapColumn.Width = isCompact ? new GridLength(0) : new GridLength(gapWidth);
        secondaryColumn.Width = isCompact
            ? new GridLength(0)
            : new GridLength(secondaryWidth, GridUnitType.Star);
        Grid.SetColumn(primaryPanel, 0);
        Grid.SetRow(primaryPanel, 0);
        Grid.SetColumn(secondaryPanel, isCompact ? 0 : 2);
        Grid.SetRow(secondaryPanel, isCompact ? 1 : 0);
    }

    private async void OnCreateAdministrator(object sender, RoutedEventArgs e)
    {
        var viewModel = (MainWindowViewModel)DataContext;
        await viewModel.CreateAdministratorAsync(
            SetupEmail.Text,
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

    private async void OnOpenRouteInGoogleMaps(object sender, RoutedEventArgs e)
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

        try
        {
            await RouteMapBrowser.EnsureCoreWebView2Async();
            RouteMapBrowser.Visibility = Visibility.Visible;
            RouteMapBrowser.CoreWebView2.Navigate(mapUri.AbsoluteUri);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            MessageBox.Show(
                "La carte intégrée n'a pas pu démarrer. Vérifiez que Microsoft Edge WebView2 Runtime est installé.",
                "Google Maps",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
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

    private async void OnRefreshSeatPlan(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).RefreshSeatPlanAsync();

    private async void OnRefreshDashboard(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).RefreshDashboardAsync();

    private async void OnRefreshFleet(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).RefreshFleetAsync();

    private async void OnRefreshReservations(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).RefreshReservationsAsync();

    private async void OnRefreshAccounts(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).RefreshAccountsAsync();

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

    private async void OnScanTicketQr(object sender, RoutedEventArgs e)
    {
        var scanner = new QrScannerWindow
        {
            Owner = this
        };
        if (scanner.ShowDialog() != true || string.IsNullOrWhiteSpace(scanner.ScannedCode))
        {
            return;
        }

        var viewModel = (MainWindowViewModel)DataContext;
        viewModel.BoardingTicketCodeInput = scanner.ScannedCode;
        await viewModel.ValidateAndBoardTicketAsync();
    }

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
        viewModel.NewAccountEmail = NewAccountEmail.Text;
        await viewModel.CreateAccountAsync();
        NewAccountPassword.Clear();
        NewAccountConfirmation.Clear();
    }

    private void OnEditAccount(object sender, RoutedEventArgs e) =>
        ((MainWindowViewModel)DataContext).BeginEditSelectedAccount();

    private async void OnSaveAccount(object sender, RoutedEventArgs e)
    {
        var viewModel = (MainWindowViewModel)DataContext;
        viewModel.EditingAccountPassword = EditingAccountPassword.Password;
        viewModel.EditingAccountPasswordConfirmation = EditingAccountPasswordConfirmation.Password;
        await viewModel.SaveAccountEditAsync();
        EditingAccountPassword.Clear();
        EditingAccountPasswordConfirmation.Clear();
        viewModel.EditingAccountPassword = string.Empty;
        viewModel.EditingAccountPasswordConfirmation = string.Empty;
    }

    private void OnCancelAccountEdit(object sender, RoutedEventArgs e)
    {
        EditingAccountPassword.Clear();
        EditingAccountPasswordConfirmation.Clear();
        ((MainWindowViewModel)DataContext).CancelAccountEdit();
    }

    private async void OnSetAccountActive(object sender, RoutedEventArgs e)
    {
        var viewModel = (MainWindowViewModel)DataContext;
        if (viewModel.SelectedAccount is { IsActive: true } account
            && MessageBox.Show(
                $"Désactiver le compte « {account.Username} » ? Sa session sera fermée et son historique conservé.",
                "Supprimer le compte",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        await viewModel.SetSelectedAccountActiveAsync();
    }

    private async void OnDashboardFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        var viewModel = (MainWindowViewModel)DataContext;
        if (viewModel.IsAuthenticated)
        {
            await viewModel.ApplyDashboardFiltersAsync();
        }
    }

    private async void OnUpdateAdministratorEmail(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).UpdateAdministratorEmailAsync();

    private async void OnGenerateDailyReport(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).GenerateAgencyReportAsync(1);

    private async void OnGenerateWeeklyReport(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).GenerateAgencyReportAsync(7);

    private async void OnGenerateDailyAiReport(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).GenerateDailyAiReportAsync();

    private async void OnExportDailyAiReport(object sender, RoutedEventArgs e) =>
        await ((MainWindowViewModel)DataContext).ExportDailyAiReportPdfAsync();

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
        var body = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xFA));
        var dark = new SolidColorBrush(Color.FromRgb(0x0B, 0x17, 0x30));
        var blue = new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6));
        var gold = new SolidColorBrush(Color.FromRgb(0xF5, 0xB8, 0x32));
        var glass = new SolidColorBrush(Color.FromRgb(0x33, 0x58, 0x75));
        var silver = new SolidColorBrush(Color.FromRgb(0xAE, 0xBB, 0xC8));

        // Coach shell, with a lowered front cab and a rounded-looking roof line.
        bus.Children.Add(CreateBoxModel(
            new Point3D(-3.75, 0.72, -1.24),
            new Point3D(4.05, 2.78, 1.24),
            body));
        bus.Children.Add(CreateBoxModel(
            new Point3D(-3.55, 2.68, -1.18),
            new Point3D(3.92, 3.05, 1.18),
            body));
        bus.Children.Add(CreateBoxModel(
            new Point3D(-4.05, 0.72, -1.22),
            new Point3D(-3.45, 1.9, 1.22),
            dark));
        bus.Children.Add(CreateBoxModel(
            new Point3D(-3.6, 0.38, -1.27),
            new Point3D(4.05, 0.77, 1.27),
            dark));
        bus.Children.Add(CreateBoxModel(
            new Point3D(-4.18, 0.45, -1.34),
            new Point3D(-3.82, 0.68, 1.34),
            silver));
        bus.Children.Add(CreateBoxModel(
            new Point3D(3.9, 0.48, -1.32),
            new Point3D(4.18, 0.7, 1.32),
            silver));

        // Continuous agency livery, plus an accent stripe along both sides.
        foreach (var side in new[] { -1d, 1d })
        {
            var z = side * 1.252;
            bus.Children.Add(CreateBoxModel(
                new Point3D(-3.35, 1.01, Math.Min(z, z + side * 0.035)),
                new Point3D(3.82, 1.16, Math.Max(z, z + side * 0.035)),
                blue));
            bus.Children.Add(CreateBoxModel(
                new Point3D(-3.35, 0.91, Math.Min(z, z + side * 0.04)),
                new Point3D(3.82, 0.99, Math.Max(z, z + side * 0.04)),
                gold));

            for (var index = 0; index < 7; index++)
            {
                var left = -2.95 + index * 0.91;
                bus.Children.Add(CreateBoxModel(
                    new Point3D(left, 2.02, Math.Min(side * 1.252, side * 1.29)),
                    new Point3D(left + 0.72, 2.61, Math.Max(side * 1.252, side * 1.29)),
                    glass));
                bus.Children.Add(CreateBoxModel(
                    new Point3D(left + 0.72, 2.0, Math.Min(side * 1.252, side * 1.29)),
                    new Point3D(left + 0.78, 2.63, Math.Max(side * 1.252, side * 1.29)),
                    silver));
            }

            bus.Children.Add(CreateBoxModel(
                new Point3D(3.15, 1.26, Math.Min(side * 1.252, side * 1.29)),
                new Point3D(3.65, 2.61, Math.Max(side * 1.252, side * 1.29)),
                glass));
            bus.Children.Add(CreateBoxModel(
                new Point3D(2.96, 1.2, Math.Min(side * 1.252, side * 1.29)),
                new Point3D(3.02, 2.66, Math.Max(side * 1.252, side * 1.29)),
                silver));
            bus.Children.Add(CreateBoxModel(
                new Point3D(-3.28, 1.95, Math.Min(side * 1.252, side * 1.29)),
                new Point3D(-3.08, 2.72, Math.Max(side * 1.252, side * 1.29)),
                glass));

            bus.Children.Add(CreateTexturedQuad(
                new Point3D(-0.15, 1.3, side * 1.295),
                new Point3D(2.65, 1.3, side * 1.295),
                new Point3D(2.65, 1.9, side * 1.295),
                new Point3D(-0.15, 1.9, side * 1.295),
                CreateAgencyLogoBrush()));

            foreach (var wheelX in new[] { -2.55, 2.52 })
            {
                bus.Children.Add(CreateWheelModel(wheelX, 0.62, side, dark, silver, blue));
                bus.Children.Add(CreateWheelArch(wheelX, 0.62, side * 1.295, silver));
            }

            // Side mirrors, door handle and marker lights.
            bus.Children.Add(CreateBoxModel(
                new Point3D(-3.55, 1.95, Math.Min(side * 1.24, side * 1.65)),
                new Point3D(-3.42, 2.02, Math.Max(side * 1.24, side * 1.65)),
                dark));
            bus.Children.Add(CreateBoxModel(
                new Point3D(-3.7, 1.82, Math.Min(side * 1.54, side * 1.72)),
                new Point3D(-3.28, 2.15, Math.Max(side * 1.54, side * 1.72)),
                glass));
            bus.Children.Add(CreateBoxModel(
                new Point3D(2.78, 1.48, Math.Min(side * 1.292, side * 1.32)),
                new Point3D(2.96, 1.55, Math.Max(side * 1.292, side * 1.32)),
                silver));
        }

        // Panoramic windshield follows the rake of the front cab.
        bus.Children.Add(CreateTexturedQuad(
            new Point3D(-4.08, 1.78, -1.12),
            new Point3D(-4.08, 1.78, 1.12),
            new Point3D(-3.56, 2.78, 1.12),
            new Point3D(-3.56, 2.78, -1.12),
            glass));
        bus.Children.Add(CreateBoxModel(
            new Point3D(-3.58, 2.74, -1.2),
            new Point3D(3.94, 2.84, 1.2),
            dark));
        bus.Children.Add(CreateBoxModel(
            new Point3D(-3.55, 2.82, -1.2),
            new Point3D(3.92, 2.94, 1.2),
            blue));

        // Distinctive front fascia, grille, headlights and indicators.
        bus.Children.Add(CreateBoxModel(
            new Point3D(-4.1, 0.82, -0.84),
            new Point3D(-4.02, 1.48, 0.84),
            dark));
        bus.Children.Add(CreateBoxModel(
            new Point3D(-4.16, 1.48, -0.82),
            new Point3D(-4.08, 1.55, 0.82),
            silver));
        foreach (var side in new[] { -1d, 1d })
        {
            bus.Children.Add(CreateBoxModel(
                new Point3D(-4.14, 1.19, Math.Min(side * 0.78, side * 1.08)),
                new Point3D(-4.04, 1.48, Math.Max(side * 0.78, side * 1.08)),
                new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC))));
            bus.Children.Add(CreateBoxModel(
                new Point3D(-4.15, 0.98, Math.Min(side * 0.8, side * 1.08)),
                new Point3D(-4.05, 1.11, Math.Max(side * 0.8, side * 1.08)),
                gold));
            for (var grilleLine = 0; grilleLine < 4; grilleLine++)
            {
                bus.Children.Add(CreateBoxModel(
                    new Point3D(-4.17, 0.91 + grilleLine * 0.1, -0.42),
                    new Point3D(-4.14, 0.94 + grilleLine * 0.1, 0.42),
                    silver));
            }

            bus.Children.Add(CreateBoxModel(
                new Point3D(4.04, 1.25, Math.Min(side * 0.78, side * 1.04)),
                new Point3D(4.13, 1.65, Math.Max(side * 0.78, side * 1.04)),
                new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26))));
        }

            bus = MergeGeometryModels(bus);
            var bodyTransform = new Transform3DGroup();
            bodyTransform.Children.Add(_busTransform);
            bodyTransform.Children.Add(new TranslateTransform3D(0, -0.25, 0));
        bus.Transform = bodyTransform;

        var visual = new ModelVisual3D
        {
            Content = bus
        };
        BusViewport.Children.Add(visual);
        BusViewport.Children.Add(new ModelVisual3D
        {
            Content = new DirectionalLight(
                Color.FromRgb(0xFF, 0xFF, 0xFF),
                new Vector3D(-1, -2, -2))
        });
        BusViewport.Children.Add(new ModelVisual3D
        {
            Content = new DirectionalLight(
                Color.FromRgb(0x9B, 0xC5, 0xFF),
                new Vector3D(1, -1, 1))
        });
    }

    private static Model3D CreateWheelModel(
        double x,
        double y,
        double side,
        Brush tireBrush,
        Brush rimBrush,
        Brush hubBrush)
    {
        var center = new Point3D(x, y, side * 1.34);
        var group = new Model3DGroup();
        group.Children.Add(CreateCylinderAlongZ(center, 0.56, 0.2, tireBrush, 32));
        var faceCenter = new Point3D(x, y, side * 1.455);
        group.Children.Add(CreateCylinderAlongZ(faceCenter, 0.36, 0.035, rimBrush, 32));
        group.Children.Add(CreateTorusOnZ(faceCenter, 0.29, 0.035, hubBrush, side > 0 ? 1 : -1));
        group.Children.Add(CreateCylinderAlongZ(
            new Point3D(x, y, side * 1.48),
            0.12,
            0.04,
            hubBrush,
            24));
        for (var spoke = 0; spoke < 8; spoke++)
        {
            var angle = spoke * Math.PI / 4;
            var spokeX = x + Math.Cos(angle) * 0.19;
            var spokeY = y + Math.Sin(angle) * 0.19;
            group.Children.Add(CreateBoxModel(
                new Point3D(
                    spokeX - 0.025,
                    spokeY - 0.09,
                    Math.Min(side * 1.485, side * 1.51)),
                new Point3D(
                    spokeX + 0.025,
                    spokeY + 0.09,
                    Math.Max(side * 1.485, side * 1.51)),
                rimBrush));
        }

        return group;
    }

    private static Model3DGroup MergeGeometryModels(Model3DGroup source)
    {
        var batches = new Dictionary<MeshBatchKey, MeshGeometry3D>();
        foreach (var model in EnumerateGeometryModels(source))
        {
            if (model.Geometry is not MeshGeometry3D mesh
                || model.Material is not DiffuseMaterial { Brush: { } frontBrush })
            {
                continue;
            }

            var backBrush = (model.BackMaterial as DiffuseMaterial)?.Brush;
            var key = new MeshBatchKey(
                frontBrush,
                backBrush,
                mesh.Normals.Count == mesh.Positions.Count,
                mesh.TextureCoordinates.Count == mesh.Positions.Count);
            if (!batches.TryGetValue(key, out var combinedMesh))
            {
                combinedMesh = new MeshGeometry3D();
                batches.Add(key, combinedMesh);
            }

            AppendMesh(combinedMesh, mesh, key);
        }

        var result = new Model3DGroup();
        foreach (var (key, mesh) in batches)
        {
            if (mesh.CanFreeze)
            {
                mesh.Freeze();
            }

            var model = new GeometryModel3D(mesh, new DiffuseMaterial(key.FrontBrush));
            if (key.BackBrush is not null)
            {
                model.BackMaterial = new DiffuseMaterial(key.BackBrush);
            }

            result.Children.Add(model);
        }

        return result;
    }

    private static IEnumerable<GeometryModel3D> EnumerateGeometryModels(Model3D model)
    {
        if (model is GeometryModel3D geometryModel)
        {
            yield return geometryModel;
        }
        else if (model is Model3DGroup group)
        {
            foreach (var child in group.Children)
            {
                foreach (var childModel in EnumerateGeometryModels(child))
                {
                    yield return childModel;
                }
            }
        }
    }

    private static void AppendMesh(MeshGeometry3D target, MeshGeometry3D source, MeshBatchKey key)
    {
        var offset = target.Positions.Count;
        foreach (var position in source.Positions)
        {
            target.Positions.Add(position);
        }

        if (key.HasNormals)
        {
            foreach (var normal in source.Normals)
            {
                target.Normals.Add(normal);
            }
        }

        if (key.HasTextureCoordinates)
        {
            foreach (var coordinate in source.TextureCoordinates)
            {
                target.TextureCoordinates.Add(coordinate);
            }
        }

        foreach (var triangleIndex in source.TriangleIndices)
        {
            target.TriangleIndices.Add(triangleIndex + offset);
        }
    }

    private readonly record struct MeshBatchKey(
        Brush FrontBrush,
        Brush? BackBrush,
        bool HasNormals,
        bool HasTextureCoordinates);

    private static GeometryModel3D CreateWheelArch(double x, double y, double z, Brush brush)
    {
        var mesh = new MeshGeometry3D();
        const int segments = 20;
        for (var index = 0; index <= segments; index++)
        {
            var angle = Math.PI * index / segments;
            var innerRadius = 0.59;
            var outerRadius = 0.7;
            mesh.Positions.Add(new Point3D(
                x + Math.Cos(angle) * innerRadius,
                y + Math.Sin(angle) * innerRadius,
                z));
            mesh.Positions.Add(new Point3D(
                x + Math.Cos(angle) * outerRadius,
                y + Math.Sin(angle) * outerRadius,
                z));
        }

        for (var index = 0; index < segments; index++)
        {
            var first = index * 2;
            mesh.TriangleIndices.Add(first);
            mesh.TriangleIndices.Add(first + 1);
            mesh.TriangleIndices.Add(first + 3);
            mesh.TriangleIndices.Add(first);
            mesh.TriangleIndices.Add(first + 3);
            mesh.TriangleIndices.Add(first + 2);
        }

        return new GeometryModel3D(mesh, new DiffuseMaterial(brush))
        {
            BackMaterial = new DiffuseMaterial(brush)
        };
    }

    private static GeometryModel3D CreateCylinderAlongZ(
        Point3D center,
        double radius,
        double depth,
        Brush brush,
        int segments)
    {
        var mesh = new MeshGeometry3D();
        var frontZ = center.Z - depth / 2;
        var backZ = center.Z + depth / 2;
        for (var index = 0; index < segments; index++)
        {
            var angle = index * 2 * Math.PI / segments;
            var x = center.X + Math.Cos(angle) * radius;
            var y = center.Y + Math.Sin(angle) * radius;
            mesh.Positions.Add(new Point3D(x, y, frontZ));
            mesh.Positions.Add(new Point3D(x, y, backZ));
        }

        var frontCenter = mesh.Positions.Count;
        mesh.Positions.Add(new Point3D(center.X, center.Y, frontZ));
        var backCenter = mesh.Positions.Count;
        mesh.Positions.Add(new Point3D(center.X, center.Y, backZ));
        for (var index = 0; index < segments; index++)
        {
            var next = (index + 1) % segments;
            var currentFront = index * 2;
            var currentBack = currentFront + 1;
            var nextFront = next * 2;
            var nextBack = nextFront + 1;
            mesh.TriangleIndices.Add(currentFront);
            mesh.TriangleIndices.Add(currentBack);
            mesh.TriangleIndices.Add(nextBack);
            mesh.TriangleIndices.Add(currentFront);
            mesh.TriangleIndices.Add(nextBack);
            mesh.TriangleIndices.Add(nextFront);
            mesh.TriangleIndices.Add(frontCenter);
            mesh.TriangleIndices.Add(nextFront);
            mesh.TriangleIndices.Add(currentFront);
            mesh.TriangleIndices.Add(backCenter);
            mesh.TriangleIndices.Add(currentBack);
            mesh.TriangleIndices.Add(nextBack);
        }

        return new GeometryModel3D(mesh, new DiffuseMaterial(brush))
        {
            BackMaterial = new DiffuseMaterial(brush)
        };
    }

    private static GeometryModel3D CreateTorusOnZ(Point3D center, double radius, double tubeRadius, Brush brush, int side)
    {
        var mesh = new MeshGeometry3D();
        const int majorSegments = 32;
        const int minorSegments = 8;
        for (var major = 0; major <= majorSegments; major++)
        {
            var angle = major * 2 * Math.PI / majorSegments;
            for (var minor = 0; minor <= minorSegments; minor++)
            {
                var tubeAngle = minor * 2 * Math.PI / minorSegments;
                var ringRadius = radius + tubeRadius * Math.Cos(tubeAngle);
                mesh.Positions.Add(new Point3D(
                    center.X + ringRadius * Math.Cos(angle),
                    center.Y + ringRadius * Math.Sin(angle),
                    center.Z + side * tubeRadius * Math.Sin(tubeAngle)));
            }
        }

        for (var major = 0; major < majorSegments; major++)
        {
            for (var minor = 0; minor < minorSegments; minor++)
            {
                var first = major * (minorSegments + 1) + minor;
                var nextRing = first + minorSegments + 1;
                mesh.TriangleIndices.Add(first);
                mesh.TriangleIndices.Add(nextRing);
                mesh.TriangleIndices.Add(first + 1);
                mesh.TriangleIndices.Add(first + 1);
                mesh.TriangleIndices.Add(nextRing);
                mesh.TriangleIndices.Add(nextRing + 1);
            }
        }

        return new GeometryModel3D(mesh, new DiffuseMaterial(brush))
        {
            BackMaterial = new DiffuseMaterial(brush)
        };
    }

    private static GeometryModel3D CreateTexturedQuad(
        Point3D bottomLeft,
        Point3D bottomRight,
        Point3D topRight,
        Point3D topLeft,
        Brush brush)
    {
        var mesh = new MeshGeometry3D();
        mesh.Positions.Add(bottomLeft);
        mesh.Positions.Add(bottomRight);
        mesh.Positions.Add(topRight);
        mesh.Positions.Add(topLeft);
        mesh.TextureCoordinates.Add(new Point(0, 1));
        mesh.TextureCoordinates.Add(new Point(1, 1));
        mesh.TextureCoordinates.Add(new Point(1, 0));
        mesh.TextureCoordinates.Add(new Point(0, 0));
        mesh.TriangleIndices.Add(0);
        mesh.TriangleIndices.Add(1);
        mesh.TriangleIndices.Add(2);
        mesh.TriangleIndices.Add(0);
        mesh.TriangleIndices.Add(2);
        mesh.TriangleIndices.Add(3);
        var material = new DiffuseMaterial(brush);
        return new GeometryModel3D(mesh, material) { BackMaterial = material };
    }

    private static DrawingBrush CreateAgencyLogoBrush()
    {
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
        {
            context.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromRgb(0x0B, 0x17, 0x30)),
                null,
                new Rect(0, 0, 500, 110),
                14,
                14);
            context.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6)),
                null,
                new Rect(12, 12, 86, 86),
                12,
                12);
            DrawLogoPolygon(context, "#0750B6", new Point(14, 36), new Point(52, 57), new Point(52, 75), new Point(14, 54));
            DrawLogoPolygon(context, "#0878E8", new Point(52, 57), new Point(91, 36), new Point(91, 54), new Point(52, 75));
            DrawLogoPolygon(context, "#69D4FF", new Point(52, 18), new Point(91, 38), new Point(72, 38), new Point(52, 28));
            DrawLogoPolygon(context, "#159BFF", new Point(91, 38), new Point(52, 58), new Point(52, 48), new Point(72, 38));
            DrawLogoPolygon(context, "#168FFF", new Point(52, 58), new Point(14, 38), new Point(33, 38), new Point(52, 48));
            DrawLogoPolygon(context, "#8CE2FF", new Point(14, 38), new Point(52, 18), new Point(52, 28), new Point(33, 38));
            DrawLogoText(context, "ISSHIN", 118, 26, 34, Colors.White, bold: true);
            DrawLogoText(context, "ASSHINA  ·  TRANSPORT", 120, 70, 16, Color.FromRgb(0xBF, 0xDB, 0xFE));
        }

        return new DrawingBrush(drawing)
        {
            Viewbox = new Rect(0, 0, 500, 110),
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, 0, 1, 1),
            ViewportUnits = BrushMappingMode.RelativeToBoundingBox,
            Stretch = Stretch.Fill
        };
    }

    private static void DrawLogoPolygon(DrawingContext context, string color, params Point[] points)
    {
        var geometry = new StreamGeometry();
        using (var geometryContext = geometry.Open())
        {
            geometryContext.BeginFigure(points[0], isFilled: true, isClosed: true);
            geometryContext.PolyLineTo(points.Skip(1).ToArray(), isStroked: false, isSmoothJoin: true);
        }

        context.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)), null, geometry);
    }

    private static void DrawLogoText(
        DrawingContext context,
        string text,
        double x,
        double y,
        double size,
        Color color,
        bool bold = false)
    {
        var formattedText = new FormattedText(
            text,
            CultureInfo.GetCultureInfo("fr-FR"),
            FlowDirection.LeftToRight,
            new Typeface(
                new FontFamily("Segoe UI"),
                FontStyles.Normal,
                bold ? FontWeights.Bold : FontWeights.SemiBold,
                FontStretches.Normal),
            size,
            new SolidColorBrush(color),
            1.0);
        context.DrawText(formattedText, new Point(x, y));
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

        return new GeometryModel3D(mesh, new DiffuseMaterial(brush));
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
            ApplyResponsiveLayout();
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

    private void StartBusAnimation()
    {
        _busRotation.BeginAnimation(
            AxisAngleRotation3D.AngleProperty,
            new DoubleAnimation(-18, 342, TimeSpan.FromSeconds(16))
            {
                RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
            },
            HandoffBehavior.SnapshotAndReplace);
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
        if (!viewModel.CanSellTickets)
        {
            SeatMap.Visibility = Visibility.Collapsed;
            SeatMapHint.Visibility = Visibility.Visible;
            SeatMapHint.Text = "Sélectionnez un départ pour afficher le plan.";
            viewModel.SelectedSeatNumber = null;
            return;
        }

        if (viewModel.SelectedSaleDeparture is not { } departure)
        {
            SeatMap.Visibility = Visibility.Collapsed;
            SeatMapHint.Visibility = Visibility.Visible;
            SeatMapHint.Text = viewModel.SaleDepartures.Count == 0
                ? "Aucun départ configuré. Ajoutez un bus, un trajet et un départ dans la gestion de flotte."
                : "Sélectionnez un départ pour afficher le plan.";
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

    private void OnSaleDeparturesChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        RefreshSeatMap();

    private static int? ParseSeatNumber(string? seatNumber) =>
        seatNumber is { Length: > 1 }
        && int.TryParse(seatNumber.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
}
