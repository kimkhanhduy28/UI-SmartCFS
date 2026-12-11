using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Domain.Entities.AI;
using UI.SmartCFS.Application.Features.Documents.Interfaces;
using UI.SmartCFS.Infrastructure.Features.Documents;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/documents")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class DocumentOcrController : ControllerBase
{
    private readonly IHttpClientFactory _clients;
    private readonly IConfiguration _configuration;
    private readonly IDocumentService _documents;
    private readonly IDocumentFileStorage _storage;
    private readonly AppDbContext _db;

    public DocumentOcrController(IHttpClientFactory clients, IConfiguration configuration,
        IDocumentService documents, IDocumentFileStorage storage, AppDbContext db)
    {
        _clients = clients;
        _configuration = configuration;
        _documents = documents;
        _storage = storage;
        _db = db;
    }

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpPost("{id:guid}/ocr")]
    public async Task<IActionResult> RecognizeStoredDocument(Guid id, CancellationToken ct)
    {
        var document = await _documents.GetDocumentAsync(id, ct);
        if (document is null) return NotFound(new { message = "Không tìm thấy hồ sơ chứng từ." });
        if (string.IsNullOrWhiteSpace(document.FilePath) || string.IsNullOrWhiteSpace(document.FileName))
            return Conflict(new { message = "Hồ sơ chưa có tệp. Hãy tải tệp lên trước khi chạy OCR." });
        var extension = Path.GetExtension(document.FileName).ToLowerInvariant();
        var supported = new[] { ".pdf", ".png", ".jpg", ".jpeg", ".tif", ".tiff" };
        if (!supported.Contains(extension))
            return BadRequest(new { message = "OCR chỉ hỗ trợ PDF, PNG, JPG và TIFF. Tệp gốc vẫn được lưu trong hồ sơ." });
        if (document.FileSize > 20 * 1024 * 1024)
            return BadRequest(new { message = "Tệp vượt quá giới hạn OCR 20 MB." });

        await using var stream = await _storage.OpenReadAsync(document.FilePath, ct);
        if (stream is null) return NotFound(new { message = "Không tìm thấy tệp trong kho lưu trữ." });

        using var content = new MultipartFormDataContent();
        using var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(document.FileType) ? "application/octet-stream" : document.FileType);
        content.Add(fileContent, "file", Path.GetFileName(document.FileName));
        return await SendToOcrAsync(content, id, document.FileName, ct);
    }

    [HttpPost("ocr")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> RecognizeUpload(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length <= 0)
            return BadRequest(new { message = "Vui lòng chọn tệp chứng từ." });
        if (file.Length > 20 * 1024 * 1024)
            return BadRequest(new { message = "Tệp vượt quá giới hạn 20 MB." });
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!new[] { ".pdf", ".png", ".jpg", ".jpeg", ".tif", ".tiff" }.Contains(extension))
            return BadRequest(new { message = "OCR chỉ hỗ trợ PDF, PNG, JPG và TIFF." });

        using var content = new MultipartFormDataContent();
        await using var stream = file.OpenReadStream();
        using var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType);
        content.Add(fileContent, "file", Path.GetFileName(file.FileName));
        return await SendToOcrAsync(content, null, Path.GetFileName(file.FileName), ct);
    }

    [HttpGet("{id:guid}/ocr-history")]
    public async Task<IActionResult> GetOcrHistory(Guid id, CancellationToken ct)
    {
        if (await _documents.GetDocumentAsync(id, ct) is null) return NotFound();
        var marker = $"\"documentId\":\"{id:D}\"";
        var requests = await _db.AIRequests.AsNoTracking()
            .Where(x => x.TaskType == "DocumentOCR" && x.InputData != null && x.InputData.Contains(marker))
            .OrderByDescending(x => x.RequestedAt)
            .Take(50)
            .ToListAsync(ct);
        var ids = requests.Select(x => x.Id).ToArray();
        var results = await _db.AIResults.AsNoTracking().Where(x => ids.Contains(x.AIRequestId)).ToListAsync(ct);
        return Ok(requests.Select(request => new
        {
            request.Id, request.RequestCode, request.ModelName, request.Status,
            request.RequestedAt, request.CompletedAt, request.ErrorMessage,
            result = results.Where(x => x.AIRequestId == request.Id)
                .OrderByDescending(x => x.GeneratedAt)
                .Select(x => new { x.Id, x.ResultType, x.OutputData, x.ConfidenceScore, x.Explanation, x.GeneratedAt, x.Status })
                .FirstOrDefault()
        }));
    }

    [HttpPut("{id:guid}/ocr-history/{requestId:guid}/review")]
    public async Task<IActionResult> ReviewOcrResult(Guid id, Guid requestId, ReviewOcrResultRequest input, CancellationToken ct)
    {
        if (input.Fields is null || input.Fields.Count == 0)
            return BadRequest(new { message = "Không có trường dữ liệu nào được gửi để xác nhận." });
        if (input.Fields.Count > 50 || input.Fields.Any(x => string.IsNullOrWhiteSpace(x.Key) || x.Key.Length > 100 || (x.Value?.Length ?? 0) > 1000))
            return BadRequest(new { message = "Dữ liệu rà soát không hợp lệ hoặc vượt giới hạn." });

        var document = await _documents.GetDocumentAsync(id, ct);
        if (document is null) return NotFound(new { message = "Không tìm thấy hồ sơ chứng từ." });

        var request = await _db.AIRequests.FirstOrDefaultAsync(x =>
            x.Id == requestId && x.TaskType == "DocumentOCR", ct);
        if (request is null || string.IsNullOrWhiteSpace(request.InputData))
            return NotFound(new { message = "Không tìm thấy lần chạy OCR." });

        try
        {
            using var inputData = JsonDocument.Parse(request.InputData);
            if (!inputData.RootElement.TryGetProperty("documentId", out var documentIdElement) ||
                documentIdElement.ValueKind != JsonValueKind.String ||
                !Guid.TryParse(documentIdElement.GetString(), out var linkedDocumentId) ||
                linkedDocumentId != id)
                return NotFound(new { message = "Lần chạy OCR không thuộc hồ sơ chứng từ này." });
        }
        catch (JsonException)
        {
            return Conflict(new { message = "Dữ liệu liên kết OCR bị lỗi, không thể xác nhận." });
        }

        var result = await _db.AIResults
            .Where(x => x.AIRequestId == request.Id && x.ResultType == "DocumentOCR")
            .OrderByDescending(x => x.GeneratedAt)
            .FirstOrDefaultAsync(ct);
        if (result is null || string.IsNullOrWhiteSpace(result.OutputData))
            return Conflict(new { message = "Lần chạy OCR chưa có kết quả để rà soát." });

        JsonObject output;
        try
        {
            output = JsonNode.Parse(result.OutputData) as JsonObject
                ?? throw new JsonException("OCR output must be a JSON object.");
        }
        catch (JsonException)
        {
            return Conflict(new { message = "Kết quả OCR không đúng định dạng JSON." });
        }

        var extracted = output["extractedFields"] as JsonObject;
        if (extracted is null)
            return Conflict(new { message = "Kết quả OCR không có nhóm trường trích xuất." });

        foreach (var field in input.Fields)
        {
            if (!extracted.ContainsKey(field.Key))
                return BadRequest(new { message = $"Trường '{field.Key}' không tồn tại trong kết quả OCR." });
            extracted[field.Key] = OcrReviewFieldNormalizer.Normalize(field.Key, field.Value);
        }

        output["review"] = new JsonObject
        {
            ["status"] = "Reviewed",
            ["reviewedAt"] = DateTime.UtcNow.ToString("O"),
            ["reviewedBy"] = CurrentUserId?.ToString()
        };
        result.OutputData = output.ToJsonString();
        result.Status = "Reviewed";
        result.Explanation = "Các trường trích xuất đã được nhân viên rà soát và hiệu chỉnh.";
        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            requestId = request.Id,
            status = result.Status,
            reviewedAt = output["review"]?["reviewedAt"]?.GetValue<string>(),
            extractedFields = extracted
        });
    }

    [HttpGet("{id:guid}/ocr-history/{requestId:guid}/reconciliation")]
    public async Task<IActionResult> ReconcileReviewedOcr(Guid id, Guid requestId, CancellationToken ct)
    {
        var document = await _documents.GetDocumentAsync(id, ct);
        if (document is null) return NotFound(new { message = "Không tìm thấy hồ sơ chứng từ." });

        var request = await _db.AIRequests.AsNoTracking().FirstOrDefaultAsync(x =>
            x.Id == requestId && x.TaskType == "DocumentOCR" && x.InputData != null &&
            x.InputData.Contains($"\"documentId\":\"{id:D}\""), ct);
        if (request is null) return NotFound(new { message = "Không tìm thấy lần OCR thuộc hồ sơ này." });

        var savedResult = await _db.AIResults.AsNoTracking()
            .Where(x => x.AIRequestId == requestId && x.ResultType == "DocumentOCR")
            .OrderByDescending(x => x.GeneratedAt)
            .FirstOrDefaultAsync(ct);
        if (savedResult is null || string.IsNullOrWhiteSpace(savedResult.OutputData))
            return Conflict(new { message = "Lần OCR chưa có kết quả để đối chiếu." });

        JsonDocument parsed;
        try { parsed = JsonDocument.Parse(savedResult.OutputData); }
        catch (JsonException) { return Conflict(new { message = "Kết quả OCR bị lỗi định dạng." }); }
        using (parsed)
        {
            var root = parsed.RootElement;
            if (!root.TryGetProperty("review", out var review) ||
                !review.TryGetProperty("status", out var reviewStatus) ||
                reviewStatus.GetString() != "Reviewed")
                return Conflict(new { message = "Nhân viên phải rà soát và lưu kết quả OCR trước khi đối chiếu." });

            if (!root.TryGetProperty("extractedFields", out var fields))
                return Conflict(new { message = "Kết quả OCR không có dữ liệu trích xuất." });

            string? blNumber = fields.TryGetProperty("billOfLadingNumber", out var bl) && bl.ValueKind == JsonValueKind.String
                ? bl.GetString()?.Trim() : null;
            var containerNumbers = new List<string>();
            if (fields.TryGetProperty("containerNumbers", out var containers) && containers.ValueKind == JsonValueKind.Array)
                containerNumbers = containers.EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.String)
                    .Select(x => (x.GetString() ?? string.Empty).Replace(" ", string.Empty).ToUpperInvariant())
                    .Where(x => x.Length > 0).Distinct().Take(50).ToList();

            var billMatches = string.IsNullOrWhiteSpace(blNumber)
                ? new List<OcrBillMatch>()
                : await (from bill in _db.BillOfLadings.AsNoTracking()
                         join shipment in _db.Shipments.AsNoTracking() on bill.ShipmentId equals shipment.Id
                         where bill.BLNumber == blNumber
                         select new OcrBillMatch(bill.Id, bill.BLNumber, bill.ShipmentId, shipment.ShipmentCode, shipment.CustomerId))
                    .Take(10).ToListAsync(ct);

            var containerMatches = containerNumbers.Count == 0
                ? new List<OcrContainerMatch>()
                : await _db.Containers.AsNoTracking()
                    .Where(x => containerNumbers.Contains(x.ContainerNumber.Replace(" ", "").ToUpper()))
                    .Select(x => new OcrContainerMatch(x.Id, x.ContainerNumber, x.ContainerType, x.Status))
                    .Take(50).ToListAsync(ct);

            var linkedShipment = document.ShipmentId.HasValue
                ? await _db.Shipments.AsNoTracking()
                    .Where(x => x.Id == document.ShipmentId.Value)
                    .Select(x => new { x.Id, x.ShipmentCode, x.CustomerId, x.Status })
                    .FirstOrDefaultAsync(ct)
                : null;

            return Ok(new
            {
                documentId = id,
                requestId,
                reviewStatus = "Reviewed",
                extractedBillOfLadingNumber = blNumber,
                extractedContainerNumbers = containerNumbers,
                linkedShipment,
                billOfLadingMatches = billMatches,
                containerMatches,
                warnings = new[]
                {
                    billMatches.Count == 0 && !string.IsNullOrWhiteSpace(blNumber) ? "Không tìm thấy vận đơn trùng số; cần nhân viên kiểm tra hoặc tạo hồ sơ vận đơn." : null,
                    containerNumbers.Count > 0 && containerMatches.Count != containerNumbers.Count ? "Một hoặc nhiều container chưa có trong danh mục; cần xác minh trước khi lập phiếu nhập." : null,
                    document.ShipmentId.HasValue && billMatches.Count > 0 && billMatches.All(x => x.ShipmentId != document.ShipmentId.Value) ? "Vận đơn khớp đang thuộc lô hàng khác với lô được liên kết trên chứng từ." : null
                }.Where(x => x is not null)
            });
        }
    }

    [HttpPost("{id:guid}/ocr-history/{requestId:guid}/inbound-draft")]
    public async Task<IActionResult> CreateInboundDraftFromReviewedOcr(Guid id, Guid requestId,
        CreateOcrInboundDraftRequest input, CancellationToken ct)
    {
        if (input.ShipmentId == Guid.Empty || input.ContainerId == Guid.Empty)
            return BadRequest(new { message = "Phải chọn lô hàng và container hợp lệ." });

        var document = await _documents.GetDocumentAsync(id, ct);
        if (document is null) return NotFound(new { message = "Không tìm thấy hồ sơ chứng từ." });

        var request = await _db.AIRequests.AsNoTracking().FirstOrDefaultAsync(x =>
            x.Id == requestId && x.TaskType == "DocumentOCR" && x.InputData != null &&
            x.InputData.Contains($"\"documentId\":\"{id:D}\""), ct);
        if (request is null) return NotFound(new { message = "Không tìm thấy lần OCR thuộc hồ sơ này." });

        var result = await _db.AIResults.AsNoTracking()
            .Where(x => x.AIRequestId == requestId && x.ResultType == "DocumentOCR")
            .OrderByDescending(x => x.GeneratedAt).FirstOrDefaultAsync(ct);
        if (result is null || string.IsNullOrWhiteSpace(result.OutputData))
            return Conflict(new { message = "Lần OCR chưa có kết quả." });

        JsonDocument parsed;
        try { parsed = JsonDocument.Parse(result.OutputData); }
        catch (JsonException) { return Conflict(new { message = "Kết quả OCR không hợp lệ." }); }
        using (parsed)
        {
            var root = parsed.RootElement;
            if (!root.TryGetProperty("review", out var review) ||
                !review.TryGetProperty("status", out var reviewStatus) ||
                reviewStatus.GetString() != "Reviewed")
                return Conflict(new { message = "Phải rà soát và lưu kết quả OCR trước khi lập phiếu nhập." });

            if (!root.TryGetProperty("extractedFields", out var fields))
                return Conflict(new { message = "Kết quả OCR không có dữ liệu trích xuất." });

            var blNumber = fields.TryGetProperty("billOfLadingNumber", out var bl) &&
                bl.ValueKind == JsonValueKind.String ? bl.GetString()?.Trim() : null;
            if (string.IsNullOrWhiteSpace(blNumber))
                return Conflict(new { message = "Chứng từ chưa có số vận đơn để đối chiếu." });

            var bill = await _db.BillOfLadings.AsNoTracking()
                .FirstOrDefaultAsync(x => x.BLNumber == blNumber, ct);
            if (bill is null)
                return Conflict(new { message = "Chưa có vận đơn tương ứng trong hệ thống. Hãy tạo hoặc liên kết vận đơn trước." });
            if (bill.ShipmentId != input.ShipmentId)
                return Conflict(new { message = "Lô hàng chọn không khớp với lô hàng của vận đơn." });
            if (document.ShipmentId.HasValue && document.ShipmentId.Value != input.ShipmentId)
                return Conflict(new { message = "Lô hàng chọn không khớp với lô hàng đã liên kết trên chứng từ." });

            var extractedContainers = new List<string>();
            if (fields.TryGetProperty("containerNumbers", out var containers) &&
                containers.ValueKind == JsonValueKind.Array)
                extractedContainers = containers.EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.String)
                    .Select(x => (x.GetString() ?? "").Replace(" ", "").ToUpperInvariant())
                    .Where(x => x.Length > 0).Distinct().Take(50).ToList();

            var container = await _db.Containers.FirstOrDefaultAsync(x => x.Id == input.ContainerId, ct);
            if (container is null) return Conflict(new { message = "Container đã chọn không tồn tại." });
            var normalizedContainer = container.ContainerNumber.Replace(" ", "").ToUpperInvariant();
            if (!extractedContainers.Contains(normalizedContainer))
                return Conflict(new { message = "Container đã chọn không xuất hiện trong kết quả OCR đã rà soát." });

            var shipmentExists = await _db.Shipments.AnyAsync(x => x.Id == input.ShipmentId, ct);
            if (!shipmentExists) return Conflict(new { message = "Lô hàng không tồn tại." });

            // Serialize the idempotency check and insert so concurrent retries cannot
            // create duplicate draft receipts for the same OCR request.
            await using var transaction = await _db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, ct);
            var receiptCode = "OCR-" + requestId.ToString("N");
            var existing = await _db.InboundReceipts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.ReceiptCode == receiptCode, ct);
            if (existing is not null)
            {
                await transaction.CommitAsync(ct);
                return Ok(new { created = false, message = "Phiếu nhập nháp đã được tạo trước đó.", receiptId = existing.Id,
                    receiptCode = existing.ReceiptCode, status = existing.Status });
            }

            var receipt = new UI.SmartCFS.Domain.Entities.Inbound.InboundReceipt
            {
                ReceiptCode = receiptCode,
                ShipmentId = input.ShipmentId,
                ContainerId = input.ContainerId,
                ReceivedAt = DateTime.UtcNow,
                ReceivedBy = CurrentUserId,
                Status = "Pending",
                Notes = $"Tạo từ OCR đã rà soát. DocumentId={id}; OCRRequestId={requestId}. Chưa xác nhận số lượng thực tế."
            };
            _db.InboundReceipts.Add(receipt);
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Created($"/api/inbound/receipts?shipmentId={input.ShipmentId}",
                new { created = true, receiptId = receipt.Id, receipt.ReceiptCode, receipt.Status,
                    message = "Đã tạo phiếu nhập chờ kiểm đếm. Chưa phát sinh tồn kho." });
        }
    }

    private async Task<IActionResult> SendToOcrAsync(MultipartFormDataContent content,
        Guid? documentId, string fileName, CancellationToken ct)
    {
        var request = new AIRequest
        {
            RequestCode = "OCR-" + Guid.NewGuid().ToString("N"),
            ModelName = "PaddleOCR",
            TaskType = "DocumentOCR",
            InputData = JsonSerializer.Serialize(new { documentId, fileName }),
            RequestedBy = CurrentUserId,
            Status = "Processing",
            StartedAt = DateTime.UtcNow
        };
        _db.AIRequests.Add(request);
        await _db.SaveChangesAsync(ct);

        var baseUrl = _configuration["DocumentOcr:BaseUrl"] ?? "http://127.0.0.1:8001";
        try
        {
            var client = _clients.CreateClient("DocumentOcr");
            using var response = await client.PostAsync($"{baseUrl.TrimEnd('/')}/ocr", content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (response.IsSuccessStatusCode)
            {
                request.Status = "Completed";
                request.CompletedAt = DateTime.UtcNow;
                _db.AIResults.Add(new AIResult
                {
                    AIRequestId = request.Id,
                    ResultType = "DocumentOCR",
                    OutputData = body,
                    Status = "Completed",
                    GeneratedAt = DateTime.UtcNow
                });
            }
            else
            {
                request.Status = "Failed";
                request.ErrorMessage = $"OCR service returned HTTP {(int)response.StatusCode}.";
                request.CompletedAt = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(ct);
            return new ContentResult
            {
                StatusCode = (int)response.StatusCode,
                ContentType = "application/json; charset=utf-8",
                Content = body
            };
        }
        catch (HttpRequestException)
        {
            request.Status = "Failed";
            request.ErrorMessage = "OCR service is unavailable.";
            request.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Dịch vụ OCR chưa hoạt động. Hãy khởi động Python OCR service.", requestId = request.Id });
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            request.Status = "Failed";
            request.ErrorMessage = "OCR processing timed out.";
            request.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return StatusCode(StatusCodes.Status504GatewayTimeout,
                new { message = "Dịch vụ OCR xử lý quá thời gian cho phép.", requestId = request.Id });
        }
    }
}

public sealed record ReviewOcrResultRequest(Dictionary<string, string?> Fields);
public sealed record CreateOcrInboundDraftRequest(Guid ShipmentId, Guid ContainerId);

public sealed record OcrBillMatch(Guid Id, string BLNumber, Guid ShipmentId, string ShipmentCode, Guid CustomerId);
public sealed record OcrContainerMatch(Guid Id, string ContainerNumber, string ContainerType, string Status);
