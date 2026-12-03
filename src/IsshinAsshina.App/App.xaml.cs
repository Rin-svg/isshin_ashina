using System.IO;
using System.Windows;
using IsshinAsshina.App.ViewModels;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Services;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using IsshinAsshina.Infrastructure;
using IsshinAsshina.Infrastructure.Invoices;
using IsshinAsshina.Infrastructure.Tickets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IsshinAsshina.App;

public partial class App : Application
{
    private IHost? _host;
    private ILogger<App>? _logger;

    public App()
    {
        DispatcherUnhandledException += HandleDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += HandleUnhandledException;
        TaskScheduler.UnobservedTaskException += HandleUnobservedTaskException;
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        try
        {
            var dataDirectory = ApplicationDataDirectory.Resolve(e.Args);
            _host = Host.CreateDefaultBuilder()
                .ConfigureServices((_, services) =>
                {
                    Directory.CreateDirectory(dataDirectory);
                    var databasePath = Path.Combine(dataDirectory, "IsshinAsshina.db");

                    var connectionString = new SqliteConnectionStringBuilder
                    {
                        DataSource = databasePath,
                        ForeignKeys = true
                    }.ToString();
                    services.AddSingleton<IPassengerDataProtector>(_ =>
                        new DpapiPassengerDataProtector(Path.Combine(dataDirectory, "passenger-data-key.bin")));
                    services.AddSingleton<IAuditIntegrityKey>(_ =>
                        new DpapiAuditIntegrityKey(Path.Combine(dataDirectory, "audit-integrity-key.bin")));
                    services.AddDbContext<IsshinDbContext>(options => options.UseSqlite(connectionString));
                    services.AddSingleton(TimeProvider.System);
                    services.AddSingleton<IUserSessionService, UserSessionService>();
                    services.AddScoped<DatabaseInitializer>();
                    services.AddScoped<IAuditTrail, AuditTrailService>();
                    services.AddScoped<IFirstRunSetupService, FirstRunSetupService>();
                    services.AddScoped<IAuthService, AuthService>();
                    services.AddScoped<IUserPasswordHasher, Pbkdf2PasswordHasher>();
                    services.AddScoped<IAccountManagementService, AccountManagementService>();
                    services.AddScoped<IAuthorizationService, AuthorizationService>();
                    services.AddScoped<IFleetManagementService, FleetManagementService>();
                    services.AddScoped<ITravelClassManagementService, TravelClassManagementService>();
                    services.AddScoped<IDashboardService, DashboardService>();
                    services.AddScoped<ILoyaltyService, LoyaltyService>();
                    services.AddScoped<IAgencyReportService>(provider => new AgencyReportService(
                        provider.GetRequiredService<IDashboardService>(),
                        provider.GetRequiredService<IAuthorizationService>(),
                        provider.GetRequiredService<TimeProvider>(),
                        Path.Combine(dataDirectory, "Reports")));
                    services.AddScoped<IReservationService, ReservationService>();
                    services.AddScoped<IBilletPdfService, BilletPdfService>();
                    services.AddScoped<IInvoicePdfService, InvoicePdfService>();
                    services.AddSingleton<IInvoiceEmailTransport, MailKitInvoiceEmailTransport>();
                    services.AddScoped<IInvoiceEmailService>(provider => new InvoiceEmailService(
                        SmtpEmailSettings.FromEnvironment(),
                        provider.GetRequiredService<IInvoiceEmailTransport>(),
                        provider.GetRequiredService<IAuthorizationService>()));
                    services.AddSingleton<ITicketSignatureService>(_ =>
                        new DpapiTicketSignatureService(Path.Combine(dataDirectory, "ticket-signing-key.bin")));
                    services.AddSingleton<IAgencyAssistant, OllamaAgencyAssistant>();
                    services.AddSingleton<ITarificationService, TarificationService>();
                    services.AddTransient<MainWindowViewModel>();
                    services.AddTransient<MainWindow>();
                })
                .Build();

            await _host.StartAsync();
            _logger = _host.Services.GetRequiredService<ILogger<App>>();

            var splash = new SplashWindow();
            splash.Show();

            using (var scope = _host.Services.CreateScope())
            {
                var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
                await initializer.InitializeAsync();
            }

            var window = _host.Services.GetRequiredService<MainWindow>();
            await window.InitializeAsync();
            await Task.Delay(2300);
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
            splash.Close();
        }
        catch (Exception exception)
        {
            _logger?.LogCritical(exception, "L'application n'a pas pu démarrer.");
            MessageBox.Show(
                exception is AuditIntegrityException
                    ? "L'intégrité du journal d'audit n'a pas pu être vérifiée. Le démarrage est bloqué pour protéger les données. Contactez l'administrateur."
                    : "Isshin Asshina n'a pas pu démarrer. Vérifiez les permissions du dossier de données. Si le problème persiste, contactez l'administrateur.",
                "Erreur de démarrage",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private void HandleDispatcherUnhandledException(
        object sender,
        System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        _logger?.LogCritical(e.Exception, "Une erreur non gérée a interrompu l'interface.");
        e.Handled = true;
        MessageBox.Show(
            "Une erreur inattendue s'est produite. L'application va se fermer ; les détails techniques ont été enregistrés.",
            "Erreur inattendue",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        Shutdown(-1);
    }

    private void HandleUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            _logger?.LogCritical(
                exception,
                "Une erreur non gérée va terminer le processus. IsTerminating={IsTerminating}",
                e.IsTerminating);
        }
        else
        {
            _logger?.LogCritical(
                "Une erreur non gérée de type inconnu va terminer le processus. IsTerminating={IsTerminating}",
                e.IsTerminating);
        }
    }

    private void HandleUnobservedTaskException(
        object? sender,
        UnobservedTaskExceptionEventArgs e)
    {
        _logger?.LogError(e.Exception, "Une tâche asynchrone a échoué sans que son erreur soit observée.");
        e.SetObserved();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync(TimeSpan.FromSeconds(5));
            _host.Dispose();
        }

        base.OnExit(e);
    }
}
