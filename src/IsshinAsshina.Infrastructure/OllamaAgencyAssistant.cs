using System.Net.Http.Json;
using System.Globalization;
using System.Text;
using System.Text.Json;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using Microsoft.Extensions.Logging;

namespace IsshinAsshina.Infrastructure;

public sealed class OllamaAgencyAssistant : IAgencyAssistant, IDisposable
{
    private static readonly Uri LocalEndpoint = new("http://127.0.0.1:11434/");
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan DailyReportTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan AvailabilityTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan MinimumRequestInterval = TimeSpan.FromSeconds(3);
    private const int MaximumQuestionLength = 1000;
    private const int MaximumPromptBytes = 8 * 1024;
    private const int MaximumResponseBytes = 16 * 1024;
    private const int MaximumAnswerLength = 3000;
    public const string RequiredModel = "llama3.2:1b";

    private readonly HttpClient _httpClient;
    private readonly ILogger<OllamaAgencyAssistant> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _requestLock = new(1, 1);
    private DateTimeOffset _lastRequestAt = DateTimeOffset.MinValue;

    public OllamaAgencyAssistant(
        ILogger<OllamaAgencyAssistant> logger,
        TimeProvider timeProvider,
        HttpMessageHandler? handler = null)
    {
        _logger = logger;
        _timeProvider = timeProvider;
        _httpClient = new HttpClient(handler ?? new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectTimeout = TimeSpan.FromSeconds(3),
            UseProxy = false
        }, disposeHandler: true);
    }

    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(AvailabilityTimeout);
        try
        {
            using var response = await _httpClient.GetAsync(
                new Uri(LocalEndpoint, "api/tags"),
                HttpCompletionOption.ResponseHeadersRead,
                timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            var body = await ReadBoundedResponseAsync(response, timeout.Token);
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("models", out var models)
                && models.ValueKind == JsonValueKind.Array
                && models.EnumerateArray().Any(model =>
                    model.TryGetProperty("name", out var name)
                    && name.ValueKind == JsonValueKind.String
                    && string.Equals(name.GetString(), RequiredModel, StringComparison.OrdinalIgnoreCase));
        }
        catch (HttpRequestException exception)
        {
            _logger.LogInformation(exception, "Ollama local n'est pas disponible.");
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "La liste des modèles d'Ollama est invalide.");
            return false;
        }
        catch (InvalidDataException exception)
        {
            _logger.LogWarning(exception, "La réponse de disponibilité d'Ollama dépasse la taille maximale.");
            return false;
        }
    }

    public async Task<AssistantResult> AskAsync(
        string question,
        DashboardSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        return await AskAsync(question, snapshot, RequestTimeout, cancellationToken);
    }

    public async Task<AssistantResult> GenerateDailyReportAsync(
        DateOnly reportDate,
        DashboardSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        var question = $"""
            Rédige le rapport quotidien de l'agence pour le {reportDate:dd/MM/yyyy}.
            Fais une synthèse courte en français, avec les résultats, les points d'attention
            et une recommandation uniquement si les indicateurs la justifient.
            N'invente aucun chiffre et ne mentionne aucune donnée personnelle.
            """;
        return await AskAsync(question, snapshot, DailyReportTimeout, cancellationToken);
    }

    private async Task<AssistantResult> AskAsync(
        string question,
        DashboardSnapshot snapshot,
        TimeSpan requestTimeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (string.IsNullOrWhiteSpace(question))
        {
            return new AssistantResult(null, "Saisissez une question avant d'interroger l'assistant.");
        }

        var normalizedQuestion = question.Trim();
        if (normalizedQuestion.Length > MaximumQuestionLength)
        {
            return new AssistantResult(null, $"La question ne peut dépasser {MaximumQuestionLength} caractères.");
        }

        await _requestLock.WaitAsync(cancellationToken);
        try
        {
            var elapsed = _timeProvider.GetUtcNow() - _lastRequestAt;
            if (elapsed < MinimumRequestInterval)
            {
                return new AssistantResult(null, "Veuillez patienter quelques secondes avant une nouvelle question.");
            }

            _lastRequestAt = _timeProvider.GetUtcNow();
        }
        finally
        {
            _requestLock.Release();
        }

        var prompt = BuildPrompt(normalizedQuestion, snapshot);
        if (Encoding.UTF8.GetByteCount(prompt) > MaximumPromptBytes)
        {
            return new AssistantResult(null, "Les données d'analyse dépassent la taille autorisée.");
        }

        _logger.LogInformation("Interrogation de l'assistant local {Model}.", RequiredModel);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(requestTimeout);
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                new Uri(LocalEndpoint, "api/generate"),
                new
                {
                    model = RequiredModel,
                    system = "Vous êtes un assistant d'analyse d'un tableau de bord. Répondez en français en vous fondant uniquement sur les indicateurs écrits dans le contexte. N'inventez aucun chiffre. Si le chiffre demandé apparaît dans le contexte, restituez-le sans recalcul. Si une information est absente, dites-le. Répondez brièvement. Vous ne pouvez effectuer aucune action.",
                    prompt,
                    stream = false,
                    options = new
                    {
                        temperature = 0,
                        num_predict = 180
                    }
                },
                timeout.Token);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Ollama a répondu avec le statut HTTP {StatusCode}.", response.StatusCode);
                return new AssistantResult(false, "Ollama est indisponible. Rétablissez le service local pour utiliser l'assistant.");
            }

            var body = await ReadBoundedResponseAsync(response, timeout.Token);
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("response", out var responseElement)
                || responseElement.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(responseElement.GetString()))
            {
                _logger.LogWarning("Ollama a retourné une réponse JSON sans texte exploitable.");
                return new AssistantResult(false, "L'assistant n'a pas fourni de réponse exploitable.");
            }

            var answer = responseElement.GetString()!.Trim();
            if (answer.Length > MaximumAnswerLength)
            {
                answer = answer[..MaximumAnswerLength].TrimEnd() + "…";
            }

            _logger.LogInformation("Réponse de l'assistant local reçue.");
            return new AssistantResult(true, answer);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogInformation(exception, "Ollama local n'est pas disponible.");
            return new AssistantResult(false, "Ollama est indisponible sur ce poste. Démarrez Ollama puis réessayez.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("La demande à Ollama a dépassé le délai autorisé.");
            return new AssistantResult(false, "Ollama ne répond pas assez vite. Vérifiez le service local puis réessayez.");
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "Ollama a retourné une réponse JSON invalide.");
            return new AssistantResult(false, "La réponse d'Ollama n'a pas pu être lue.");
        }
        catch (InvalidDataException exception)
        {
            _logger.LogWarning(exception, "La réponse d'Ollama dépasse la taille maximale.");
            return new AssistantResult(false, "La réponse d'Ollama dépasse la taille autorisée.");
        }
    }

    public void Dispose()
    {
        _requestLock.Dispose();
        _httpClient.Dispose();
    }

    private static string BuildPrompt(string question, DashboardSnapshot snapshot)
    {
        var metrics = new List<string>
        {
            $"Départs prévus aujourd'hui : {snapshot.DeparturesToday.ToString(CultureInfo.InvariantCulture)}.",
            $"Départs à venir sur la période : {snapshot.DepartureCount.ToString(CultureInfo.InvariantCulture)}.",
            $"Réservations actives pour ces départs : {snapshot.ActiveReservationCount.ToString(CultureInfo.InvariantCulture)}.",
            $"Taux d'occupation de ces départs : {snapshot.OccupancyPercentage.ToString("0.0", CultureInfo.InvariantCulture)} %."
        };

        if (snapshot.Revenue is { } revenue)
        {
            metrics.Add($"Chiffre d'affaires encaissé sur la période : {revenue.ToString("N0", CultureInfo.GetCultureInfo("fr-FR"))} FCFA.");
            metrics.AddRange(snapshot.TopTravelClasses.Select(item =>
                $"Ventes de la classe {item.Name} : {item.TicketsSold.ToString(CultureInfo.InvariantCulture)} billets."));
            metrics.AddRange(snapshot.Anomalies.Select(item => $"Alerte statistique : {item.Message}"));
        }

        return "Contexte vérifié du tableau de bord (données agrégées) :\n- "
            + string.Join("\n- ", metrics)
            + $"\nQuestion : {question}";
    }

    private static async Task<string> ReadBoundedResponseAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength is > MaximumResponseBytes)
        {
            throw new InvalidDataException("La réponse est trop volumineuse.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[4096];
        while (true)
        {
            var count = await stream.ReadAsync(chunk, cancellationToken);
            if (count == 0)
            {
                break;
            }

            if (buffer.Length + count > MaximumResponseBytes)
            {
                throw new InvalidDataException("La réponse est trop volumineuse.");
            }

            buffer.Write(chunk, 0, count);
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
