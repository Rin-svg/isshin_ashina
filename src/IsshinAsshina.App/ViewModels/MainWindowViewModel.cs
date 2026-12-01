using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IsshinAsshina.App.ViewModels;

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
    private string _departureAtInput = string.Empty;
    private BusListItem? _selectedBus;
    private RouteListItem? _selectedRoute;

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
    public ObservableCollection<BusListItem> Buses { get; } = [];
    public ObservableCollection<RouteListItem> Routes { get; } = [];
    public ObservableCollection<DepartureListItem> Departures { get; } = [];

    public BusListItem? SelectedBus
    {
        get => _selectedBus;
        set => SetProperty(ref _selectedBus, value);
    }

    public RouteListItem? SelectedRoute
    {
        get => _selectedRoute;
        set => SetProperty(ref _selectedRoute, value);
    }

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
            StatusMessage = "Vérifiez le nom d'utilisateur et choisissez un mot de passe d'au moins 12 caractères.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "La création du compte administrateur initial a échoué.");
            StatusMessage = "La création du compte a échoué. Vérifiez la base de données et réessayez.";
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
            OnPropertyChanged(nameof(CurrentUserDisplay));
            StatusMessage = string.Empty;
            await LoadFleetAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Une erreur est survenue lors de la connexion.");
            StatusMessage = "La connexion a échoué. Vérifiez la base de données et réessayez.";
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
        OnPropertyChanged(nameof(CurrentUserDisplay));
        StatusMessage = "Session fermée.";
        Buses.Clear();
        Routes.Clear();
        Departures.Clear();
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
            OnPropertyChanged(nameof(CurrentUserDisplay));
            StatusMessage = "Votre session a expiré. Veuillez vous reconnecter.";
            Buses.Clear();
            Routes.Clear();
            Departures.Clear();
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

        await RunFleetActionAsync(async service =>
        {
            await service.AddRouteAsync(RouteOriginInput, RouteDestinationInput, duration, cancellationToken);
            RouteOriginInput = string.Empty;
            RouteDestinationInput = string.Empty;
            StatusMessage = "Trajet ajouté.";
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

    private static void ReplaceItems<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (var item in items)
        {
            collection.Add(item);
        }
    }

    private static string GetRoleDisplayName(UserRole role) => role switch
    {
        UserRole.Administrator => "Administrateur",
        UserRole.Cashier => "Caissier",
        UserRole.Controller => "Contrôleur",
        _ => "Rôle inconnu"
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
