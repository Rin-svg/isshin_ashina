using System.IO;
using System.Windows;
using IsshinAsshina.App.ViewModels;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Services;
using IsshinAsshina.Infrastructure.Persistence;
using IsshinAsshina.Infrastructure.Security;
using IsshinAsshina.Infrastructure;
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

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _host = Host.CreateDefaultBuilder()
                .ConfigureServices((_, services) =>
                {
                    var dataDirectory = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "IsshinAsshina");
                    Directory.CreateDirectory(dataDirectory);
                    var databasePath = Path.Combine(dataDirectory, "IsshinAsshina.db");

                    var connectionString = new SqliteConnectionStringBuilder
                    {
                        DataSource = databasePath,
                        ForeignKeys = true
                    }.ToString();
                    services.AddDbContext<IsshinDbContext>(options => options.UseSqlite(connectionString));
                    services.AddSingleton(TimeProvider.System);
                    services.AddSingleton<IUserSessionService, UserSessionService>();
                    services.AddScoped<DatabaseInitializer>();
                    services.AddScoped<IFirstRunSetupService, FirstRunSetupService>();
                    services.AddScoped<IAuthService, AuthService>();
                    services.AddScoped<IUserPasswordHasher, Pbkdf2PasswordHasher>();
                    services.AddScoped<IFleetManagementService, FleetManagementService>();
                    services.AddScoped<IReservationService, ReservationService>();
                    services.AddScoped<IBilletPdfService, BilletPdfService>();
                    services.AddSingleton<ITarificationService, TarificationService>();
                    services.AddTransient<MainWindowViewModel>();
                    services.AddTransient<MainWindow>();
                })
                .Build();

            await _host.StartAsync();
            _logger = _host.Services.GetRequiredService<ILogger<App>>();

            using (var scope = _host.Services.CreateScope())
            {
                var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
                await initializer.InitializeAsync();
            }

            var window = _host.Services.GetRequiredService<MainWindow>();
            await window.InitializeAsync();
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
        }
        catch (Exception exception)
        {
            _logger?.LogCritical(exception, "L'application n'a pas pu démarrer.");
            MessageBox.Show(
                "Isshin Asshina n'a pas pu démarrer. Vérifiez les permissions du dossier de données. Si le problème persiste, contactez l'administrateur.",
                "Erreur de démarrage",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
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
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown; // évite la fermeture à la fin du splash

        var splash = new Views.SplashWindow();
        splash.Finished += () =>
        {
            var main = new MainWindow();
            MainWindow = main;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            main.Show();
            splash.Close();
        };
        splash.Show();
    }
}
