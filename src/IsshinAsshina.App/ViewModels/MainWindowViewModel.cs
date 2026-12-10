using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Runtime.CompilerServices;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IsshinAsshina.App.ViewModels;

public sealed record DashboardPeriodOption(int Days, string DisplayName);
public sealed record TicketCategoryOption(TicketCategory Category, string DisplayName);
public sealed record PaymentMethodOption(PaymentMethod Method, string DisplayName);
public sealed record AccountRoleOption(UserRole Role, string DisplayName);

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly ILogger<MainWindowViewModel> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IUserSessionService _sessionService;
    private bool _requiresSetup;
    private string _username = string.Empty;
    private string _statusMessage = string.Empty;
    private UserSession? _session;
    private bool _isBusy;
    private string _busRegistrationInput = string.Empty;
    private string _busCapacityInput = "40";
    private string _routeOriginInput = string.Empty;
    private string _routeDestinationInput = string.Empty;
    private string _routeDurationInput = "120";
    private string _routeOriginLatitudeInput = string.Empty;
    private string _routeOriginLongitudeInput = string.Empty;
    private string _routeDestinationLatitudeInput = string.Empty;
    private string _routeDestinationLongitudeInput = string.Empty;
    private string _travelClassNameInput = string.Empty;
    private string _travelClassBaseFareInput = "5000";
    private string _travelClassBaggageInput = "0";
    private string _travelClassPromotionDiscountInput = string.Empty;
    private string _travelClassPromotionStartsInput = string.Empty;
    private string _travelClassPromotionEndsInput = string.Empty;
    private TicketCategory _travelClassCategoryInput;
    private string _departureAtInput = string.Empty;
    private string _busMaintenanceDueInput = string.Empty;
    private BusListItem? _selectedBus;
    private RouteListItem? _selectedRoute;
    private TravelClassListItem? _selectedTravelClass;
    private DepartureListItem? _selectedSaleDeparture;
    private ReservationListItem? _selectedReservation;
    private string _passengerHistorySearch = string.Empty;
    private string _passengerNameInput = string.Empty;
    private string _invoiceEmailInput = string.Empty;
    private string _administratorEmailInput = string.Empty;
    private string _paymentAmountInput = string.Empty;
    private string _refundAmountInput = string.Empty;
    private PaymentMethod _selectedPaymentMethod = PaymentMethod.Cash;
    private string _loyaltyProfileDisplay = string.Empty;
    private string _boardingTicketCodeInput = string.Empty;
    private string? _selectedSeatNumber;
    private string _assistantQuestion = string.Empty;
    private string _assistantResponse = "Demandez à l'assistant des informations agrégées sur les départs, le remplissage ou les revenus.";
    private bool _isAssistantThinking;
    private bool _isAssistantAvailable;
    private bool _isDashboardLoading;
    private bool _dashboardRefreshRequested;
    private bool _isRefreshingSeatPlan;
    private int _dashboardPeriodDays = 30;
    private Guid? _selectedDashboardRouteId;
    private Guid? _selectedSaleTravelClassId;
    private string _dashboardStatusMessage = string.Empty;
    private string _dailyAiReportStatus = string.Empty;
    private bool _isDailyAiReportLoading;
    private DateTimeOffset? _dailyAiReportGeneratedAtUtc;
    private DateOnly? _dailyAiReportDate;
    private DailyAiReport? _dailyAiReport;
    private decimal? _dashboardRevenue;
    private int _departuresToday;
    private int _activeReservationCount;
    private decimal _occupancyPercentage;
    private DashboardSnapshot? _dashboardSnapshot;
    private string _newAccountUsername = string.Empty;
    private string _newAccountEmail = string.Empty;
    private string _newAccountPassword = string.Empty;
    private string _newAccountConfirmation = string.Empty;
    private UserRole _newAccountRole = UserRole.Cashier;
    private ManagedAccount? _selectedAccount;
    private string _editingAccountUsername = string.Empty;
    private string _editingAccountEmail = string.Empty;
    private string _editingAccountPassword = string.Empty;
    private string _editingAccountPasswordConfirmation = string.Empty;
    private UserRole _editingAccountRole = UserRole.Cashier;
    private bool _isEditingAccount;

    public MainWindowViewModel(
        IServiceScopeFactory scopeFactory,
        IUserSessionService sessionService,
        ILogger<MainWindowViewModel> logger)
    {
        _scopeFactory = scopeFactory;
        _sessionService = sessionService;
        _logger = logger;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool RequiresSetup
    {
        get => _requiresSetup;
        private set => SetProperty(ref _requiresSetup, value);
    }

    public bool IsLoginVisible => !RequiresSetup && !IsAuthenticated;
    public bool IsAuthenticated => _session is not null;
    public bool CanManageFleet => _session?.Role == UserRole.Administrator;
    public bool CanManageReservations => _session?.Role is UserRole.Administrator or UserRole.Cashier or UserRole.Controller;
    public bool CanSellTickets => _session?.Role is UserRole.Administrator or UserRole.Cashier;
    public bool CanManageReservationPayments => _session?.Role is UserRole.Administrator or UserRole.Cashier;
    public bool CanSearchPassengerHistory => _session?.Role is UserRole.Administrator or UserRole.Cashier;
    public bool CanRefundSelectedReservation =>
        CanManageReservationPayments
        && SelectedReservation is { Status: ReservationStatus.Paid, FareAmount: > 0 } reservation
        && reservation.RefundAmount < reservation.AmountPaid;
    public bool CanBoardPassengers => _session?.Role is UserRole.Administrator or UserRole.Controller;
    public bool CanManageAccounts => _session?.Role == UserRole.Administrator;
    public bool CanEditSelectedAccount =>
        CanManageAccounts
        && SelectedAccount is { IsActive: true };
    public bool CanChangeSelectedAccountStatus =>
        CanManageAccounts
        && SelectedAccount is not null
        && SelectedAccount.Id != _session?.UserId;
    public bool CanChangeSelectedAccountRole =>
        CanEditSelectedAccount && SelectedAccount?.Id != _session?.UserId;
    public bool IsEditingAccount
    {
        get => _isEditingAccount;
        private set => SetProperty(ref _isEditingAccount, value);
    }
    public ManagedAccount? SelectedAccount
    {
        get => _selectedAccount;
        set
        {
            if (SetProperty(ref _selectedAccount, value))
            {
                EditingAccountUsername = value?.Username ?? string.Empty;
                EditingAccountEmail = value?.Email ?? string.Empty;
                EditingAccountRole = value?.Role ?? UserRole.Cashier;
                EditingAccountPassword = string.Empty;
                EditingAccountPasswordConfirmation = string.Empty;
                IsEditingAccount = false;
                OnPropertyChanged(nameof(CanEditSelectedAccount));
                OnPropertyChanged(nameof(CanChangeSelectedAccountStatus));
                OnPropertyChanged(nameof(CanChangeSelectedAccountRole));
                OnPropertyChanged(nameof(SelectedAccountStatusAction));
            }
        }
    }
    public string SelectedAccountStatusAction => SelectedAccount?.IsActive == true ? "Supprimer le compte" : "Réactiver le compte";
    public string EditingAccountUsername
    {
        get => _editingAccountUsername;
        set => SetProperty(ref _editingAccountUsername, value);
    }
    public string EditingAccountEmail
    {
        get => _editingAccountEmail;
        set => SetProperty(ref _editingAccountEmail, value);
    }
    public string EditingAccountPassword
    {
        get => _editingAccountPassword;
        set => SetProperty(ref _editingAccountPassword, value);
    }
    public string EditingAccountPasswordConfirmation
    {
        get => _editingAccountPasswordConfirmation;
        set => SetProperty(ref _editingAccountPasswordConfirmation, value);
    }
    public UserRole EditingAccountRole
    {
        get => _editingAccountRole;
        set => SetProperty(ref _editingAccountRole, value);
    }
    public ObservableCollection<ManagedAccount> Accounts { get; } = [];
    public IReadOnlyList<AccountRoleOption> AccountRoleOptions { get; } =
    [
        new(UserRole.Administrator, "Administrateur"),
        new(UserRole.Cashier, "Caissier"),
        new(UserRole.Controller, "Contrôleur")
    ];
    public bool CanViewAuditHistory => _session?.Role == UserRole.Administrator;
    public string BoardingTicketCodeInput
    {
        get => _boardingTicketCodeInput;
        set => SetProperty(ref _boardingTicketCodeInput, value);
    }
    public string LoyaltyProfileDisplay
    {
        get => _loyaltyProfileDisplay;
        private set => SetProperty(ref _loyaltyProfileDisplay, value);
    }
    public string NewAccountUsername
    {
        get => _newAccountUsername;
        set => SetProperty(ref _newAccountUsername, value);
    }
    public string NewAccountEmail
    {
        get => _newAccountEmail;
        set => SetProperty(ref _newAccountEmail, value);
    }
    public string NewAccountPassword
    {
        get => _newAccountPassword;
        set => SetProperty(ref _newAccountPassword, value);
    }
    public string NewAccountConfirmation
    {
        get => _newAccountConfirmation;
        set => SetProperty(ref _newAccountConfirmation, value);
    }
    public UserRole NewAccountRole
    {
        get => _newAccountRole;
        set => SetProperty(ref _newAccountRole, value);
    }
    public ObservableCollection<BusListItem> Buses { get; } = [];
    public ObservableCollection<TravelClassListItem> TravelClasses { get; } = [];
    public ObservableCollection<RouteListItem> Routes { get; } = [];
    public ObservableCollection<DepartureListItem> Departures { get; } = [];
    public ObservableCollection<DepartureListItem> SaleDepartures { get; } = [];
    public ObservableCollection<string> AvailableSeatNumbers { get; } = [];
    public ObservableCollection<ReservationListItem> Reservations { get; } = [];
    public ObservableCollection<DepartureWaitlistItem> WaitlistEntries { get; } = [];
    public ObservableCollection<AuditHistoryItem> AuditHistory { get; } = [];
    public ObservableCollection<PassengerHistoryItem> PassengerHistory { get; } = [];
    public ObservableCollection<DepartureNotification> DepartureNotifications { get; } = [];
    public ObservableCollection<TravelClassListItem> SaleTravelClasses { get; } = [];
    public ObservableCollection<DashboardRevenuePoint> RevenueHistory { get; } = [];
    public ObservableCollection<DashboardTravelClassSales> TopTravelClasses { get; } = [];
    public ObservableCollection<DashboardAnomaly> DashboardAnomalies { get; } = [];
    public ObservableCollection<DashboardRouteFilter> DashboardRoutes { get; } = [];
    public IReadOnlyList<TicketCategoryOption> TicketCategoryOptions { get; } =
    [
        new(TicketCategory.Standard, "Simple"),
        new(TicketCategory.Vip, "VIP"),
        new(TicketCategory.Child, "Enfant")
    ];
    public IReadOnlyList<PaymentMethodOption> PaymentMethodOptions { get; } =
    [
        new(PaymentMethod.Cash, "Espèces"),
        new(PaymentMethod.MobileMoney, "Mobile money"),
        new(PaymentMethod.BankTransfer, "Virement"),
        new(PaymentMethod.Card, "Carte")
    ];

    public string PaymentAmountInput
    {
        get => _paymentAmountInput;
        set => SetProperty(ref _paymentAmountInput, value);
    }

    public string RefundAmountInput
    {
        get => _refundAmountInput;
        set => SetProperty(ref _refundAmountInput, value);
    }

    public PaymentMethod SelectedPaymentMethod
    {
        get => _selectedPaymentMethod;
        set => SetProperty(ref _selectedPaymentMethod, value);
    }
    public IReadOnlyList<DashboardPeriodOption> DashboardPeriodOptions { get; } =
    [
        new(7, "7 derniers jours"),
        new(30, "30 derniers jours"),
        new(90, "90 derniers jours")
    ];

    public int DashboardPeriodDays
    {
        get => _dashboardPeriodDays;
        set => SetProperty(ref _dashboardPeriodDays, value);
    }

    public Guid? SelectedDashboardRouteId
    {
        get => _selectedDashboardRouteId;
        set => SetProperty(ref _selectedDashboardRouteId, value);
    }

    public Guid? SelectedSaleTravelClassId
    {
        get => _selectedSaleTravelClassId;
        set => SetProperty(ref _selectedSaleTravelClassId, value);
    }

    public string DashboardStatusMessage
    {
        get => _dashboardStatusMessage;
        private set => SetProperty(ref _dashboardStatusMessage, value);
    }

    public ObservableCollection<DailyAiReportSection> DailyAiReportSections { get; } = [];
    public bool HasDailyAiReport => _dailyAiReport is not null;
    public string DailyAiReportEmailStatus => _dailyAiReport?.EmailSentAtUtc is { } sentAt
        ? $"Envoyé aux administrateurs le {sentAt.ToLocalTime():dd/MM/yyyy à HH:mm}."
        : "Envoi en attente; vérifiez qu'un administrateur actif a une adresse courriel enregistrée et que le SMTP du serveur est fonctionnel. Le serveur réessaiera automatiquement.";

    public string DailyAiReportStatus
    {
        get => _dailyAiReportStatus;
        private set => SetProperty(ref _dailyAiReportStatus, value);
    }

    public string DailyAiReportGeneratedAtDisplay => _dailyAiReportGeneratedAtUtc is { } generatedAt
        ? $"Rapport du {_dailyAiReportDate:dd/MM/yyyy} · généré le {generatedAt.ToLocalTime():dd/MM/yyyy à HH:mm}"
        : "Rapport quotidien généré automatiquement par l'IA sur le serveur.";

    public bool IsDailyAiReportLoading
    {
        get => _isDailyAiReportLoading;
        private set => SetProperty(ref _isDailyAiReportLoading, value);
    }

    public string DashboardRevenueDisplay => _dashboardRevenue is { } revenue
        ? $"{revenue:N0} FCFA"
        : "—";

    public string DeparturesTodayDisplay => _departuresToday.ToString(CultureInfo.CurrentCulture);
    public string ActiveReservationCountDisplay => _activeReservationCount.ToString(CultureInfo.CurrentCulture);
    public string OccupancyDisplay => $"{_occupancyPercentage:N1} %";

    public bool IsAssistantAvailable
    {
        get => _isAssistantAvailable;
        private set
        {
            if (SetProperty(ref _isAssistantAvailable, value))
            {
                OnPropertyChanged(nameof(AssistantAvailabilityMessage));
            }
        }
    }

    public string AssistantAvailabilityMessage => IsAssistantAvailable
        ? $"Ollama ({OllamaAgencyAssistant.RequiredModel}) est actif sur ce poste."
        : $"Ollama ({OllamaAgencyAssistant.RequiredModel}) est requis. Démarrez le service local.";

    public bool IsDashboardLoading
    {
        get => _isDashboardLoading;
        private set => SetProperty(ref _isDashboardLoading, value);
    }

    public BusListItem? SelectedBus
    {
        get => _selectedBus;
        set
        {
            if (SetProperty(ref _selectedBus, value))
            {
                BusMaintenanceDueInput = value?.MaintenanceDueAtUtc?.ToLocalTime().ToString("yyyy-MM-dd") ?? string.Empty;
            }
        }
    }

    public string BusMaintenanceDueInput
    {
        get => _busMaintenanceDueInput;
        set => SetProperty(ref _busMaintenanceDueInput, value);
    }

    public RouteListItem? SelectedRoute
    {
        get => _selectedRoute;
        set => SetProperty(ref _selectedRoute, value);
    }

    public TravelClassListItem? SelectedTravelClass
    {
        get => _selectedTravelClass;
        set
        {
            if (SetProperty(ref _selectedTravelClass, value) && value is not null)
            {
                TravelClassNameInput = value.Name;
                TravelClassBaseFareInput = value.BaseFare.ToString(CultureInfo.CurrentCulture);
                TravelClassCategoryInput = value.Category;
                TravelClassBaggageInput = value.IncludedBaggageKg.ToString(CultureInfo.InvariantCulture);
                TravelClassPromotionDiscountInput =
                    value.PromotionDiscountPercent?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                TravelClassPromotionStartsInput =
                    value.PromotionStartsAtUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? string.Empty;
                TravelClassPromotionEndsInput =
                    value.PromotionEndsAtUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? string.Empty;
            }
        }
    }

    public TicketCategory TravelClassCategoryInput
    {
        get => _travelClassCategoryInput;
        set => SetProperty(ref _travelClassCategoryInput, value);
    }

    public DepartureListItem? SelectedSaleDeparture
    {
        get => _selectedSaleDeparture;
        set
        {
            if (SetProperty(ref _selectedSaleDeparture, value))
            {
                if (!_isRefreshingSeatPlan)
                {
                    _ = LoadSelectedDepartureAsync();
                }
            }
        }
    }

    public ReservationListItem? SelectedReservation
    {
        get => _selectedReservation;
        set
        {
            if (SetProperty(ref _selectedReservation, value))
            {
                OnPropertyChanged(nameof(CanRefundSelectedReservation));
                PaymentAmountInput = value is null
                    ? string.Empty
                    : Math.Max(0, value.FareAmount - value.AmountPaid).ToString(CultureInfo.CurrentCulture);
                RefundAmountInput = value is null || value.AmountPaid <= value.RefundAmount
                    ? string.Empty
                    : Math.Max(0, value.AmountPaid - value.RefundAmount).ToString(CultureInfo.CurrentCulture);
            }
        }
    }

    public string PassengerHistorySearch
    {
        get => _passengerHistorySearch;
        set => SetProperty(ref _passengerHistorySearch, value);
    }

    public string PassengerNameInput
    {
        get => _passengerNameInput;
        set => SetProperty(ref _passengerNameInput, value);
    }

    public string InvoiceEmailInput
    {
        get => _invoiceEmailInput;
        set => SetProperty(ref _invoiceEmailInput, value);
    }

    public string AdministratorEmailInput
    {
        get => _administratorEmailInput;
        set => SetProperty(ref _administratorEmailInput, value);
    }

    public string TravelClassPromotionDiscountInput
    {
        get => _travelClassPromotionDiscountInput;
        set => SetProperty(ref _travelClassPromotionDiscountInput, value);
    }

    public string TravelClassPromotionStartsInput
    {
        get => _travelClassPromotionStartsInput;
        set => SetProperty(ref _travelClassPromotionStartsInput, value);
    }

    public string TravelClassPromotionEndsInput
    {
        get => _travelClassPromotionEndsInput;
        set => SetProperty(ref _travelClassPromotionEndsInput, value);
    }

    public string? SelectedSeatNumber
    {
        get => _selectedSeatNumber;
        set => SetProperty(ref _selectedSeatNumber, value);
    }

    public string AssistantQuestion
    {
        get => _assistantQuestion;
        set => SetProperty(ref _assistantQuestion, value);
    }

    public string AssistantResponse
    {
        get => _assistantResponse;
        private set => SetProperty(ref _assistantResponse, value);
    }

    public bool IsAssistantThinking
    {
        get => _isAssistantThinking;
        private set
        {
            if (SetProperty(ref _isAssistantThinking, value))
            {
                OnPropertyChanged(nameof(IsNotAssistantThinking));
            }
        }
    }

    public bool IsNotAssistantThinking => !IsAssistantThinking;

    public string BusRegistrationInput
    {
        get => _busRegistrationInput;
        set => SetProperty(ref _busRegistrationInput, value);
    }

    public string BusCapacityInput
    {
        get => _busCapacityInput;
        set => SetProperty(ref _busCapacityInput, value);
    }

    public string RouteOriginInput
    {
        get => _routeOriginInput;
        set => SetProperty(ref _routeOriginInput, value);
    }

    public string RouteDestinationInput
    {
        get => _routeDestinationInput;
        set => SetProperty(ref _routeDestinationInput, value);
    }

    public string RouteDurationInput
    {
        get => _routeDurationInput;
        set => SetProperty(ref _routeDurationInput, value);
    }

    public string RouteOriginLatitudeInput
    {
        get => _routeOriginLatitudeInput;
        set => SetProperty(ref _routeOriginLatitudeInput, value);
    }

    public string RouteOriginLongitudeInput
    {
        get => _routeOriginLongitudeInput;
        set => SetProperty(ref _routeOriginLongitudeInput, value);
    }

    public string RouteDestinationLatitudeInput
    {
        get => _routeDestinationLatitudeInput;
        set => SetProperty(ref _routeDestinationLatitudeInput, value);
    }

    public string RouteDestinationLongitudeInput
    {
        get => _routeDestinationLongitudeInput;
        set => SetProperty(ref _routeDestinationLongitudeInput, value);
    }

    public string TravelClassNameInput
    {
        get => _travelClassNameInput;
        set => SetProperty(ref _travelClassNameInput, value);
    }

    public string TravelClassBaseFareInput
    {
        get => _travelClassBaseFareInput;
        set => SetProperty(ref _travelClassBaseFareInput, value);
    }

    public string TravelClassBaggageInput
    {
        get => _travelClassBaggageInput;
        set => SetProperty(ref _travelClassBaggageInput, value);
    }

    public string DepartureAtInput
    {
        get => _departureAtInput;
        set => SetProperty(ref _departureAtInput, value);
    }

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (SetProperty(ref _statusMessage, value))
            {
                OnPropertyChanged(nameof(HasStatusMessage));
            }
        }
    }

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    public string CurrentUserDisplay => _session is null
        ? string.Empty
        : $"{_session.Username} — {GetRoleDisplayName(_session.Role)}";

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsNotBusy));
            }
        }
    }

    public bool IsNotBusy => !IsBusy;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var setupService = scope.ServiceProvider.GetRequiredService<IFirstRunSetupService>();
            RequiresSetup = await setupService.IsSetupRequiredAsync(cancellationToken);
            StatusMessage = RequiresSetup
                ? "Créez le compte administrateur initial. Aucun mot de passe par défaut n'est configuré."
                : string.Empty;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de déterminer l'état de configuration initiale.");
            throw;
        }
    }

    public async Task CreateAdministratorAsync(
        string email,
        string password,
        string confirmation,
        CancellationToken cancellationToken = default)
    {
        if (IsBusy)
        {
            return;
        }

        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            StatusMessage = "Les deux mots de passe ne correspondent pas.";
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var setupService = scope.ServiceProvider.GetRequiredService<IFirstRunSetupService>();
            var created = await setupService.CreateInitialAdministratorAsync(
                Username,
                password,
                email,
                cancellationToken);

            if (!created)
            {
                RequiresSetup = false;
                StatusMessage = "La configuration initiale est déjà terminée. Connectez-vous.";
                return;
            }

            RequiresSetup = false;
            StatusMessage = "Compte administrateur créé. Vous pouvez maintenant vous connecter.";
        }
        catch (ArgumentException)
        {
            StatusMessage = "Vérifiez le nom d'utilisateur, l'adresse e-mail et le mot de passe d'au moins 12 caractères.";
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.BadRequest)
        {
            StatusMessage = "Le serveur a refusé les informations : vérifiez le nom, l'adresse e-mail et le mot de passe d'au moins 12 caractères.";
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
        {
            RequiresSetup = false;
            StatusMessage = "La configuration initiale est déjà terminée. Connectez-vous.";
        }
        catch (HttpRequestException exception) when (exception.StatusCode is { } statusCode)
        {
            _logger.LogWarning(exception, "Le serveur a refusé la création du compte administrateur avec le statut {StatusCode}.", statusCode);
            StatusMessage = $"Le serveur a répondu avec le statut HTTP {(int)statusCode}. Vérifiez son état puis réessayez.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "La création du compte administrateur initial a échoué.");
            StatusMessage = "La création du compte a échoué. Vérifiez la connexion au serveur central et réessayez.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task LoginAsync(string password, CancellationToken cancellationToken = default)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();
            var result = await authService.AuthenticateAsync(Username, password, cancellationToken);
            if (!result.IsAuthenticated)
            {
                StatusMessage = "Identifiants incorrects ou compte temporairement indisponible.";
                return;
            }

            _sessionService.Start(result);
            _session = _sessionService.Current;
            OnPropertyChanged(nameof(IsAuthenticated));
            OnPropertyChanged(nameof(IsLoginVisible));
            OnPropertyChanged(nameof(CanManageFleet));
            OnPropertyChanged(nameof(CanManageReservations));
            OnPropertyChanged(nameof(CanSellTickets));
            OnPropertyChanged(nameof(CanManageReservationPayments));
            OnPropertyChanged(nameof(CanSearchPassengerHistory));
            OnPropertyChanged(nameof(CanBoardPassengers));
            OnPropertyChanged(nameof(CanManageAccounts));
            OnPropertyChanged(nameof(CanEditSelectedAccount));
            OnPropertyChanged(nameof(CanChangeSelectedAccountStatus));
            OnPropertyChanged(nameof(CanChangeSelectedAccountRole));
            OnPropertyChanged(nameof(CurrentUserDisplay));
            StatusMessage = string.Empty;
            await LoadFleetAsync(cancellationToken);
            await LoadReservationsAsync(cancellationToken);
            await LoadDashboardAsync(cancellationToken);
            if (CanManageAccounts)
            {
                await LoadAccountsAsync(cancellationToken);
            }
            if (CanManageFleet)
            {
                await LoadDailyAiReportAsync(cancellationToken);
            }
            await RefreshAssistantAvailabilityAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Une erreur est survenue lors de la connexion.");
            StatusMessage = "La connexion a échoué. Vérifiez la connexion au serveur central et réessayez.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void Logout()
    {
        _sessionService.End();
        _session = null;
        OnPropertyChanged(nameof(IsAuthenticated));
        OnPropertyChanged(nameof(IsLoginVisible));
        OnPropertyChanged(nameof(CanManageFleet));
        OnPropertyChanged(nameof(CanManageReservations));
        OnPropertyChanged(nameof(CanSellTickets));
        OnPropertyChanged(nameof(CanManageReservationPayments));
        OnPropertyChanged(nameof(CanSearchPassengerHistory));
        OnPropertyChanged(nameof(CanBoardPassengers));
        OnPropertyChanged(nameof(CanManageAccounts));
        OnPropertyChanged(nameof(CanEditSelectedAccount));
        OnPropertyChanged(nameof(CanChangeSelectedAccountStatus));
        OnPropertyChanged(nameof(CanChangeSelectedAccountRole));
        OnPropertyChanged(nameof(CurrentUserDisplay));
        StatusMessage = "Session fermée.";
        Accounts.Clear();
        SelectedAccount = null;
        Buses.Clear();
        TravelClasses.Clear();
        Routes.Clear();
        Departures.Clear();
        SaleDepartures.Clear();
        AvailableSeatNumbers.Clear();
        Reservations.Clear();
        WaitlistEntries.Clear();
        AuditHistory.Clear();
        SelectedReservation = null;
        SelectedSaleDeparture = null;
        PassengerHistory.Clear();
        DepartureNotifications.Clear();
        ClearDashboardData();
    }

    public async Task CreateAccountAsync(CancellationToken cancellationToken = default)
    {
        if (IsBusy)
        {
            return;
        }

        if (!string.Equals(NewAccountPassword, NewAccountConfirmation, StringComparison.Ordinal))
        {
            StatusMessage = "Les deux mots de passe ne correspondent pas.";
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var accountService = scope.ServiceProvider.GetRequiredService<IAccountManagementService>();
            var created = await accountService.CreateAsync(
                NewAccountUsername,
                NewAccountPassword,
                NewAccountEmail,
                NewAccountRole,
                cancellationToken);

            StatusMessage = created
                ? $"Compte {GetRoleDisplayName(NewAccountRole)} créé pour {NewAccountUsername.Trim()}."
                : "Création refusée : compte déjà existant ou utilisateur non autorisé.";

            if (created)
            {
                NewAccountUsername = string.Empty;
                NewAccountEmail = string.Empty;
                NewAccountPassword = string.Empty;
                NewAccountConfirmation = string.Empty;
                await LoadAccountsAsync(cancellationToken);
            }
        }
        catch (ArgumentException)
        {
            StatusMessage = "Vérifiez le nom d'utilisateur, l'adresse e-mail et le mot de passe d'au moins 12 caractères.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "La création d'un compte utilisateur a échoué.");
            StatusMessage = "La création du compte a échoué.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void BeginEditSelectedAccount()
    {
        if (CanEditSelectedAccount)
        {
            IsEditingAccount = true;
        }
    }

    public void CancelAccountEdit()
    {
        SelectedAccount = null;
    }

    public async Task SaveAccountEditAsync(CancellationToken cancellationToken = default)
    {
        if (IsBusy || !CanEditSelectedAccount || SelectedAccount is not { } selectedAccount)
        {
            return;
        }

        if ((!string.IsNullOrEmpty(EditingAccountPassword)
             || !string.IsNullOrEmpty(EditingAccountPasswordConfirmation))
            && !string.Equals(
                EditingAccountPassword,
                EditingAccountPasswordConfirmation,
                StringComparison.Ordinal))
        {
            StatusMessage = "Les deux nouveaux mots de passe ne correspondent pas.";
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var accountService = scope.ServiceProvider.GetRequiredService<IAccountManagementService>();
            var isCurrentAccount = selectedAccount.Id == _session?.UserId;
            var mustReconnect = isCurrentAccount
                && (EditingAccountPassword.Length > 0
                    || !string.Equals(
                        selectedAccount.Username,
                        EditingAccountUsername.Trim(),
                        StringComparison.Ordinal));
            var updated = await accountService.UpdateAsync(
                selectedAccount.Id,
                EditingAccountUsername,
                EditingAccountEmail,
                EditingAccountRole,
                string.IsNullOrEmpty(EditingAccountPassword) ? null : EditingAccountPassword,
                cancellationToken);
            if (!updated)
            {
                StatusMessage = "Modification refusée : vérifiez le compte, le nom d'utilisateur et le rôle administrateur.";
                return;
            }

            if (mustReconnect)
            {
                Logout();
                StatusMessage = "Compte modifié. Reconnectez-vous avec vos nouvelles informations.";
                return;
            }

            await LoadAccountsAsync(cancellationToken, selectedAccount.Id);
            IsEditingAccount = false;
            StatusMessage = "Compte mis à jour. Si son rôle ou son mot de passe a changé, sa prochaine action demandera une reconnexion.";
        }
        catch (ArgumentException)
        {
            StatusMessage = "Vérifiez le nom d'utilisateur, l'adresse e-mail et le nouveau mot de passe (12 caractères minimum).";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre session administrateur a expiré.";
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Unauthorized)
        {
            Logout();
            StatusMessage = "Votre session administrateur a expiré.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "La modification d'un compte utilisateur a échoué.");
            StatusMessage = "Le compte n'a pas pu être modifié. Vérifiez la connexion au serveur.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task SetSelectedAccountActiveAsync(CancellationToken cancellationToken = default)
    {
        if (IsBusy || !CanChangeSelectedAccountStatus || SelectedAccount is not { } selectedAccount)
        {
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var accountService = scope.ServiceProvider.GetRequiredService<IAccountManagementService>();
            var isActive = !selectedAccount.IsActive;
            if (!await accountService.SetActiveAsync(selectedAccount.Id, isActive, cancellationToken))
            {
                StatusMessage = isActive
                    ? "Le compte n'a pas pu être réactivé."
                    : "Suppression refusée : un administrateur doit rester actif.";
                return;
            }

            await LoadAccountsAsync(cancellationToken, selectedAccount.Id);
            StatusMessage = isActive
                ? "Compte réactivé."
                : "Compte supprimé et désactivé. Son historique est conservé.";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre session administrateur a expiré.";
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Unauthorized)
        {
            Logout();
            StatusMessage = "Votre session administrateur a expiré.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Le statut d'un compte utilisateur n'a pas pu être modifié.");
            StatusMessage = "Le compte n'a pas pu être modifié. Vérifiez la connexion au serveur.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadAccountsAsync(
        CancellationToken cancellationToken,
        Guid? selectedAccountId = null)
    {
        using var scope = _scopeFactory.CreateScope();
        var accountService = scope.ServiceProvider.GetRequiredService<IAccountManagementService>();
        var accounts = await accountService.GetAccountsAsync(cancellationToken);
        Accounts.Clear();
        foreach (var account in accounts)
        {
            Accounts.Add(account);
        }

        SelectedAccount = selectedAccountId is { } id
            ? Accounts.FirstOrDefault(account => account.Id == id)
            : Accounts.FirstOrDefault(account => account.Id == _session?.UserId);
        if (SelectedAccount is { } selectedAccount && selectedAccount.Id == _session?.UserId)
        {
            AdministratorEmailInput = selectedAccount.Email ?? string.Empty;
        }
    }

    public void RecordActivity() => _sessionService.RecordActivity();

    public void RefreshSession()
    {
        var current = _sessionService.Current;
        if (_session is not null && current is null)
        {
            _session = null;
            OnPropertyChanged(nameof(IsAuthenticated));
            OnPropertyChanged(nameof(IsLoginVisible));
            OnPropertyChanged(nameof(CanManageFleet));
            OnPropertyChanged(nameof(CanManageReservations));
            OnPropertyChanged(nameof(CanSellTickets));
            OnPropertyChanged(nameof(CanManageReservationPayments));
            OnPropertyChanged(nameof(CanBoardPassengers));
            OnPropertyChanged(nameof(CanManageAccounts));
            OnPropertyChanged(nameof(CanEditSelectedAccount));
            OnPropertyChanged(nameof(CanChangeSelectedAccountStatus));
            OnPropertyChanged(nameof(CanChangeSelectedAccountRole));
            OnPropertyChanged(nameof(CurrentUserDisplay));
            StatusMessage = "Votre session a expiré. Veuillez vous reconnecter.";
            Accounts.Clear();
            SelectedAccount = null;
            Buses.Clear();
            Routes.Clear();
            Departures.Clear();
            SaleDepartures.Clear();
            AvailableSeatNumbers.Clear();
            Reservations.Clear();
            ClearDashboardData();
        }
    }

    public async Task AddBusAsync(CancellationToken cancellationToken = default)
    {
        if (!int.TryParse(BusCapacityInput, NumberStyles.None, CultureInfo.InvariantCulture, out var capacity))
        {
            StatusMessage = "La capacité doit être un nombre entier entre 4 et 100.";
            return;
        }

        await RunFleetActionAsync(async service =>
        {
            await service.AddBusAsync(BusRegistrationInput, capacity, cancellationToken);
            BusRegistrationInput = string.Empty;
            StatusMessage = "Bus ajouté.";
        }, cancellationToken);
    }

    public async Task AddRouteAsync(CancellationToken cancellationToken = default)
    {
        if (!int.TryParse(RouteDurationInput, NumberStyles.None, CultureInfo.InvariantCulture, out var duration))
        {
            StatusMessage = "La durée doit être un nombre entier de minutes.";
            return;
        }

        if (!TryParseCoordinate(RouteOriginLatitudeInput, RouteOriginLongitudeInput, out var originLatitude, out var originLongitude)
            || !TryParseCoordinate(
                RouteDestinationLatitudeInput,
                RouteDestinationLongitudeInput,
                out var destinationLatitude,
                out var destinationLongitude))
        {
            StatusMessage = "Saisissez latitude et longitude ensemble avec des coordonnées valides, ou laissez les deux champs vides.";
            return;
        }

        await RunFleetActionAsync(async service =>
        {
            await service.AddRouteAsync(
                RouteOriginInput,
                RouteDestinationInput,
                duration,
                cancellationToken,
                originLatitude,
                originLongitude,
                destinationLatitude,
                destinationLongitude);
            RouteOriginInput = string.Empty;
            RouteDestinationInput = string.Empty;
            RouteOriginLatitudeInput = string.Empty;
            RouteOriginLongitudeInput = string.Empty;
            RouteDestinationLatitudeInput = string.Empty;
            RouteDestinationLongitudeInput = string.Empty;
            StatusMessage = "Trajet ajouté.";
        }, cancellationToken);
    }

    public async Task AddTravelClassAsync(CancellationToken cancellationToken = default)
    {
        if (!TryParseTravelClassFare(out var baseFare)
            || !TryParseBaggageAllowance(out var baggageKg)
            || !TryParsePromotion(out var promotionPercent, out var promotionStartsAtUtc, out var promotionEndsAtUtc))
        {
            StatusMessage = "Vérifiez le tarif, les bagages et la période de promotion (pourcentage 1–90, dates locales valides).";
            return;
        }

        await RunTravelClassActionAsync(async service =>
        {
            await service.AddTravelClassAsync(
                TravelClassNameInput,
                baseFare,
                cancellationToken,
                TravelClassCategoryInput,
                baggageKg,
                promotionPercent,
                promotionStartsAtUtc,
                promotionEndsAtUtc);
            ClearTravelClassEditor();
            StatusMessage = "Classe de voyage ajoutée.";
        }, cancellationToken);
    }

    public async Task UpdateSelectedTravelClassAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedTravelClass is not { } travelClass)
        {
            StatusMessage = "Sélectionnez une classe de voyage à modifier.";
            return;
        }

        if (!TryParseTravelClassFare(out var baseFare)
            || !TryParseBaggageAllowance(out var baggageKg)
            || !TryParsePromotion(out var promotionPercent, out var promotionStartsAtUtc, out var promotionEndsAtUtc))
        {
            StatusMessage = "Vérifiez le tarif, les bagages et la période de promotion (pourcentage 1–90, dates locales valides).";
            return;
        }

        await RunTravelClassActionAsync(async service =>
        {
            await service.UpdateTravelClassAsync(
                travelClass.Id,
                TravelClassNameInput,
                baseFare,
                cancellationToken,
                TravelClassCategoryInput,
                baggageKg,
                promotionPercent,
                promotionStartsAtUtc,
                promotionEndsAtUtc);
            ClearTravelClassEditor();
            StatusMessage = "Classe de voyage mise à jour.";
        }, cancellationToken);
    }

    public async Task DeleteSelectedTravelClassAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedTravelClass is not { } travelClass)
        {
            StatusMessage = "Sélectionnez une classe de voyage à supprimer.";
            return;
        }

        await RunTravelClassActionAsync(async service =>
        {
            await service.DeleteTravelClassAsync(travelClass.Id, cancellationToken);
            ClearTravelClassEditor();
            StatusMessage = "Classe de voyage supprimée.";
        }, cancellationToken);
    }

    public async Task SetSelectedBusStatusAsync(BusStatus status, CancellationToken cancellationToken = default)
    {
        if (SelectedBus is not { } bus)
        {
            StatusMessage = "Sélectionnez un bus.";
            return;
        }

        await RunFleetActionAsync(async service =>
        {
            await service.SetBusStatusAsync(bus.Id, status, cancellationToken);
            StatusMessage = "État du bus mis à jour.";
        }, cancellationToken);
    }

    public async Task SetSelectedBusMaintenanceDueAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedBus is not { } bus)
        {
            StatusMessage = "Sélectionnez un bus.";
            return;
        }

        DateTimeOffset? dueAtUtc = null;
        if (!string.IsNullOrWhiteSpace(BusMaintenanceDueInput))
        {
            if (!DateTime.TryParseExact(
                    BusMaintenanceDueInput,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var localDueDate))
            {
                StatusMessage = "Saisissez une date au format AAAA-MM-JJ ou laissez le champ vide.";
                return;
            }

            dueAtUtc = new DateTimeOffset(DateTime.SpecifyKind(localDueDate, DateTimeKind.Local))
                .ToUniversalTime();
        }

        await RunFleetActionAsync(async service =>
        {
            await service.SetBusMaintenanceDueAsync(bus.Id, dueAtUtc, cancellationToken);
            StatusMessage = dueAtUtc.HasValue
                ? "Date de maintenance enregistrée."
                : "Date de maintenance supprimée.";
        }, cancellationToken);
    }

    public async Task ScheduleDepartureAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedBus is not { } bus || SelectedRoute is not { } route)
        {
            StatusMessage = "Sélectionnez un bus et un trajet.";
            return;
        }

        if (!DateTime.TryParseExact(
                DepartureAtInput,
                "yyyy-MM-dd HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var localDepartureAt))
        {
            StatusMessage = "Saisissez la date et l'heure locale au format AAAA-MM-JJ HH:mm.";
            return;
        }

        var departureAt = new DateTimeOffset(DateTime.SpecifyKind(localDepartureAt, DateTimeKind.Local))
            .ToUniversalTime();
        await RunFleetActionAsync(async service =>
        {
            await service.ScheduleDepartureAsync(route.Id, bus.Id, departureAt, cancellationToken);
            StatusMessage = "Départ planifié.";
        }, cancellationToken);
    }

    public async Task RefreshSeatPlanAsync(CancellationToken cancellationToken = default)
    {
        if (!CanSellTickets || IsBusy)
        {
            return;
        }

        var selectedDepartureId = SelectedSaleDeparture?.Id;
        IsBusy = true;
        try
        {
            if (CanManageFleet)
            {
                await LoadFleetAsync(cancellationToken);
            }

            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            ReplaceItems(SaleDepartures, await service.GetDeparturesAsync(cancellationToken));

            var selectedDeparture = SaleDepartures.FirstOrDefault(departure => departure.Id == selectedDepartureId)
                ?? SaleDepartures.FirstOrDefault(departure => departure.DepartureAt >= DateTimeOffset.UtcNow)
                ?? SaleDepartures.LastOrDefault();
            _isRefreshingSeatPlan = true;
            try
            {
                SelectedSaleDeparture = selectedDeparture;
            }
            finally
            {
                _isRefreshingSeatPlan = false;
            }

            if (selectedDeparture is null)
            {
                await LoadSelectedDepartureAsync(cancellationToken);
                StatusMessage = "Aucun départ planifié. Ajoutez un départ avec un bus, un trajet et une date/heure dans la gestion de flotte.";
                return;
            }

            if (!await LoadSelectedDepartureAsync(cancellationToken))
            {
                return;
            }

            StatusMessage = "Plan du bus actualisé pour le départ sélectionné.";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible d'actualiser le plan du bus.");
            StatusMessage = "Impossible d'actualiser le plan du bus. Vérifiez la connexion au serveur et réessayez.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RefreshDashboardAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAuthenticated || IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await LoadDashboardAsync(cancellationToken);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RefreshFleetAsync(CancellationToken cancellationToken = default)
    {
        if (!CanManageFleet || IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await LoadFleetAsync(cancellationToken);
            StatusMessage = "La flotte et les horaires ont été actualisés.";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre session ne permet pas de consulter la flotte.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible d'actualiser la flotte et les horaires.");
            StatusMessage = "La flotte et les horaires n'ont pas pu être actualisés. Réessayez.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RefreshReservationsAsync(CancellationToken cancellationToken = default)
    {
        if (!CanManageReservations || IsBusy)
        {
            return;
        }

        var selectedDepartureId = SelectedSaleDeparture?.Id;
        IsBusy = true;
        try
        {
            await LoadReservationsAsync(cancellationToken);
            var selectedDeparture = selectedDepartureId is { } departureId
                ? SaleDepartures.FirstOrDefault(departure => departure.Id == departureId)
                : null;
            selectedDeparture ??= CanSellTickets
                ? SaleDepartures.FirstOrDefault(departure => departure.DepartureAt >= DateTimeOffset.UtcNow)
                    ?? SaleDepartures.LastOrDefault()
                : null;

            _isRefreshingSeatPlan = true;
            try
            {
                SelectedSaleDeparture = selectedDeparture;
            }
            finally
            {
                _isRefreshingSeatPlan = false;
            }

            if (!await LoadSelectedDepartureAsync(cancellationToken))
            {
                return;
            }

            StatusMessage = "Les réservations et les départs ont été actualisés.";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre session ne permet pas de consulter les réservations.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible d'actualiser les réservations.");
            StatusMessage = "Les réservations n'ont pas pu être actualisées. Réessayez.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RefreshAccountsAsync(CancellationToken cancellationToken = default)
    {
        if (!CanManageAccounts || IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await LoadAccountsAsync(cancellationToken, SelectedAccount?.Id);
            StatusMessage = "Les comptes ont été actualisés.";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre session administrateur a expiré.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible d'actualiser les comptes utilisateurs.");
            StatusMessage = "Les comptes n'ont pas pu être actualisés. Vérifiez la connexion au serveur.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ReserveSelectedSeatAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedSaleDeparture is not { } departure)
        {
            StatusMessage = "Sélectionnez un départ.";
            return;
        }

        if (string.IsNullOrWhiteSpace(SelectedSeatNumber))
        {
            StatusMessage = "Sélectionnez un siège disponible.";
            return;
        }

        if (SelectedSaleTravelClassId is not { } travelClassId)
        {
            StatusMessage = "Sélectionnez une classe de voyage.";
            return;
        }

        await RunReservationActionAsync(async service =>
        {
            await service.ReserveAsync(
                departure.Id,
                SelectedSeatNumber,
                PassengerNameInput,
                travelClassId,
                cancellationToken);
            PassengerNameInput = string.Empty;
            SelectedSeatNumber = null;
            StatusMessage = "Réservation enregistrée.";
        }, cancellationToken);
    }

    public async Task JoinSelectedDepartureWaitlistAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedSaleDeparture is not { } departure)
        {
            StatusMessage = "Sélectionnez un départ.";
            return;
        }

        if (SelectedSaleTravelClassId is not { } travelClassId)
        {
            StatusMessage = "Sélectionnez une classe de voyage.";
            return;
        }

        await RunReservationActionAsync(async service =>
        {
            await service.JoinWaitlistAsync(
                departure.Id,
                PassengerNameInput,
                travelClassId,
                cancellationToken);
            StatusMessage = "Passager ajouté à la liste d'attente. Il sera affecté au prochain siège libéré.";
        }, cancellationToken);
    }

    public async Task ExportSelectedDepartureManifestAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedSaleDeparture is not { } departure)
        {
            StatusMessage = "Sélectionnez un départ.";
            return;
        }

        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            var manifest = await service.GetDepartureManifestAsync(departure.Id, cancellationToken);
            var documentsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrWhiteSpace(documentsDirectory))
            {
                throw new InvalidOperationException("Le dossier Documents de cet utilisateur est introuvable.");
            }

            var exportDirectory = Path.Combine(documentsDirectory, "IsshinAsshina", "Manifestes");
            Directory.CreateDirectory(exportDirectory);
            var filePath = Path.Combine(
                exportDirectory,
                $"manifeste-{departure.Id:N}-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}.csv");
            var csv = new StringBuilder()
                .AppendLine("Trajet;Départ;Bus;Siège;Passager;Classe;Statut");
            foreach (var passenger in manifest)
            {
                csv.Append(CsvCell(passenger.RouteDisplayName)).Append(';')
                    .Append(passenger.DepartureAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.CurrentCulture))
                    .Append(';').Append(CsvCell(passenger.BusRegistration)).Append(';')
                    .Append(CsvCell(passenger.SeatNumber)).Append(';')
                    .Append(CsvCell(passenger.PassengerName)).Append(';')
                    .Append(CsvCell(passenger.TravelClassName)).Append(';')
                    .AppendLine(passenger.Status.ToString());
            }

            await File.WriteAllTextAsync(
                filePath,
                csv.ToString(),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
                cancellationToken);
            StatusMessage = $"Manifeste exporté ({manifest.Count} passagers) : {filePath}";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre rôle ne permet pas d'exporter ce manifeste.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible d'exporter le manifeste de départ.");
            StatusMessage = $"Échec de l'export du manifeste : {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task MarkSelectedReservationPaidAsync(CancellationToken cancellationToken = default)
    {
        var passengerName = SelectedReservation?.PassengerName;
        await UpdateSelectedReservationAsync(
            (service, reservationId) => service.MarkPaidAsync(reservationId, cancellationToken),
            "Réservation passée à l'état payé.",
            cancellationToken);
        if (passengerName is not null && CanSellTickets)
        {
            await LoadLoyaltyProfileAsync(passengerName, cancellationToken);
        }
    }

    public Task RefreshLoyaltyProfileAsync(CancellationToken cancellationToken = default)
    {
        if (!CanSellTickets)
        {
            LoyaltyProfileDisplay = "La fidélité est réservée aux administrateurs et aux caissiers.";
            return Task.CompletedTask;
        }

        return LoadLoyaltyProfileAsync(PassengerNameInput, cancellationToken);
    }

    public async Task CancelSelectedReservationAsync(CancellationToken cancellationToken = default) =>
        await UpdateSelectedReservationAsync(
            (service, reservationId) => service.CancelAsync(reservationId, cancellationToken),
            "Réservation annulée.",
            cancellationToken);

    public async Task RefundSelectedReservationAsync(CancellationToken cancellationToken = default)
    {
        await UpdateSelectedReservationAsync(
            (service, reservationId) => service.RefundAsync(reservationId, cancellationToken),
            "Remboursement intégral enregistré. Le siège est de nouveau disponible.",
            cancellationToken);
        OnPropertyChanged(nameof(CanRefundSelectedReservation));
    }

    public async Task RecordPaymentForSelectedReservationAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedReservation is not { } reservation)
        {
            StatusMessage = "Sélectionnez une réservation.";
            return;
        }

        if (!decimal.TryParse(PaymentAmountInput, NumberStyles.Number, CultureInfo.CurrentCulture, out var amount)
            || amount <= 0)
        {
            StatusMessage = "Saisissez un montant de paiement positif.";
            return;
        }

        await UpdateSelectedReservationAsync(
            (service, reservationId) => service.RecordPaymentAsync(
                reservationId,
                amount,
                SelectedPaymentMethod,
                cancellationToken),
            "Paiement enregistré. Le billet est confirmé si le solde est réglé.",
            cancellationToken);
    }

    public async Task RefundPartialAmountAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedReservation is not { } reservation)
        {
            StatusMessage = "Sélectionnez une réservation payée.";
            return;
        }

        if (!decimal.TryParse(RefundAmountInput, NumberStyles.Number, CultureInfo.CurrentCulture, out var amount)
            || amount <= 0)
        {
            StatusMessage = "Saisissez un montant de remboursement positif.";
            return;
        }

        await UpdateSelectedReservationAsync(
            (service, reservationId) => service.RefundAsync(reservationId, amount, cancellationToken),
            "Remboursement partiel enregistré.",
            cancellationToken);
    }

    public async Task LoadAuditHistoryAsync(CancellationToken cancellationToken = default)
    {
        if (!CanViewAuditHistory || IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IAuditHistoryService>();
            ReplaceItems(AuditHistory, await service.GetRecentEntriesAsync(100, cancellationToken));
            StatusMessage = $"{AuditHistory.Count} entrée(s) récente(s) du journal d'audit.";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Le journal d'audit est réservé aux administrateurs.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de charger le journal d'audit.");
            StatusMessage = $"Échec du chargement du journal : {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task SearchPassengerHistoryAsync(CancellationToken cancellationToken = default)
    {
        if (!CanSearchPassengerHistory)
        {
            StatusMessage = "La recherche passager est réservée aux administrateurs et aux caissiers.";
            return;
        }

        if (PassengerHistorySearch.Trim().Length < 2)
        {
            StatusMessage = "Saisissez au moins 2 caractères du nom du passager.";
            return;
        }

        if (IsBusy)
        {
            return;
        }

        PassengerHistory.Clear();
        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            ReplaceItems(
                PassengerHistory,
                await service.SearchPassengerHistoryAsync(PassengerHistorySearch, cancellationToken));
            StatusMessage = PassengerHistory.Count == 0
                ? "Aucun historique trouvé pour ce nom."
                : $"{PassengerHistory.Count} résultat(s), au maximum 100 affichés.";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre rôle ne permet pas de rechercher l'historique des passagers.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de rechercher l'historique du passager.");
            StatusMessage = "La recherche n'a pas abouti. Vérifiez la connexion au serveur.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task MarkSelectedReservationBoardedAsync(CancellationToken cancellationToken = default) =>
        await UpdateSelectedReservationAsync(
            (service, reservationId) => service.MarkBoardedAsync(reservationId, cancellationToken),
            "Voyageur embarqué.",
            cancellationToken);

    public async Task ValidateAndBoardTicketAsync(CancellationToken cancellationToken = default)
    {
        if (!CanBoardPassengers)
        {
            StatusMessage = "Seuls les contrôleurs et administrateurs peuvent valider un billet.";
            return;
        }

        if (string.IsNullOrWhiteSpace(BoardingTicketCodeInput))
        {
            StatusMessage = "Scannez ou saisissez le QR code du billet.";
            return;
        }

        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            StatusMessage = await service.ValidateAndBoardTicketAsync(
                BoardingTicketCodeInput.Trim(),
                cancellationToken);
            BoardingTicketCodeInput = string.Empty;
            await LoadSelectedDepartureAsync(cancellationToken);
            await LoadDashboardAsync(cancellationToken);
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre rôle ne permet pas de valider des billets.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "La validation d'un billet a échoué.");
            StatusMessage = "La validation du billet a échoué. Vérifiez le code et réessayez.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task GenerateSelectedTicketPdfAsync(CancellationToken cancellationToken = default)
    {
        if (!CanManageReservationPayments)
        {
            StatusMessage = "Votre rôle ne permet pas de générer des billets.";
            return;
        }

        if (SelectedReservation is not { } reservation)
        {
            StatusMessage = "Sélectionnez une réservation.";
            return;
        }

        if (SelectedSaleDeparture is not { } departure || departure.Id != reservation.DepartureId)
        {
            StatusMessage = "Sélectionnez le départ associé à cette réservation.";
            return;
        }

        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var pdfService = scope.ServiceProvider.GetRequiredService<IBilletPdfService>();
            var ticketNumber = $"ISS-{reservation.Id.ToString("N")[..12].ToUpperInvariant()}";
            var ticket = new TicketPdfRequest(
                reservation.Id,
                reservation.PassengerName,
                departure.Origin,
                departure.Destination,
                departure.BusRegistration,
                reservation.SeatNumber,
                departure.DepartureAt,
                departure.ArrivalAt,
                reservation.FareAmount,
                ticketNumber,
                GetTicketCategoryDisplayName(reservation.TicketCategory),
                reservation.IncludedBaggageKg);
            var path = await pdfService.GenerateAsync(ticket, cancellationToken);
            StatusMessage = $"Billet recto-verso généré : {path}";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre session ne permet pas de générer des billets.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "La génération du billet PDF a échoué.");
            StatusMessage = "Le billet PDF n'a pas pu être généré. Vérifiez la connexion au serveur et l'accès au dossier Tickets.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task EmailSelectedInvoiceAsync(CancellationToken cancellationToken = default)
    {
        if (!CanManageReservationPayments)
        {
            StatusMessage = "Votre rôle ne permet pas l'envoi de factures.";
            return;
        }

        if (SelectedReservation is not { } reservation)
        {
            StatusMessage = "Sélectionnez une réservation payée.";
            return;
        }

        if (reservation.Status is not (ReservationStatus.Paid or ReservationStatus.Boarded))
        {
            StatusMessage = "La facture ne peut être envoyée qu'après le paiement.";
            return;
        }

        if (SelectedSaleDeparture is not { } departure || departure.Id != reservation.DepartureId)
        {
            StatusMessage = "Sélectionnez le départ associé à cette réservation.";
            return;
        }

        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var emailService = scope.ServiceProvider.GetRequiredService<IInvoiceDeliveryService>();
            var result = await emailService.SendInvoiceAsync(
                reservation.Id,
                departure.Id,
                InvoiceEmailInput,
                cancellationToken);
            if (result.InvoicePdf.Length < 5
                || !result.InvoicePdf.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
            {
                throw new InvalidDataException("Le serveur a renvoyé un PDF de facture invalide.");
            }

            var invoiceDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "IsshinAsshina",
                "Invoices");
            Directory.CreateDirectory(invoiceDirectory);
            var invoicePath = Path.Combine(invoiceDirectory, $"{result.InvoiceNumber}.pdf");
            await File.WriteAllBytesAsync(invoicePath, result.InvoicePdf, cancellationToken);
            StatusMessage =
                $"Facture {result.InvoiceNumber} et billet envoyés. Copie locale : {invoicePath}";
        }
        catch (ArgumentException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (InvalidOperationException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre session ne permet pas l'envoi de factures.";
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Unauthorized)
        {
            Logout();
            StatusMessage = "Votre session ne permet pas l'envoi de factures.";
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(exception, "Le serveur n'a pas pu envoyer la facture.");
            StatusMessage = $"Le serveur n'a pas pu envoyer la facture : {exception.Message}";
        }
        catch (IOException exception)
        {
            _logger.LogError(exception, "La facture a été envoyée, mais sa copie locale n'a pas pu être enregistrée.");
            StatusMessage = "Le courriel a été envoyé, mais la copie locale de la facture n'a pas pu être enregistrée.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "L'envoi de la facture a échoué.");
            StatusMessage = "La facture n'a pas pu être envoyée. Vérifiez la configuration SMTP ou réessayez plus tard.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task UpdateAdministratorEmailAsync(CancellationToken cancellationToken = default)
    {
        if (!CanManageAccounts)
        {
            StatusMessage = "Seuls les administrateurs peuvent modifier leur adresse de contact.";
            return;
        }

        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var accountService = scope.ServiceProvider.GetRequiredService<IAccountManagementService>();
            if (!await accountService.UpdateCurrentEmailAsync(AdministratorEmailInput, cancellationToken))
            {
                StatusMessage = "L'adresse n'a pas été enregistrée. Vérifiez votre session administrateur.";
                return;
            }

            await LoadAccountsAsync(cancellationToken, _session?.UserId);
            StatusMessage = "Adresse de contact enregistrée. Les rapports en attente seront envoyés à cette adresse lors du prochain essai.";
        }
        catch (ArgumentException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre session administrateur a expiré.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de mettre à jour l'adresse de l'administrateur.");
            StatusMessage = "L'adresse n'a pas pu être enregistrée. Vérifiez la connexion au serveur.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task AskAssistantAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(AssistantQuestion))
        {
            AssistantResponse = "Posez une question sur les départs, la flotte ou les réservations.";
            return;
        }

        if (_dashboardSnapshot is null)
        {
            await LoadDashboardAsync(cancellationToken);
        }

        if (_dashboardSnapshot is null)
        {
            AssistantResponse = "Les indicateurs ne sont pas disponibles pour le moment.";
            return;
        }

        IsAssistantThinking = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var assistant = scope.ServiceProvider.GetRequiredService<IAgencyAssistant>();
            var result = await assistant.AskAsync(AssistantQuestion, _dashboardSnapshot, cancellationToken);
            AssistantResponse = result.Message;
            if (result.IsAvailable is { } isAvailable)
            {
                IsAssistantAvailable = isAvailable;
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Le service d'assistance local a échoué.");
            AssistantResponse = "Le service IA est momentanément indisponible.";
            IsAssistantAvailable = false;
        }
        finally
        {
            IsAssistantThinking = false;
        }
    }

    public Task ApplyDashboardFiltersAsync(CancellationToken cancellationToken = default) =>
        LoadDashboardAsync(cancellationToken);

    public async Task LoadDailyAiReportAsync(CancellationToken cancellationToken = default)
    {
        if (!CanManageFleet || IsDailyAiReportLoading)
        {
            return;
        }

        IsDailyAiReportLoading = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IDailyAiReportService>();
            var report = await service.GetLatestAsync(cancellationToken);
            SetDailyAiReport(report);
            DailyAiReportStatus = report is null
                ? "Aucun rapport n'est encore disponible. Vérifiez Ollama sur le serveur puis relancez la génération."
                : string.Empty;
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            DailyAiReportStatus = "Votre session ne permet pas de consulter ce rapport.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de charger le rapport IA quotidien.");
            DailyAiReportStatus = "Le rapport IA n'a pas pu être chargé. Vérifiez la connexion au serveur.";
        }
        finally
        {
            IsDailyAiReportLoading = false;
        }
    }

    public async Task GenerateDailyAiReportAsync(CancellationToken cancellationToken = default)
    {
        if (!CanManageFleet || IsDailyAiReportLoading)
        {
            return;
        }

        IsDailyAiReportLoading = true;
        DailyAiReportStatus = "Génération ou récupération du rapport d'hier…";
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IDailyAiReportService>();
            var report = await service.GenerateYesterdayAsync(cancellationToken);
            SetDailyAiReport(report);
            DailyAiReportStatus = report is null
                ? "Le serveur n'a pas retourné de rapport."
                : report.EmailSentAtUtc is { } sentAt
                    ? $"Rapport actualisé et envoyé aux administrateurs le {sentAt.ToLocalTime():dd/MM HH:mm}."
                    : "Rapport prêt. Envoi en attente : vérifiez qu'un administrateur actif a une adresse courriel enregistrée et que le SMTP du serveur est fonctionnel; une nouvelle tentative sera faite.";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            DailyAiReportStatus = "Votre session ne permet pas de générer ce rapport.";
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IDailyAiReportService>();
                SetDailyAiReport(await service.GetLatestAsync(cancellationToken));
            }
            catch (Exception refreshException)
            {
                _logger.LogError(refreshException, "Impossible de charger le rapport après un échec d'envoi courriel.");
            }

            DailyAiReportStatus = "Le rapport est prêt, mais son courriel n'a pas été envoyé. Vérifiez les adresses des administrateurs actifs et le SMTP du serveur; une nouvelle tentative est prévue.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de générer le rapport IA quotidien.");
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IDailyAiReportService>();
                var availableReport = await service.GetLatestAsync(cancellationToken);
                if (availableReport is not null)
                {
                    SetDailyAiReport(availableReport);
                    DailyAiReportStatus =
                        "Le rapport enregistré reste disponible. Sa mise à jour ou son e-mail a échoué; vérifiez Ollama, les adresses des administrateurs actifs et le SMTP du serveur.";
                }
                else
                {
                    DailyAiReportStatus =
                        "Aucun rapport n'est disponible. Vérifiez Ollama sur le serveur et réessayez.";
                }
            }
            catch (Exception refreshException)
            {
                _logger.LogError(refreshException, "Impossible de charger le rapport après l'échec de sa génération.");
                DailyAiReportStatus =
                    "Le rapport n'a pas pu être actualisé. Vérifiez Ollama, les adresses des administrateurs actifs, le SMTP et la connexion au serveur.";
            }
        }
        finally
        {
            IsDailyAiReportLoading = false;
        }
    }

    private void SetDailyAiReport(DailyAiReport? report)
    {
        _dailyAiReport = report;
        ReplaceItems(DailyAiReportSections, ParseDailyAiReport(report?.Content));
        _dailyAiReportGeneratedAtUtc = report?.GeneratedAtUtc;
        _dailyAiReportDate = report?.ReportDate;
        OnPropertyChanged(nameof(DailyAiReportGeneratedAtDisplay));
        OnPropertyChanged(nameof(HasDailyAiReport));
        OnPropertyChanged(nameof(DailyAiReportEmailStatus));
    }

    public async Task ExportDailyAiReportPdfAsync(CancellationToken cancellationToken = default)
    {
        if (_dailyAiReport is not { } report || IsDailyAiReportLoading)
        {
            DailyAiReportStatus = "Générez ou chargez d'abord un rapport quotidien.";
            return;
        }

        IsDailyAiReportLoading = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var pdfService = scope.ServiceProvider.GetRequiredService<IDailyAiReportPdfService>();
            var path = await pdfService.GenerateAsync(report, cancellationToken);
            DailyAiReportStatus = $"PDF enregistré : {path}";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible d'exporter le rapport IA quotidien en PDF.");
            DailyAiReportStatus = "L'export PDF a échoué. Consultez le journal de l'application.";
        }
        finally
        {
            IsDailyAiReportLoading = false;
        }
    }

    private static IReadOnlyList<DailyAiReportSection> ParseDailyAiReport(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return [new DailyAiReportSection(
                "Rapport quotidien",
                ["Le rapport de la journée précédente n'est pas encore disponible."])];
        }

        var sections = new List<DailyAiReportSection>();
        string? title = null;
        var lines = new List<string>();
        foreach (var rawLine in content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.Length > 4 && line.StartsWith("**", StringComparison.Ordinal)
                && line.EndsWith("**", StringComparison.Ordinal))
            {
                AddSection();
                title = line[2..^2].Trim();
            }
            else
            {
                lines.Add(line.StartsWith("- ", StringComparison.Ordinal)
                    ? line[2..].Trim()
                    : line);
            }
        }

        AddSection();
        return sections;

        void AddSection()
        {
            if (title is null && lines.Count == 0)
            {
                return;
            }

            sections.Add(new DailyAiReportSection(title ?? "Synthèse", lines.ToArray()));
            title = null;
            lines.Clear();
        }
    }

    private async Task LoadLoyaltyProfileAsync(
        string passengerName,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(passengerName))
        {
            LoyaltyProfileDisplay = "Saisissez le nom du passager pour consulter son profil.";
            return;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<ILoyaltyService>();
            var profile = await service.GetProfileAsync(passengerName, cancellationToken);
            LoyaltyProfileDisplay =
                $"{profile.TierName} — {profile.Points} points — {profile.EligibleTicketCount} billets éligibles"
                + (profile.NextTicketDiscountPercent > 0
                    ? $" — remise de {profile.NextTicketDiscountPercent} % appliquée au prochain billet"
                    : " — 100 points donnent droit à 5 % de remise.");
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            LoyaltyProfileDisplay = "Votre session ne permet pas de consulter la fidélité.";
        }
        catch (ArgumentException)
        {
            LoyaltyProfileDisplay = "Le nom du passager n'est pas valide.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de charger le profil de fidélité.");
            LoyaltyProfileDisplay = "Le profil de fidélité n'a pas pu être chargé.";
        }
    }

    public async Task GenerateAgencyReportAsync(
        int periodDays,
        CancellationToken cancellationToken = default)
    {
        await GenerateAgencyReportCoreAsync(periodDays, asCsv: false, cancellationToken);
    }

    public async Task GenerateSalesCsvReportAsync(
        int periodDays,
        CancellationToken cancellationToken = default)
    {
        await GenerateAgencyReportCoreAsync(periodDays, asCsv: true, cancellationToken);
    }

    private async Task GenerateAgencyReportCoreAsync(
        int periodDays,
        bool asCsv,
        CancellationToken cancellationToken)
    {
        if (!CanManageFleet)
        {
            DashboardStatusMessage = "Seul un administrateur peut générer un rapport.";
            return;
        }

        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var reportService = scope.ServiceProvider.GetRequiredService<IAgencyReportService>();
            var reportPath = asCsv
                ? await reportService.GenerateSalesCsvAsync(
                    periodDays,
                    SelectedDashboardRouteId,
                    cancellationToken)
                : await reportService.GenerateAsync(
                    periodDays,
                    SelectedDashboardRouteId,
                    cancellationToken);
            DashboardStatusMessage = $"Rapport enregistré : {reportPath}";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            DashboardStatusMessage = "Votre session ne permet pas de générer un rapport.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de générer le rapport de l'agence.");
            DashboardStatusMessage = "Le rapport n'a pas pu être généré. Consultez le journal de l'application.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadDashboardAsync(CancellationToken cancellationToken)
    {
        if (!IsAuthenticated)
        {
            return;
        }

        if (IsDashboardLoading)
        {
            _dashboardRefreshRequested = true;
            return;
        }

        IsDashboardLoading = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IDashboardService>();
            var snapshot = await service.GetSnapshotAsync(
                DashboardPeriodDays,
                SelectedDashboardRouteId,
                cancellationToken);
            _dashboardSnapshot = snapshot;
            _dashboardRevenue = snapshot.Revenue;
            _departuresToday = snapshot.DeparturesToday;
            _activeReservationCount = snapshot.ActiveReservationCount;
            _occupancyPercentage = snapshot.OccupancyPercentage;
            ReplaceItems(RevenueHistory, snapshot.RevenueHistory);
            ReplaceItems(TopTravelClasses, snapshot.TopTravelClasses);
            ReplaceItems(DashboardAnomalies, snapshot.Anomalies);
            ReplaceItems(DashboardRoutes, snapshot.Routes);
            OnPropertyChanged(nameof(DashboardRevenueDisplay));
            OnPropertyChanged(nameof(DeparturesTodayDisplay));
            OnPropertyChanged(nameof(ActiveReservationCountDisplay));
            OnPropertyChanged(nameof(OccupancyDisplay));
            DashboardStatusMessage = string.Empty;
            DailyAiReportStatus = string.Empty;
            SetDailyAiReport(null);
            using var reservationScope = _scopeFactory.CreateScope();
            var reservationService = reservationScope.ServiceProvider.GetRequiredService<IReservationService>();
            ReplaceItems(
                DepartureNotifications,
                await reservationService.GetUpcomingDepartureNotificationsAsync(cancellationToken));
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            DashboardStatusMessage = "Votre session ne permet pas de consulter ces indicateurs.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de charger les indicateurs du tableau de bord.");
            DashboardStatusMessage = "Les indicateurs n'ont pas pu être actualisés. Réessayez.";
        }
        finally
        {
            IsDashboardLoading = false;
            if (_dashboardRefreshRequested)
            {
                _dashboardRefreshRequested = false;
                await LoadDashboardAsync(cancellationToken);
            }
        }
    }

    private async Task RefreshAssistantAvailabilityAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var assistant = scope.ServiceProvider.GetRequiredService<IAgencyAssistant>();
            IsAssistantAvailable = await assistant.IsAvailableAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de vérifier la disponibilité d'Ollama.");
            IsAssistantAvailable = false;
        }
    }

    private async Task UpdateSelectedReservationAsync(
        Func<IReservationService, Guid, Task> action,
        string successMessage,
        CancellationToken cancellationToken)
    {
        if (SelectedReservation is not { } reservation)
        {
            StatusMessage = "Sélectionnez une réservation.";
            return;
        }

        await RunReservationActionAsync(async service =>
        {
            await action(service, reservation.Id);
            StatusMessage = successMessage;
        }, cancellationToken);
    }

    private async Task LoadReservationsAsync(CancellationToken cancellationToken)
    {
        if (!CanManageReservations)
        {
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
        ReplaceItems(SaleDepartures, await service.GetDeparturesAsync(cancellationToken));
        ReplaceItems(DepartureNotifications, await service.GetUpcomingDepartureNotificationsAsync(cancellationToken));
        if (CanSellTickets)
        {
            ReplaceItems(SaleTravelClasses, await service.GetTravelClassesForSaleAsync(cancellationToken));
            SelectAvailableTravelClass();
        }
        if (SelectedSaleDeparture is not null)
        {
            await LoadSelectedDepartureAsync(cancellationToken);
        }
    }

    private async Task<bool> LoadSelectedDepartureAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedSaleDeparture is not { } departure || !CanManageReservations)
        {
            AvailableSeatNumbers.Clear();
            OnPropertyChanged(nameof(AvailableSeatNumbers));
            Reservations.Clear();
            WaitlistEntries.Clear();
            return SelectedSaleDeparture is null;
        }

        try
        {
            AvailableSeatNumbers.Clear();
            OnPropertyChanged(nameof(AvailableSeatNumbers));
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            ReplaceItems(
                AvailableSeatNumbers,
                await service.GetAvailableSeatNumbersAsync(departure.Id, cancellationToken));
            OnPropertyChanged(nameof(AvailableSeatNumbers));
            ReplaceItems(
                Reservations,
                await service.GetReservationsAsync(departure.Id, cancellationToken));
            if (CanSellTickets)
            {
                ReplaceItems(
                    WaitlistEntries,
                    await service.GetWaitlistAsync(departure.Id, cancellationToken));
            }
            if (SelectedReservation is { } selectedReservation)
            {
                SelectedReservation = Reservations.FirstOrDefault(
                    reservation => reservation.Id == selectedReservation.Id);
            }
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            return false;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de charger les places du départ sélectionné.");
            StatusMessage = "Impossible de charger les places disponibles.";
            return false;
        }
    }

    private async Task RunReservationActionAsync(
        Func<IReservationService, Task> action,
        CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            await action(service);
            await LoadSelectedDepartureAsync(cancellationToken);
            await LoadDashboardAsync(cancellationToken);
        }
        catch (ArgumentException)
        {
            StatusMessage = "Vérifiez le nom du passager et le siège sélectionné.";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre rôle ne permet pas cette opération.";
        }
        catch (InvalidOperationException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Une opération de réservation a échoué.");
            StatusMessage = "La réservation a échoué. Vérifiez les données et réessayez.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadFleetAsync(CancellationToken cancellationToken)
    {
        if (!CanManageFleet)
        {
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IFleetManagementService>();
        ReplaceItems(Buses, await service.GetBusesAsync(cancellationToken));
        ReplaceItems(Routes, await service.GetRoutesAsync(cancellationToken));
        ReplaceItems(Departures, await service.GetDeparturesAsync(cancellationToken));
        using var classScope = _scopeFactory.CreateScope();
        var classService = classScope.ServiceProvider.GetRequiredService<ITravelClassManagementService>();
        ReplaceItems(TravelClasses, await classService.GetTravelClassesAsync(cancellationToken));
    }

    private async Task RunFleetActionAsync(
        Func<IFleetManagementService, Task> action,
        CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }
        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IFleetManagementService>();
            await action(service);
            await LoadFleetAsync(cancellationToken);
            await LoadDashboardAsync(cancellationToken);
        }
        catch (ArgumentException)
        {
            StatusMessage = "Vérifiez les valeurs saisies.";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre session ne permet pas cette opération. Connectez-vous avec un compte administrateur.";
        }
        catch (InvalidOperationException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Une opération de gestion de la flotte a échoué.");
            StatusMessage = "L'opération a échoué. Vérifiez les données et réessayez.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RunTravelClassActionAsync(
        Func<ITravelClassManagementService, Task> action,
        CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<ITravelClassManagementService>();
            await action(service);
            ReplaceItems(TravelClasses, await service.GetTravelClassesAsync(cancellationToken));
            if (CanSellTickets)
            {
                using var reservationScope = _scopeFactory.CreateScope();
                var reservationService = reservationScope.ServiceProvider.GetRequiredService<IReservationService>();
                ReplaceItems(SaleTravelClasses, await reservationService.GetTravelClassesForSaleAsync(cancellationToken));
                SelectAvailableTravelClass();
            }
        }
        catch (ArgumentException)
        {
            StatusMessage = "Vérifiez le nom (1 à 40 caractères) et le tarif de la classe.";
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
            StatusMessage = "Votre session ne permet pas cette opération. Connectez-vous avec un compte administrateur.";
        }
        catch (InvalidOperationException exception)
        {
            StatusMessage = exception.Message;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Une opération de gestion des classes de voyage a échoué.");
            StatusMessage = "L'opération a échoué. Vérifiez les données et réessayez.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool TryParseTravelClassFare(out decimal baseFare) =>
        decimal.TryParse(
            TravelClassBaseFareInput,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.CurrentCulture,
            out baseFare);

    private bool TryParseBaggageAllowance(out int baggageKg) =>
        int.TryParse(TravelClassBaggageInput, NumberStyles.None, CultureInfo.InvariantCulture, out baggageKg)
        && baggageKg is >= 0 and <= 100;

    private bool TryParsePromotion(
        out int? discountPercent,
        out DateTimeOffset? startsAtUtc,
        out DateTimeOffset? endsAtUtc)
    {
        discountPercent = null;
        startsAtUtc = null;
        endsAtUtc = null;
        if (string.IsNullOrWhiteSpace(TravelClassPromotionDiscountInput)
            && string.IsNullOrWhiteSpace(TravelClassPromotionStartsInput)
            && string.IsNullOrWhiteSpace(TravelClassPromotionEndsInput))
        {
            return true;
        }

        if (!int.TryParse(
                TravelClassPromotionDiscountInput,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsedPercent)
            || parsedPercent is < 1 or > 90
            || !DateTime.TryParseExact(
                TravelClassPromotionStartsInput,
                "yyyy-MM-dd HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var localStart)
            || !DateTime.TryParseExact(
                TravelClassPromotionEndsInput,
                "yyyy-MM-dd HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var localEnd))
        {
            return false;
        }

        discountPercent = parsedPercent;
        startsAtUtc = new DateTimeOffset(DateTime.SpecifyKind(localStart, DateTimeKind.Local)).ToUniversalTime();
        endsAtUtc = new DateTimeOffset(DateTime.SpecifyKind(localEnd, DateTimeKind.Local)).ToUniversalTime();
        return endsAtUtc > startsAtUtc;
    }

    private static bool TryParseCoordinate(
        string latitudeInput,
        string longitudeInput,
        out double? latitude,
        out double? longitude)
    {
        latitude = null;
        longitude = null;
        if (string.IsNullOrWhiteSpace(latitudeInput) && string.IsNullOrWhiteSpace(longitudeInput))
        {
            return true;
        }

        if (!double.TryParse(latitudeInput, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedLatitude)
            || !double.TryParse(longitudeInput, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedLongitude)
            || !double.IsFinite(parsedLatitude)
            || !double.IsFinite(parsedLongitude)
            || parsedLatitude is < -90 or > 90
            || parsedLongitude is < -180 or > 180)
        {
            return false;
        }

        latitude = parsedLatitude;
        longitude = parsedLongitude;
        return true;
    }

    private void ClearTravelClassEditor()
    {
        SelectedTravelClass = null;
        TravelClassNameInput = string.Empty;
        TravelClassBaseFareInput = "5000";
        TravelClassCategoryInput = TicketCategory.Standard;
        TravelClassBaggageInput = "0";
        TravelClassPromotionDiscountInput = string.Empty;
        TravelClassPromotionStartsInput = string.Empty;
        TravelClassPromotionEndsInput = string.Empty;
    }

    private static void ReplaceItems<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (var item in items)
        {
            collection.Add(item);
        }
    }

    private static string CsvCell(string value)
    {
        var safeValue = value.Length > 0 && value[0] is '=' or '+' or '-' or '@'
            ? "'" + value
            : value;
        return "\"" + safeValue.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private void ClearDashboardData()
    {
        SaleTravelClasses.Clear();
        RevenueHistory.Clear();
        TopTravelClasses.Clear();
        DashboardAnomalies.Clear();
        DashboardRoutes.Clear();
        _dashboardSnapshot = null;
        _dashboardRevenue = null;
        _departuresToday = 0;
        _activeReservationCount = 0;
        _occupancyPercentage = 0;
        _selectedDashboardRouteId = null;
        _selectedSaleTravelClassId = null;
        AssistantQuestion = string.Empty;
        AssistantResponse = "Demandez à l'assistant des informations agrégées sur les départs, le remplissage ou les revenus.";
        DashboardStatusMessage = string.Empty;
        IsAssistantAvailable = false;
        OnPropertyChanged(nameof(SelectedDashboardRouteId));
        OnPropertyChanged(nameof(SelectedSaleTravelClassId));
        OnPropertyChanged(nameof(DashboardRevenueDisplay));
        OnPropertyChanged(nameof(DeparturesTodayDisplay));
        OnPropertyChanged(nameof(ActiveReservationCountDisplay));
        OnPropertyChanged(nameof(OccupancyDisplay));
    }

    private void SelectAvailableTravelClass()
    {
        if (SelectedSaleTravelClassId is not { } selectedId
            || SaleTravelClasses.All(travelClass => travelClass.Id != selectedId))
        {
            SelectedSaleTravelClassId = SaleTravelClasses.FirstOrDefault()?.Id;
        }
    }

    private static string GetRoleDisplayName(UserRole role) => role switch
    {
        UserRole.Administrator => "Administrateur",
        UserRole.Cashier => "Caissier",
        UserRole.Controller => "Contrôleur",
        _ => "Rôle inconnu"
    };

    private static string GetTicketCategoryDisplayName(TicketCategory category) => category switch
    {
        TicketCategory.Standard => "Simple",
        TicketCategory.Vip => "VIP",
        TicketCategory.Child => "Enfant",
        _ => "Inconnue"
    };

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        if (propertyName is nameof(RequiresSetup))
        {
            OnPropertyChanged(nameof(IsLoginVisible));
        }

        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
