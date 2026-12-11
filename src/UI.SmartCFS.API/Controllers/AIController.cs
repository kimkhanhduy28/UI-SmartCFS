using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.AI.DTOs;
using UI.SmartCFS.Application.Features.AI.Interfaces;
using UI.SmartCFS.Infrastructure.Features.AI;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/ai")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class AIController : ControllerBase
{
    private readonly IAIService _service;
    private readonly IAIInferenceService _inference;
    private readonly IOllamaInferenceProvider _ollama;
    private readonly IConfiguration _configuration;

    public AIController(
        IAIService service,
        IAIInferenceService inference,
        IOllamaInferenceProvider ollama,
        IConfiguration configuration)
    {
        _service = service;
        _inference = inference;
        _ollama = ollama;
        _configuration = configuration;
    }

    private Guid? CurrentUserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] AIChatRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { message = "Vui lòng nhập nội dung cần hỏi." });
        if (request.Message.Length > 4000)
            return BadRequest(new { message = "Tin nhắn tối đa 4.000 ký tự." });

        var model = _configuration["AI:Ollama:Model"] ?? "qwen2.5:3b";
        try
        {
            var answer = await _ollama.GenerateAsync(
                model,
                "Chatbot hỗ trợ nghiệp vụ kho CFS/LCL",
                request.Message.Trim(),
                ct);
            return Ok(new { answer, model, mode = "general" });
        }
        catch (InvalidOperationException e)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = e.Message });
        }
        catch (HttpRequestException e)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { message = e.Message });
        }
    }

    [HttpGet("requests")]
    public async Task<IActionResult> GetRequests([FromQuery] string? status, CancellationToken ct)
        => Ok(await _service.GetRequestsAsync(status, ct));

    [HttpPost("requests")]
    public async Task<IActionResult> CreateRequest(CreateAIRequest r, CancellationToken ct)
    {
        try { return Ok(await _service.CreateRequestAsync(r, CurrentUserId, ct)); }
        catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); }
    }

    [HttpPost("requests/{id:guid}/run")]
    public async Task<IActionResult> Run(Guid id, CancellationToken ct)
    {
        try
        {
            await _inference.ExecuteAsync(id, ct);
            return Ok(new { message = "AI inference completed." });
        }
        catch (KeyNotFoundException e) { return NotFound(new { message = e.Message }); }
        catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); }
        catch (HttpRequestException e) { return StatusCode(StatusCodes.Status502BadGateway, new { message = e.Message }); }
    }

    [HttpPost("requests/{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, CompleteAIRequest r, CancellationToken ct)
    {
        try { return Ok(await _service.CompleteRequestAsync(id, r, ct)); }
        catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); }
    }

    [HttpGet("alerts")]
    public async Task<IActionResult> GetAlerts([FromQuery] string? status, [FromQuery] string? severity, CancellationToken ct)
        => Ok(await _service.GetAlertsAsync(status, severity, ct));

    [HttpPost("alerts")]
    public async Task<IActionResult> CreateAlert(CreateAIAlertRequest r, CancellationToken ct)
    {
        try { return Ok(await _service.CreateAlertAsync(r, ct)); }
        catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); }
    }

    [HttpPost("alerts/{id:guid}/resolve")]
    public async Task<IActionResult> ResolveAlert(Guid id, [FromBody] string notes, CancellationToken ct)
    {
        try
        {
            var x = await _service.ResolveAlertAsync(id, notes, CurrentUserId, ct);
            return x is null ? NotFound() : Ok(x);
        }
        catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); }
    }
}

public sealed record AIChatRequest(string Message);
