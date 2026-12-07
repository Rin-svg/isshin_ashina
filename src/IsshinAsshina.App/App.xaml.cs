using System.IO;
using System.Net.Http;
using System.Windows;
using IsshinAsshina.App.ViewModels;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Services;
using IsshinAsshina.Infrastructure.Security;
using IsshinAsshina.Infrastructure;
using IsshinAsshina.Infrastructure.Invoices;
using IsshinAsshina.Infrastructure.Reports;
using IsshinAsshina.Infrastructure.Tickets;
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
            _host = Host.CreateDefaultBuilder()
                .ConfigureServices((_, services) =>
                {
                    var apiAddress = ApiEndpointConfiguration.Resolve(
                        Environment.GetEnvironmentVariable("ISSHIN_API_URL"));

                    services.AddSingleton(TimeProvider.System);
                    services.AddSingleton(new RemoteIsshinServices(new HttpClient(new HttpClientHandler
                    {
                        AllowAutoRedirect = false
                    })
                    {
                        BaseAddress = apiAddress
                    }));
                    services.AddSingleton<IUserSessionService, RemoteUserSessionService>();
                    services.AddScoped<IAuthorizationService, AuthorizationService>();
                    services.AddSingleton<IFirstRunSetupService>(provider =>
                        provider.GetRequiredService<RemoteIsshinServices>());
                    services.AddSingleton<IAuthService>(provider =>
                        provider.GetRequiredService<RemoteIsshinServices>());
                    services.AddSingleton<IAccountManagementService>(provider =>
                        provider.GetRequiredService<RemoteIsshinServices>());
                    services.AddSingleton<IFleetManagementService>(provider =>
                        provider.GetRequiredService<RemoteIsshinServices>());
                    services.AddSingleton<ITravelClassManagementService>(provider =>
                        provider.GetRequiredService<RemoteIsshinServices>());
                    services.AddSingleton<IDashboardService>(provider =>
                        provider.GetRequiredService<RemoteIsshinServices>());
                    services.AddSingleton<IDailyAiReportService>(provider =>
                        provider.GetRequiredService<RemoteIsshinServices>());
                    services.AddSingleton<ILoyaltyService>(provider =>
                        provider.GetRequiredService<RemoteIsshinServices>());
                    services.AddSingleton<IAuditHistoryService>(provider =>
                        provider.GetRequiredService<RemoteIsshinServices>());
                    services.AddSingleton<IReservationService>(provider =>
                        provider.GetRequiredService<RemoteIsshinServices>());
                    services.AddSingleton<ITicketSignatureService>(provider =>
                        provider.GetRequiredService<RemoteIsshinServices>());
                    services.AddScoped<IAgencyReportService>(provider => new AgencyReportService(
                        provider.GetRequiredService<IDashboardService>(),
                        provider.GetRequiredService<IAuthorizationService>(),
                        provider.GetRequiredService<TimeProvider>(),
                        Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                            "IsshinAsshina",
                            "Reports")));
                    services.AddScoped<IDailyAiReportPdfService>(_ => new DailyAiReportPdfService(
                        Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                            "IsshinAsshina",
                            "Reports")));
                    services.AddScoped<IBilletPdfService, BilletPdfService>();
                    services.AddScoped<IInvoicePdfService, InvoicePdfService>();
                    services.AddSingleton<IInvoiceEmailTransport, MailKitInvoiceEmailTransport>();
                    services.AddScoped<IInvoiceEmailService>(provider => new InvoiceEmailService(
                        SmtpEmailSettings.FromEnvironment(),
                        provider.GetRequiredService<IInvoiceEmailTransport>(),
                        provider.GetRequiredService<IAuthorizationService>()));
                    services.AddSingleton<IAgencyAssistant, OllamaAgencyAssistant>();
                    services.AddSingleton<ITarificationService, TarificationService>();
                    services.AddTransient<MainWindowViewModel>();
                    services.AddTransient<MainWindow>();
                })
                .Build();

            await _host.StartAsync();
            _logger = _host.Services.GetRequiredService<ILogger<App>>();

            var assistant = _host.Services.GetRequiredService<IAgencyAssistant>();
            if (!await assistant.IsAvailableAsync())
            {
                throw new RequiredOllamaUnavailableException();
            }

            var splash = new SplashWindow();
            splash.Show();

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
                exception switch
                {
                    AuditIntegrityException =>
                        "L'intégrité du journal d'audit n'a pas pu être vérifiée. Le démarrage est bloqué pour protéger les données. Contactez l'administrateur.",
                    RequiredOllamaUnavailableException =>
                        $"Ollama et le modèle {OllamaAgencyAssistant.RequiredModel} sont obligatoires sur chaque poste. "
                        + "Installez Ollama, téléchargez le modèle, démarrez le service local puis relancez Isshin.",
                    _ =>
                        "Isshin Asshina n'a pas pu joindre le serveur central. Vérifiez que le serveur est démarré, que ISSHIN_API_URL est correcte et que le réseau local est accessible."
                },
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

    private sealed class RequiredOllamaUnavailableException : Exception
    {
    }
}
