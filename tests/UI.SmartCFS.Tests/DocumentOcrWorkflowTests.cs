using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using UI.SmartCFS.API.Controllers;
using UI.SmartCFS.Application.Features.Documents.DTOs;
using UI.SmartCFS.Application.Features.Documents.Interfaces;
using UI.SmartCFS.Domain.Entities.AI;
using UI.SmartCFS.Domain.Entities.Documents;
using UI.SmartCFS.Domain.Entities.Inbound;
using UI.SmartCFS.Domain.Entities.MasterData;
using UI.SmartCFS.Infrastructure.Features.Documents;
using UI.SmartCFS.Infrastructure.Persistence;
using Xunit;

namespace UI.SmartCFS.Tests;

public sealed class DocumentOcrWorkflowTests
{
    [Fact]
    public async Task ReviewPersistsContainerArrayAndHistoryShowsReviewedResult()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var document = new CargoDocument
        {
            DocumentCode = "DOC-OCR-REVIEW",
            DocumentName = "Packing list",
            DocumentType = "PackingList"
        };
        var request = CreateRequest(document.Id);
        var result = new AIResult
        {
            AIRequestId = request.Id,
            ResultType = "DocumentOCR",
            OutputData = """{"extractedFields":{"billOfLadingNumber":"BL-001","containerNumbers":["MSCU1234567"]},"reviewRequired":true}"""
        };
        db.AddRange(document, request, result);
        await db.SaveChangesAsync();

        var controller = CreateController(db, document);
        var response = await controller.ReviewOcrResult(document.Id, request.Id,
            new ReviewOcrResultRequest(new Dictionary<string, string?>
            {
                ["containerNumbers"] = "MSCU1234567, TGHU7654321; mscu1234567\n"
            }), CancellationToken.None);

