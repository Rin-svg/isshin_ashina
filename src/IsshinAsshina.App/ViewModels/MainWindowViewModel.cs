using System.ComponentModel;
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
    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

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
            OnPropertyChanged(nameof(CurrentUserDisplay));
            StatusMessage = string.Empty;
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
        OnPropertyChanged(nameof(CurrentUserDisplay));
        StatusMessage = "Session fermée.";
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
            OnPropertyChanged(nameof(CurrentUserDisplay));
            StatusMessage = "Votre session a expiré. Veuillez vous reconnecter.";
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
