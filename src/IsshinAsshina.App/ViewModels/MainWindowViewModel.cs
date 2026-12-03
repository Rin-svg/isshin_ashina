using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Net.Http;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Core.Reservations.Services;
using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Billet = IsshinAsshina.Core.Reservations.Domain.Billet;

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
    private DepartureListItem? _selectedSaleDeparture;
    private ReservationListItem? _selectedReservation;
    private string _passengerNameInput = string.Empty;
    private string? _selectedSeatNumber;
    private string _assistantQuestion = string.Empty;
    private string _assistantResponse = "Demandez à l'assistant des informations agrégées sur les départs, le remplissage ou les revenus.";
    private bool _isAssistantThinking;
    private string _lastGeneratedTicketPath = string.Empty;
    private TravelClass? _selectedTravelClass;
    private Billet? _selectedBillet;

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
    public bool CanSellSeats => _session?.Role is UserRole.Administrator or UserRole.Cashier;
    public ObservableCollection<BusListItem> Buses { get; } = [];
    public ObservableCollection<RouteListItem> Routes { get; } = [];
    public ObservableCollection<DepartureListItem> Departures { get; } = [];
    public ObservableCollection<DepartureListItem> SaleDepartures { get; } = [];
    public ObservableCollection<string> AvailableSeatNumbers { get; } = [];
    public ObservableCollection<ReservationListItem> Reservations { get; } = [];
    public ObservableCollection<TravelClass> TravelClasses { get; } = [];
    public ObservableCollection<Billet> IssuedBillets { get; } = [];

    public TravelClass? SelectedTravelClass
    {
        get => _selectedTravelClass;
        set => SetProperty(ref _selectedTravelClass, value);
    }

    public Billet? SelectedBillet
    {
        get => _selectedBillet;
        set => SetProperty(ref _selectedBillet, value);
    }

    public string LastGeneratedTicketPath
    {
        get => _lastGeneratedTicketPath;
        private set
        {
            if (SetProperty(ref _lastGeneratedTicketPath, value))
            {
                OnPropertyChanged(nameof(HasGeneratedTicket));
            }
        }
    }

    public bool HasGeneratedTicket => !string.IsNullOrWhiteSpace(LastGeneratedTicketPath) && File.Exists(LastGeneratedTicketPath);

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

    public DepartureListItem? SelectedSaleDeparture
    {
        get => _selectedSaleDeparture;
        set
        {
            if (SetProperty(ref _selectedSaleDeparture, value))
            {
                _ = LoadSelectedDepartureAsync();
            }
        }
    }

    public ReservationListItem? SelectedReservation
    {
        get => _selectedReservation;
        set => SetProperty(ref _selectedReservation, value);
    }

    public string PassengerNameInput
    {
        get => _passengerNameInput;
        set => SetProperty(ref _passengerNameInput, value);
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
            await LoadTravelClassesAsync(cancellationToken);
            await LoadIssuedBilletsAsync();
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
            OnPropertyChanged(nameof(CanManageReservations));
            OnPropertyChanged(nameof(CanSellSeats));
            OnPropertyChanged(nameof(CurrentUserDisplay));
            StatusMessage = string.Empty;
            await LoadFleetAsync(cancellationToken);
            await LoadReservationsAsync(cancellationToken);
            await LoadTravelClassesAsync(cancellationToken);
            await LoadIssuedBilletsAsync();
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
        OnPropertyChanged(nameof(CanManageReservations));
        OnPropertyChanged(nameof(CurrentUserDisplay));
        StatusMessage = "Session fermée.";
        Buses.Clear();
        Routes.Clear();
        Departures.Clear();
        SaleDepartures.Clear();
        AvailableSeatNumbers.Clear();
        Reservations.Clear();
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
            OnPropertyChanged(nameof(CanSellSeats));
            OnPropertyChanged(nameof(CurrentUserDisplay));
            StatusMessage = "Votre session a expiré. Veuillez vous reconnecter.";
            Buses.Clear();
            Routes.Clear();
            Departures.Clear();
            SaleDepartures.Clear();
            AvailableSeatNumbers.Clear();
            Reservations.Clear();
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

        await RunReservationActionAsync(async service =>
        {
            await service.ReserveAsync(
                departure.Id,
                SelectedSeatNumber,
                PassengerNameInput,
                cancellationToken);
            PassengerNameInput = string.Empty;
            SelectedSeatNumber = null;
            StatusMessage = "Réservation enregistrée.";
        }, cancellationToken);
    }

    public async Task MarkSelectedReservationPaidAsync(CancellationToken cancellationToken = default) =>
        await UpdateSelectedReservationAsync(
            (service, reservationId) => service.MarkPaidAsync(reservationId, cancellationToken),
            "Réservation passée à l'état payé.",
            cancellationToken);

    public async Task CancelSelectedReservationAsync(CancellationToken cancellationToken = default) =>
        await UpdateSelectedReservationAsync(
            (service, reservationId) => service.CancelAsync(reservationId, cancellationToken),
            "Réservation annulée.",
            cancellationToken);

    public async Task MarkSelectedReservationBoardedAsync(CancellationToken cancellationToken = default) =>
        await UpdateSelectedReservationAsync(
            (service, reservationId) => service.MarkBoardedAsync(reservationId, cancellationToken),
            "Voyageur embarqué.",
            cancellationToken);

    public async Task GenerateSelectedTicketPdfAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedReservation is not { } reservation)
        {
            StatusMessage = "Sélectionnez une réservation.";
            return;
        }

        if (SelectedSaleDeparture is not { } departure)
        {
            StatusMessage = "Sélectionnez un départ.";
            return;
        }

        await RunReservationActionAsync(async service =>
        {
            using var scope = _scopeFactory.CreateScope();
            var pdfService = scope.ServiceProvider.GetRequiredService<IBilletPdfService>();
            var tarification = scope.ServiceProvider.GetService<ITarificationService>();
            var travelClass = SelectedTravelClass ?? TravelClasses.FirstOrDefault() ?? new TravelClass("Simple", 5000m);
            var fare = tarification?.Calculate(travelClass, 0m, 0m) ?? travelClass.BaseFare;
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
                fare,
                ticketNumber);
            var path = await pdfService.GenerateAsync(ticket, cancellationToken);
            LastGeneratedTicketPath = path;

            var billetService = scope.ServiceProvider.GetService<BilletService>();
            if (billetService is not null)
            {
                var seatInt = int.TryParse(new string(reservation.SeatNumber.Where(char.IsDigit).ToArray()), out var parsed)
                    ? parsed
                    : 1;
                await billetService.CreateAsync(0, reservation.PassengerName, seatInt, 1, fare);
                await LoadIssuedBilletsAsync();
            }

            StatusMessage = $"Billet recto-verso généré : {path}";
        }, cancellationToken);
    }

    public async Task<string?> GenerateCustomTicketPdfAsync(
        string passengerName,
        string origin,
        string destination,
        string busRegistration,
        string seatNumber,
        DateTimeOffset departureAt,
        DateTimeOffset arrivalAt,
        TravelClass travelClass,
        decimal surcharge,
        decimal discount,
        CancellationToken cancellationToken = default)
    {
        if (IsBusy)
        {
            return null;
        }

        IsBusy = true;
        try
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(passengerName);
            ArgumentException.ThrowIfNullOrWhiteSpace(origin);
            ArgumentException.ThrowIfNullOrWhiteSpace(destination);
            ArgumentException.ThrowIfNullOrWhiteSpace(busRegistration);
            ArgumentException.ThrowIfNullOrWhiteSpace(seatNumber);

            using var scope = _scopeFactory.CreateScope();
            var pdfService = scope.ServiceProvider.GetRequiredService<IBilletPdfService>();
            var tarification = scope.ServiceProvider.GetRequiredService<ITarificationService>();
            var fare = tarification.Calculate(travelClass, surcharge, discount);

            var reservationId = Guid.NewGuid();
            var ticketNumber = $"ISS-{reservationId.ToString("N")[..12].ToUpperInvariant()}";
            var normalizedSeat = seatNumber.Trim().ToUpperInvariant();
            var request = new TicketPdfRequest(
                reservationId,
                passengerName.Trim(),
                origin.Trim(),
                destination.Trim(),
                busRegistration.Trim().ToUpperInvariant(),
                normalizedSeat,
                departureAt.ToUniversalTime(),
                arrivalAt.ToUniversalTime(),
                fare,
                ticketNumber);

            var path = await pdfService.GenerateAsync(request, cancellationToken);
            LastGeneratedTicketPath = path;

            var billetService = scope.ServiceProvider.GetService<BilletService>();
            if (billetService is not null)
            {
                var seatInt = int.TryParse(new string(normalizedSeat.Where(char.IsDigit).ToArray()), out var parsed)
                    ? parsed
                    : 1;
                await billetService.CreateAsync(0, passengerName.Trim(), seatInt, 1, fare);
                await LoadIssuedBilletsAsync();
            }

            StatusMessage = $"Billet recto-verso généré ({fare:N0} FCFA) : {path}";
            return path;
        }
        catch (ArgumentException ex)
        {
            StatusMessage = ex.Message;
            return null;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Erreur lors de la génération du billet PDF.");
            StatusMessage = "Impossible de générer le billet PDF.";
            return null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task DeleteIssuedBilletAsync(int billetId)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var billetService = scope.ServiceProvider.GetService<BilletService>();
            if (billetService is null)
            {
                return;
            }

            await billetService.DeleteAsync(billetId);
            await LoadIssuedBilletsAsync();
            StatusMessage = $"Billet #{billetId} supprimé de l'historique.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Erreur lors de la suppression du billet.");
            StatusMessage = "Impossible de supprimer le billet.";
        }
    }

    public async Task<bool> CreateUserAccountAsync(
        string username,
        string password,
        UserRole role,
        CancellationToken cancellationToken = default)
    {
        if (IsBusy)
        {
            return false;
        }

        if (_session?.Role != UserRole.Administrator)
        {
            StatusMessage = "Seul un administrateur connecté peut créer de nouveaux comptes.";
            return false;
        }

        IsBusy = true;
        try
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(username);
            ArgumentNullException.ThrowIfNull(password);
            if (password.Length < 12 || Encoding.UTF8.GetByteCount(password) > 1024)
            {
                StatusMessage = "Le mot de passe doit contenir au moins 12 caractères.";
                return false;
            }

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IsshinDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IUserPasswordHasher>();
            var normalized = username.Trim();
            if (await db.Users.AnyAsync(u => u.Username == normalized, cancellationToken))
            {
                StatusMessage = "Ce nom d'utilisateur existe déjà.";
                return false;
            }

            var account = new UserAccount(normalized, hasher.Hash(password), role);
            db.Users.Add(account);
            await db.SaveChangesAsync(cancellationToken);
            StatusMessage = $"Compte '{normalized}' ({GetRoleDisplayName(role)}) créé.";
            return true;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "La création du compte utilisateur a échoué.");
            StatusMessage = "Impossible de créer ce compte utilisateur.";
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public decimal CalculateTicketFare(TravelClass travelClass, decimal surcharge, decimal discount)
    {
        using var scope = _scopeFactory.CreateScope();
        var tarification = scope.ServiceProvider.GetRequiredService<ITarificationService>();
        return tarification.Calculate(travelClass, surcharge, discount);
    }

    public async Task<int> GetBusCapacityForDepartureAsync(Guid departureId, CancellationToken cancellationToken = default)
    {
        var busId = SaleDepartures.FirstOrDefault(d => d.Id == departureId)?.BusId;
        if (busId is null)
        {
            return 40;
        }

        var loadedBus = Buses.FirstOrDefault(b => b.Id == busId.Value);
        if (loadedBus is not null)
        {
            return loadedBus.SeatCapacity;
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IsshinDbContext>();
        return await db.Buses.AsNoTracking()
            .Where(b => b.Id == busId.Value)
            .Select(b => b.SeatCapacity)
            .FirstOrDefaultAsync(cancellationToken) is > 0 and var cap
                ? cap
                : 40;
    }

    public async Task LoadTravelClassesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IsshinDbContext>();
            var classes = await db.TravelClasses.AsNoTracking()
                .OrderBy(c => c.BaseFare)
                .ToListAsync(cancellationToken);
            if (classes.Count == 0)
            {
                classes =
                [
                    new TravelClass("Simple", 5000m),
                    new TravelClass("Confort", 8500m),
                    new TravelClass("VIP", 12000m)
                ];
            }

            var selectedId = SelectedTravelClass?.Id;
            ReplaceItems(TravelClasses, classes);
            SelectedTravelClass = TravelClasses.FirstOrDefault(c => c.Id == selectedId) ?? TravelClasses.FirstOrDefault();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de charger les classes de voyage.");
        }
    }

    public async Task LoadIssuedBilletsAsync()
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var billetService = scope.ServiceProvider.GetService<BilletService>();
            if (billetService is null)
            {
                return;
            }

            var billets = (await billetService.GetAllAsync())
                .OrderByDescending(b => b.DateEmission)
                .ToList();
            ReplaceItems(IssuedBillets, billets);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de charger l'historique des billets.");
        }
    }

    public async Task AskAssistantAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(AssistantQuestion))
        {
            AssistantResponse = "Posez une question sur les départs, la flotte ou les réservations.";
            return;
        }

        IsAssistantThinking = true;
        try
        {
            var aggregatePrompt =
                $"Contexte agrégé de l'agence: " +
                $"{Buses.Count} bus, {Routes.Count} trajets, {Departures.Count} départs et " +
                $"{Reservations.Count} réservations sur le départ sélectionné. " +
                $"Question: {AssistantQuestion.Trim()}";

            using var http = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(12)
            };
            using var content = new StringContent(
                JsonSerializer.Serialize(new
                {
                    model = "llama3.2:3b",
                    prompt = "Répondez brièvement en français. " + aggregatePrompt,
                    stream = false
                }),
                Encoding.UTF8,
                "application/json");

            using var response = await http.PostAsync(
                "http://127.0.0.1:11434/api/generate",
                content,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                AssistantResponse = "Ollama est inaccessible. Les informations locales restent disponibles.";
                return;
            }

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            AssistantResponse = document.RootElement.TryGetProperty("response", out var answer)
                ? answer.GetString()?.Trim() ?? "Ollama n'a fourni aucune réponse."
                : "Ollama n'a fourni aucune réponse exploitable.";
        }
        catch (TaskCanceledException)
        {
            AssistantResponse = "Ollama ne répond pas assez vite. Mode dégradé activé.";
        }
        catch (HttpRequestException)
        {
            AssistantResponse = "Ollama est indisponible sur localhost:11434.";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Le service IA local a échoué.");
            AssistantResponse = "Le service IA est momentanément indisponible.";
        }
        finally
        {
            IsAssistantThinking = false;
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

        var selectedDepartureId = SelectedSaleDeparture?.Id;
        using var scope = _scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
        ReplaceItems(SaleDepartures, await service.GetDeparturesAsync(cancellationToken));
        var nextSelection = SaleDepartures.FirstOrDefault(d => d.Id == selectedDepartureId)
            ?? SaleDepartures.FirstOrDefault();
        if (nextSelection is not null)
        {
            if (ReferenceEquals(SelectedSaleDeparture, nextSelection))
            {
                await LoadSelectedDepartureAsync(cancellationToken);
            }
            else
            {
                SelectedSaleDeparture = nextSelection;
            }
        }
    }

    private async Task LoadSelectedDepartureAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedSaleDeparture is not { } departure || !CanManageReservations)
        {
            AvailableSeatNumbers.Clear();
            Reservations.Clear();
            return;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            if (CanSellSeats)
            {
                ReplaceItems(
                    AvailableSeatNumbers,
                    await service.GetAvailableSeatNumbersAsync(departure.Id, cancellationToken));
            }
            else
            {
                AvailableSeatNumbers.Clear();
            }

            ReplaceItems(
                Reservations,
                await service.GetReservationsAsync(departure.Id, cancellationToken));
        }
        catch (UnauthorizedAccessException)
        {
            Logout();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible de charger les places du départ sélectionné.");
            StatusMessage = "Impossible de charger les places disponibles.";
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

        var selectedBusId = SelectedBus?.Id;
        var selectedRouteId = SelectedRoute?.Id;
        using var scope = _scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IFleetManagementService>();
        ReplaceItems(Buses, await service.GetBusesAsync(cancellationToken));
        ReplaceItems(Routes, await service.GetRoutesAsync(cancellationToken));
        ReplaceItems(Departures, await service.GetDeparturesAsync(cancellationToken));
        SelectedBus = Buses.FirstOrDefault(b => b.Id == selectedBusId);
        SelectedRoute = Routes.FirstOrDefault(r => r.Id == selectedRouteId);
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
