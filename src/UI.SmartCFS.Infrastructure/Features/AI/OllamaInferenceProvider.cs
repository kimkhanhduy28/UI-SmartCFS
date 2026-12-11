using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace UI.SmartCFS.Infrastructure.Features.AI;

public interface IOllamaInferenceProvider
{
    Task<string> GenerateAsync(string model, string taskType, string? inputData, CancellationToken cancellationToken);
}

public sealed class OllamaInferenceProvider : IOllamaInferenceProvider
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public OllamaInferenceProvider(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    public async Task<string> GenerateAsync(string model, string taskType, string? inputData, CancellationToken cancellationToken)
    {
        var baseUrl = _configuration["AI:Ollama:BaseUrl"]?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new InvalidOperationException("Chưa cấu hình AI:Ollama:BaseUrl.");

        var prompt = $"""
            Bạn là trợ lý AI nghiệp vụ cho hệ thống quản lý kho CFS/LCL.
            Loại tác vụ: {taskType}.
            Phân tích dữ liệu đầu vào, nêu rõ kết luận, căn cứ và các điểm chưa chắc chắn.
            Không tự bịa dữ liệu hoặc khẳng định kết quả kiểm định/chứng từ nếu đầu vào không đủ.
            Trả lời bằng tiếng Việt, có cấu trúc và ưu tiên JSON hợp lệ nếu tác vụ yêu cầu dữ liệu có cấu trúc.

            Dữ liệu đầu vào:
            {inputData ?? "(Không có dữ liệu đầu vào)"}
            """;

        using var response = await _httpClient.PostAsJsonAsync(
            $"{baseUrl}/api/chat",
            new
            {
                model,
                stream = false,
                messages = new[]
                {
                    new { role = "system", content = "Bạn hỗ trợ nghiệp vụ logistics, kho CFS và hàng LCL. Kết quả chỉ mang tính hỗ trợ, con người phải xác nhận quyết định vận hành." },
                    new { role = "user", content = prompt }
                }
            },
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new HttpRequestException($"Ollama trả về HTTP {(int)response.StatusCode}: {detail[..Math.Min(detail.Length, 500)]}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!document.RootElement.TryGetProperty("message", out var message) ||
            !message.TryGetProperty("content", out var content) ||
            content.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(content.GetString()))
        {
            throw new InvalidOperationException("Ollama không trả về nội dung suy luận hợp lệ.");
        }

        return content.GetString()!;
    }
}
