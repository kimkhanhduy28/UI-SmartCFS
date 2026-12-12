using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using UI.SmartCFS.Infrastructure.Features.AI;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class OpenAIInferenceProviderTests
{
    [Fact]
    public async Task SendsResponsesRequestWithBearerKeyAndReturnsOutputText()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"output":[{"type":"message","content":[{"type":"output_text","text":"Phân tích hoàn tất."}]}]}""",
                Encoding.UTF8,
                "application/json")
        });
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AI:OpenAI:ApiKey"] = "test-secret"
            })
            .Build();
        var provider = new OpenAIInferenceProvider(client, configuration);

        var result = await provider.GenerateAsync(
            "gpt-4.1-mini", "cargo-analysis", "Cargo DEMO-001", CancellationToken.None);

        Assert.Equal("Phân tích hoàn tất.", result);
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("https://api.openai.com/v1/responses", handler.RequestUri!.ToString());
        Assert.Equal("Bearer", handler.AuthorizationScheme);
        Assert.Equal("test-secret", handler.AuthorizationParameter);
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("gpt-4.1-mini", body.RootElement.GetProperty("model").GetString());
        Assert.False(body.RootElement.GetProperty("store").GetBoolean());
    }

    [Fact]
    public async Task RejectsMissingApiKeyBeforeMakingRequest()
    {
        var handler = new RecordingHandler(_ => throw new InvalidOperationException("Request should not be sent."));
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();
        var provider = new OpenAIInferenceProvider(client, configuration);
        var originalKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        try
        {
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", null);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                provider.GenerateAsync("gpt-4.1-mini", "test", null, CancellationToken.None));
            Assert.Contains("OPENAI_API_KEY", error.Message);
            Assert.Null(handler.Method);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", originalKey);
        }
    }

    [Fact]
    public async Task ConvertsApiErrorsToHttpRequestExceptionWithoutExposingResponseBody()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("sensitive-provider-error")
        });
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AI:OpenAI:ApiKey"] = "test-secret"
            })
            .Build();
        var provider = new OpenAIInferenceProvider(client, configuration);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            provider.GenerateAsync("gpt-4.1-mini", "test", null, CancellationToken.None));

        Assert.Equal(HttpStatusCode.TooManyRequests, error.StatusCode);
        Assert.DoesNotContain("sensitive-provider-error", error.Message);
        Assert.DoesNotContain("test-secret", error.Message);
    }


    [Fact]
    public async Task RejectsSuccessfulResponseWithMissingOutputArray()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"id":"resp_test","status":"completed"}""", Encoding.UTF8, "application/json")
        });
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AI:OpenAI:ApiKey"] = "test-secret" })
            .Build();
        var provider = new OpenAIInferenceProvider(client, configuration);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.GenerateAsync("gpt-4.1-mini", "test", null, CancellationToken.None));

        Assert.Contains("output", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RejectsSuccessfulResponseWithoutOutputText()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"output":[{"type":"message","content":[{"type":"refusal","refusal":"Không thể thực hiện."}]}]}""",
                Encoding.UTF8,
                "application/json")
        });
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AI:OpenAI:ApiKey"] = "test-secret" })
            .Build();
        var provider = new OpenAIInferenceProvider(client, configuration);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.GenerateAsync("gpt-4.1-mini", "test", null, CancellationToken.None));

        Assert.Contains("văn bản", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CombinesAllOutputTextPartsInResponseOrder()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"output":[{"type":"message","content":[{"type":"output_text","text":"Dòng một."},{"type":"output_text","text":"Dòng hai."}]}]}""",
                Encoding.UTF8,
                "application/json")
        });
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AI:OpenAI:ApiKey"] = "test-secret" })
            .Build();
        var provider = new OpenAIInferenceProvider(client, configuration);

        var result = await provider.GenerateAsync("gpt-4.1-mini", "test", "dữ liệu", CancellationToken.None);

        Assert.Equal($"Dòng một.{Environment.NewLine}Dòng hai.", result);
    }

    [Fact]
    public async Task RejectsMalformedJsonResponse()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{not-json", Encoding.UTF8, "application/json")
        });
        using var client = new HttpClient(handler);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AI:OpenAI:ApiKey"] = "test-secret" })
            .Build();
        var provider = new OpenAIInferenceProvider(client, configuration);

        await Assert.ThrowsAsync<JsonException>(() =>
            provider.GenerateAsync("gpt-4.1-mini", "test", null, CancellationToken.None));
    }

    private sealed class RecordingHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public Uri? RequestUri { get; private set; }
        public string? AuthorizationScheme { get; private set; }
        public string? AuthorizationParameter { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Method = request.Method;
            RequestUri = request.RequestUri;
            AuthorizationScheme = request.Headers.Authorization?.Scheme;
            AuthorizationParameter = request.Headers.Authorization?.Parameter;
            Body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            return responseFactory(request);
        }
    }
}
