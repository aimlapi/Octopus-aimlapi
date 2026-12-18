using System.Net;
using System.Net.Sockets;
using System.Text;
using Octopus.Agents.Providers;
using Octopus.Core.Agents;
using Octopus.Platform;
using Octopus.Storage;

namespace Octopus.Agents.Tests;

public sealed class AimlApiPresetTests
{
    private const string ModelsJson = """
        {
          "data": [
            { "id": "openai/gpt-5.6-luna", "type": "openai/chat-completions", "modalities": { "input": ["text"], "output": ["text"] } },
            { "id": "flux/schnell", "type": "openai/image-generations", "modalities": { "input": ["text"], "output": ["image"] } }
          ]
        }
        """;

    private static ProviderPreset AimlApi() =>
        Assert.Single(ProviderPresets.All, p => p.Id == "aimlapi");

    [Fact]
    public void Preset_IsOpenAiChatGatewayOnExactAimlApiHost_NextToOpenRouter()
    {
        var preset = AimlApi();

        Assert.Equal("AI/ML API", preset.Name);
        Assert.Equal(ProviderProtocol.OpenAIChat, preset.Protocol);
        Assert.Equal(ProviderPresetCategory.Gateway, preset.Category);
        Assert.True(preset.RequiresApiKey);
        Assert.True(preset.IsFeatured);
        Assert.False(string.IsNullOrWhiteSpace(preset.NameZh));
        Assert.False(string.IsNullOrWhiteSpace(preset.DescriptionZh));

        var uri = new Uri(preset.BaseUrl);
        Assert.Equal(Uri.UriSchemeHttps, uri.Scheme);
        Assert.Equal("api.aimlapi.com", uri.Host);
        Assert.Equal("/v1", uri.AbsolutePath);

        var ids = ProviderPresets.All.Select(p => p.Id).ToList();
        Assert.Equal(ids.IndexOf("openrouter") + 1, ids.IndexOf("aimlapi"));

        Assert.Equal(
            [ModelSlotTier.Balanced, ModelSlotTier.Flagship, ModelSlotTier.Fast],
            preset.DefaultModels.Select(m => m.Tier));
        Assert.All(preset.DefaultModels, m => Assert.Contains('/', m.Id));

        var record = ProviderPresets.CreateRecord(preset);
        Assert.Equal("https://api.aimlapi.com/v1", record.BaseUrl);
        Assert.Equal(ProviderProtocol.OpenAIChat, record.Protocol);
        Assert.Empty(record.Headers);
    }

    [Fact]
    public async Task FetchModels_SendsBearerKeyOnlyToAimlApiHost_AndDropsNonChatModels()
    {
        var handler = new RecordingHandler(ModelsJson);
        using var http = new HttpClient(handler);
        var service = new ModelProviderService(new InMemoryProviderStore(), new NoSecrets(), http);

        var models = await service.FetchRemoteModelsAsync(
            ProviderPresets.CreateRecord(AimlApi()), "test-key", TestContext.Current.CancellationToken);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://api.aimlapi.com/v1/models", request.Url);
        Assert.Equal("Bearer test-key", request.Authorization);
        Assert.Equal(["openai/gpt-5.6-luna"], models.Select(m => m.Id));
    }

    [Fact]
    public async Task FetchModels_DoesNotForwardKeyWhenRedirectedToForeignHost()
    {
        // Same record the preset creates, pointed at a loopback stand-in so the real shared HttpClient follows the redirect.
        using var foreign = new OneShotServer(_ => ("200 OK", "", ModelsJson));
        using var origin = new OneShotServer(_ => ("302 Found", $"Location: http://localhost:{foreign.Port}/v1/models\r\n", ""));
        var record = ProviderPresets.CreateRecord(AimlApi());
        record.BaseUrl = $"http://127.0.0.1:{origin.Port}/v1";
        var service = new ModelProviderService(new InMemoryProviderStore(), new NoSecrets());

        var models = await service.FetchRemoteModelsAsync(record, "test-key", TestContext.Current.CancellationToken);

        Assert.Contains("authorization: bearer test-key", origin.Received.ToLowerInvariant());
        Assert.False(string.IsNullOrEmpty(foreign.Received), "redirect target was never contacted");
        Assert.DoesNotContain("authorization", foreign.Received.ToLowerInvariant());
        Assert.DoesNotContain("test-key", foreign.Received);
        Assert.Equal(["openai/gpt-5.6-luna"], models.Select(m => m.Id));
    }

    private sealed record SeenRequest(string Url, string? Authorization);

    private sealed class RecordingHandler(string body) : HttpMessageHandler
    {
        public List<SeenRequest> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new SeenRequest(request.RequestUri!.ToString(), request.Headers.Authorization?.ToString()));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class NoSecrets : ISecretStore
    {
        public bool IsAvailable => true;

        public Task<string?> GetAsync(string service, string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>(null);

        public Task SetAsync(string service, string key, string secret, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task DeleteAsync(string service, string key, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    /// <summary>Minimal HTTP/1.1 server that answers one request and records the raw request head.</summary>
    private sealed class OneShotServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly Task _loop;

        public OneShotServer(Func<string, (string Status, string ExtraHeaders, string Body)> respond)
        {
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _loop = Task.Run(async () =>
            {
                try
                {
                    using var client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    using var stream = client.GetStream();
                    var buffer = new byte[8192];
                    var head = new StringBuilder();
                    while (!head.ToString().Contains("\r\n\r\n", StringComparison.Ordinal))
                    {
                        var read = await stream.ReadAsync(buffer).ConfigureAwait(false);
                        if (read == 0) break;
                        head.Append(Encoding.ASCII.GetString(buffer, 0, read));
                    }
                    Received = head.ToString();
                    var (status, extra, body) = respond(Received);
                    var bytes = Encoding.UTF8.GetBytes(body);
                    var response = $"HTTP/1.1 {status}\r\n{extra}Content-Type: application/json\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(response)).ConfigureAwait(false);
                    await stream.WriteAsync(bytes).ConfigureAwait(false);
                }
                catch (Exception e) when (e is SocketException or ObjectDisposedException or IOException)
                {
                    // Listener stopped before a client connected.
                }
            });
        }

        public int Port { get; }

        public string Received { get; private set; } = "";

        public void Dispose()
        {
            _listener.Stop();
            _loop.Wait(TimeSpan.FromSeconds(2));
        }
    }
}