        Assert.IsType<OkObjectResult>(response);
        var saved = await db.AIResults.SingleAsync(x => x.AIRequestId == request.Id);
        using var json = JsonDocument.Parse(saved.OutputData!);
        var containers = json.RootElement.GetProperty("extractedFields").GetProperty("containerNumbers");
        Assert.Equal(JsonValueKind.Array, containers.ValueKind);
        Assert.Equal(new[] { "MSCU1234567", "TGHU7654321" },
            containers.EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Equal("Reviewed", saved.Status);

        var history = await controller.GetOcrHistory(document.Id, CancellationToken.None);
        var payload = Assert.IsType<OkObjectResult>(history).Value;
        using var historyJson = JsonDocument.Parse(JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var historyItem = Assert.Single(historyJson.RootElement.EnumerateArray());
        Assert.Equal("Completed", historyItem.GetProperty("status").GetString());
        Assert.Equal("Reviewed", historyItem.GetProperty("result").GetProperty("status").GetString());
    }

    [Fact]
    public async Task ReconciliationRequiresReviewAndReadsReviewedContainerArray()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var document = new CargoDocument
        {
            DocumentCode = "DOC-OCR-RECON",
            DocumentName = "Packing list",
            DocumentType = "PackingList"
        };
        var request = CreateRequest(document.Id);
        var result = new AIResult
        {
            AIRequestId = request.Id,
            ResultType = "DocumentOCR",
            OutputData = """{"extractedFields":{"billOfLadingNumber":"BL-MISSING","containerNumbers":["MSCU1234567","TGHU7654321"]},"reviewRequired":true}"""
        };
        db.AddRange(document, request, result);
        await db.SaveChangesAsync();
        var controller = CreateController(db, document);

        var beforeReview = await controller.ReconcileReviewedOcr(document.Id, request.Id, CancellationToken.None);
        Assert.IsType<ConflictObjectResult>(beforeReview);

        var reviewed = JsonNode.Parse(result.OutputData!)!.AsObject();
        reviewed["review"] = new JsonObject { ["status"] = "Reviewed" };
        result.OutputData = reviewed.ToJsonString();
        result.Status = "Reviewed";
        await db.SaveChangesAsync();

        var response = await controller.ReconcileReviewedOcr(document.Id, request.Id, CancellationToken.None);
        var payload = Assert.IsType<OkObjectResult>(response).Value;
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(payload));
        Assert.Equal(2, json.RootElement.GetProperty("extractedContainerNumbers").GetArrayLength());
        Assert.Equal("BL-MISSING", json.RootElement.GetProperty("extractedBillOfLadingNumber").GetString());
    }

    [Fact]
    public async Task ReviewedOcrCreatesOnePendingInboundDraftWithoutPostingInventory()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerCode = "CUS-OCR-DRAFT", CompanyName = "OCR draft customer" };
        var shipment = new Shipment
        {
            ShipmentCode = "SHIP-OCR-DRAFT",
            CustomerId = customer.Id,
            CargoType = "LCL"
        };
        var container = new Container { ContainerNumber = "MSCU1234567", ContainerType = "40HC" };
        var bill = new BillOfLading { BLNumber = "BL-OCR-DRAFT", ShipmentId = shipment.Id };
        var document = new CargoDocument
        {
            DocumentCode = "DOC-OCR-DRAFT",
            DocumentName = "Packing list",
            DocumentType = "PackingList",
            ShipmentId = shipment.Id
        };
        var request = CreateRequest(document.Id);
        var result = new AIResult
        {
            AIRequestId = request.Id,
            ResultType = "DocumentOCR",
            OutputData = """{"extractedFields":{"billOfLadingNumber":"BL-OCR-DRAFT","containerNumbers":["MSCU1234567"]},"review":{"status":"Reviewed"}}"""
        };
        db.AddRange(customer, shipment, container, bill, document, request, result);
        await db.SaveChangesAsync();
        var controller = CreateController(db, document);
        var input = new CreateOcrInboundDraftRequest(shipment.Id, container.Id);

        var first = await controller.CreateInboundDraftFromReviewedOcr(
            document.Id, request.Id, input, CancellationToken.None);
        Assert.IsType<CreatedResult>(first);

        var second = await controller.CreateInboundDraftFromReviewedOcr(
            document.Id, request.Id, input, CancellationToken.None);
        Assert.IsType<OkObjectResult>(second);

        var receipt = await db.InboundReceipts.SingleAsync();
        Assert.Equal("OCR-" + request.Id.ToString("N"), receipt.ReceiptCode);
        Assert.Equal("Pending", receipt.Status);
        Assert.Empty(await db.InventoryMovements.ToListAsync());
        Assert.Empty(await db.InventoryBalances.ToListAsync());
    }

    [Fact]
    public async Task OcrServiceUnavailableMarksRequestFailedAndReturns503()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var document = new CargoDocument { DocumentCode = "DOC-OCR-503", DocumentName = "Packing list", DocumentType = "PackingList" };
        var controller = CreateController(db, document, new ThrowingHandler((_, _) => throw new HttpRequestException("connection refused")));

        var response = await controller.RecognizeUpload(CreateUploadFile(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, Assert.IsType<ObjectResult>(response).StatusCode);
        var request = await db.AIRequests.SingleAsync();
        Assert.Equal("Failed", request.Status);
        Assert.Equal("OCR service is unavailable.", request.ErrorMessage);
        Assert.NotNull(request.CompletedAt);
    }

    [Fact]
    public async Task OcrServiceTimeoutMarksRequestFailedAndReturns504()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var document = new CargoDocument { DocumentCode = "DOC-OCR-504", DocumentName = "Packing list", DocumentType = "PackingList" };
        var controller = CreateController(db, document, new ThrowingHandler((_, _) => throw new TaskCanceledException("OCR timeout")));

        var response = await controller.RecognizeUpload(CreateUploadFile(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status504GatewayTimeout, Assert.IsType<ObjectResult>(response).StatusCode);
        var request = await db.AIRequests.SingleAsync();
        Assert.Equal("Failed", request.Status);
        Assert.Equal("OCR processing timed out.", request.ErrorMessage);
        Assert.NotNull(request.CompletedAt);
    }

    private static IFormFile CreateUploadFile()
    {
        var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("fake pdf payload"));
        return new FormFile(stream, 0, stream.Length, "file", "packing-list.pdf")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/pdf"
        };
    }

    private static AIRequest CreateRequest(Guid documentId) => new()
    {
        RequestCode = "OCR-TEST-" + Guid.NewGuid().ToString("N"),
        TaskType = "DocumentOCR",
        ModelName = "PaddleOCR",
        Status = "Completed",
        InputData = JsonSerializer.Serialize(new { documentId, fileName = "packing-list.pdf" })
    };

    private static DocumentOcrController CreateController(AppDbContext db, CargoDocument document, HttpMessageHandler? handler = null)
    {
        var dto = new CargoDocumentDto(
            document.Id, document.DocumentCode, document.DocumentName, document.DocumentType,
            document.ShipmentId, document.CargoId, document.OutboundOrderId, document.FileName,
            document.FilePath, document.FileType, document.FileSize, document.Status,
            document.ExpiryDate, document.UploadedBy, document.UploadedAt, document.Notes);
        var controller = new DocumentOcrController(
            new TestHttpClientFactory(handler),
            new ConfigurationBuilder().Build(),
            new StubDocumentService(dto),
            new StubDocumentFileStorage(),
            db);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "Test"))
            }
        };
        return controller;
    }

    private sealed class TestHttpClientFactory(HttpMessageHandler? handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => handler is null
            ? new HttpClient()
            : new HttpClient(handler, disposeHandler: false);
    }

    private sealed class ThrowingHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => send(request, cancellationToken);
    }

    private sealed class StubDocumentFileStorage : IDocumentFileStorage
    {
        public Task<string> SaveAsync(Guid documentId, string originalFileName, Stream content, CancellationToken cancellationToken)
            => throw new NotSupportedException();
        public Task<Stream?> OpenReadAsync(string relativePath, CancellationToken cancellationToken)
            => Task.FromResult<Stream?>(null);
        public Task DeleteAsync(string relativePath, CancellationToken cancellationToken)
            => Task.CompletedTask;
    }

    private sealed class StubDocumentService(CargoDocumentDto document) : IDocumentService
    {
        public Task<CargoDocumentDto?> GetDocumentAsync(Guid id, CancellationToken ct)
            => Task.FromResult<CargoDocumentDto?>(id == document.Id ? document : null);
        public Task<IReadOnlyList<CargoDocumentDto>> GetDocumentsAsync(Guid? shipmentId, Guid? cargoId, Guid? outboundOrderId, string? status, CancellationToken ct)
            => throw new NotSupportedException();
        public Task<CargoDocumentDto> CreateDocumentAsync(CreateCargoDocumentRequest request, Guid? userId, CancellationToken ct)
            => throw new NotSupportedException();
        public Task<CargoDocumentDto?> AttachUploadedFileAsync(Guid id, string fileName, string relativePath, string contentType, long fileSize, Guid? userId, CancellationToken ct)
            => throw new NotSupportedException();
        public Task<CargoDocumentDto?> UpdateDocumentStatusAsync(Guid id, string status, CancellationToken ct)
            => throw new NotSupportedException();
        public Task<DocumentVerificationDto> VerifyDocumentAsync(Guid id, VerifyDocumentRequest request, Guid? userId, CancellationToken ct)
            => throw new NotSupportedException();
        public Task<IReadOnlyList<DocumentVerificationDto>> GetVerificationsAsync(Guid documentId, CancellationToken ct)
            => throw new NotSupportedException();
        public Task<DocumentVersionDto> AddVersionAsync(Guid documentId, AddDocumentVersionRequest request, Guid? userId, CancellationToken ct)
            => throw new NotSupportedException();
        public Task<IReadOnlyList<DocumentVersionDto>> GetVersionsAsync(Guid documentId, CancellationToken ct)
            => throw new NotSupportedException();
    }
}
