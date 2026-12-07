using System.Net;
using System.Text;
using System.Text.Json;
using IsshinAsshina.Core.Abstractions;
using IsshinAsshina.Core.Domain;
using IsshinAsshina.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class OllamaAgencyAssistantTests
{
    [Fact]
    public async Task AskAsync_SendsOnlyAggregatedMetricsToTheFixedLocalEndpoint()
    {
        var handler = new RecordingHandler();
        using var assistant = new OllamaAgencyAssistant(
            NullLogger<OllamaAgencyAssistant>.Instance,
            TimeProvider.System,
            handler);

        var result = await assistant.AskAsync("Comment évolue le remplissage ?", CreateSnapshot());

        Assert.True(result.IsAvailable);
        Assert.Equal("Le taux d'occupation est de 25 %.", result.Message);
        Assert.Equal(new Uri("http://127.0.0.1:11434/api/generate"), handler.RequestUri);
        using var request = JsonDocument.Parse(handler.RequestBody);
        var prompt = request.RootElement.GetProperty("prompt").GetString();
        Assert.Contains("25", prompt);
        Assert.Contains("Taux d'occupation de ces départs : 25.0 %.", prompt);
        Assert.Equal(0, request.RootElement.GetProperty("options").GetProperty("temperature").GetInt32());
        Assert.DoesNotContain("Nom de passager", prompt);
    }

    [Fact]
    public async Task GenerateDailyReportAsync_SendsReportDateAndAggregatesToLocalOllama()
    {
        var handler = new RecordingHandler();
        using var assistant = new OllamaAgencyAssistant(
            NullLogger<OllamaAgencyAssistant>.Instance,
            TimeProvider.System,
            handler);
        var reportDate = new DateOnly(2026, 12, 6);

        var result = await assistant.GenerateDailyReportAsync(reportDate, CreateSnapshot());

        Assert.True(result.IsAvailable);
        Assert.Equal(new Uri("http://127.0.0.1:11434/api/generate"), handler.RequestUri);
        using var request = JsonDocument.Parse(handler.RequestBody);
        var prompt = request.RootElement.GetProperty("prompt").GetString();
        Assert.Contains("06/12/2026", prompt);
        Assert.Contains("Chiffre d'affaires encaissé sur la période", prompt);
    }

    [Fact]
    public async Task AskAsync_RejectsOversizedQuestionsAndRateLimitsRequests()
    {
        var handler = new RecordingHandler();
        using var assistant = new OllamaAgencyAssistant(
            NullLogger<OllamaAgencyAssistant>.Instance,
            TimeProvider.System,
            handler);

        var tooLong = await assistant.AskAsync(new string('x', 1001), CreateSnapshot());
        var accepted = await assistant.AskAsync("Résumé ?", CreateSnapshot());
        var rateLimited = await assistant.AskAsync("Encore ?", CreateSnapshot());

        Assert.Null(tooLong.IsAvailable);
        Assert.True(accepted.IsAvailable);
        Assert.Null(rateLimited.IsAvailable);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task IsAvailableAsync_ReportsAnUnavailableLocalServerWithoutThrowing()
    {
        using var assistant = new OllamaAgencyAssistant(
            NullLogger<OllamaAgencyAssistant>.Instance,
            TimeProvider.System,
            new RecordingHandler(HttpStatusCode.ServiceUnavailable));

        Assert.False(await assistant.IsAvailableAsync());
    }

    [Fact]
    public async Task IsAvailableAsync_RequiresTheConfiguredModelToBeInstalled()
    {
        using var assistant = new OllamaAgencyAssistant(
            NullLogger<OllamaAgencyAssistant>.Instance,
            TimeProvider.System,
            new RecordingHandler());

        Assert.True(await assistant.IsAvailableAsync());
    }

    [Fact]
    public async Task IsAvailableAsync_ReportsUnavailableWhenTheConfiguredModelIsMissing()
    {
        using var assistant = new OllamaAgencyAssistant(
            NullLogger<OllamaAgencyAssistant>.Instance,
            TimeProvider.System,
            new RecordingHandler(modelInstalled: false));

        Assert.False(await assistant.IsAvailableAsync());
    }

    [Fact]
    public void Assistant_CanBeResolvedFromTheApplicationServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IAgencyAssistant, OllamaAgencyAssistant>();
        using var provider = services.BuildServiceProvider();

        Assert.IsType<OllamaAgencyAssistant>(provider.GetRequiredService<IAgencyAssistant>());
    }

    private static DashboardSnapshot CreateSnapshot() => new(
        50000m,
        3,
        12,
        30,
        25m,
        [],
        [new DashboardTravelClassSales("Confort", 4)],
        [],
        []);

    private sealed class RecordingHandler(
        HttpStatusCode statusCode = HttpStatusCode.OK,
        bool modelInstalled = true) : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }
        public string RequestBody { get; private set; } = string.Empty;
        public int RequestCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            RequestUri = request.RequestUri;
            if (request.Content is not null)
            {
                RequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            var body = request.RequestUri?.AbsolutePath == "/api/tags"
                ? modelInstalled
                    ? """{"models":[{"name":"llama3.2:1b"}]}"""
                    : """{"models":[{"name":"qwen2.5:7b"}]}"""
                : """{"response":"Le taux d'occupation est de 25 %."}""";
            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }
}
