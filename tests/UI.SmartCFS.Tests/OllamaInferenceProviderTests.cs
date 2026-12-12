using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using UI.SmartCFS.Infrastructure.Features.AI;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class OllamaInferenceProviderTests
{
    [Fact]
    public async Task DoesNotExposeRawProviderErrorBody()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("internal-secret-provider-detail")
        });
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AI:Ollama:BaseUrl"] = "http://localhost:11434"
            })
            .Build();
        var provider = new OllamaInferenceProvider(client, configuration);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            provider.GenerateAsync("qwen2.5:3b", "test", "cargo", CancellationToken.None));

        Assert.Equal(HttpStatusCode.InternalServerError, error.StatusCode);
        Assert.DoesNotContain("internal-secret-provider-detail", error.Message);
    }

    [Fact]
    public async Task ReturnsMessageContentFromSuccessfulResponse()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"message":{"role":"assistant","content":"Đã phân tích."}}""",
                Encoding.UTF8,
                "application/json")
        });
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AI:Ollama:BaseUrl"] = "http://localhost:11434/"
            })
            .Build();
        var provider = new OllamaInferenceProvider(client, configuration);

        var result = await provider.GenerateAsync(
            "qwen2.5:3b", "cargo-analysis", "Cargo DEMO-001", CancellationToken.None);

        Assert.Equal("Đã phân tích.", result);
        Assert.Equal("http://localhost:11434/api/chat", handler.RequestUri!.ToString());
    }

    private sealed class RecordingHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            return Task.FromResult(responseFactory(request));
        }
    }
}
