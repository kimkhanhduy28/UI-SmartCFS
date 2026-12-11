using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UI.SmartCFS.Application.Features.Billing.DTOs;
using UI.SmartCFS.Application.Features.Billing.Interfaces;

namespace UI.SmartCFS.API.Controllers;

[ApiController]
[Route("api/billing")]
[Authorize(Roles = "ADMIN,MANAGER,STAFF")]
public sealed class BillingController : ControllerBase
{
    private readonly IBillingService _service;
    public BillingController(IBillingService service) => _service = service;
    private Guid? CurrentUserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpGet("service-types")]
    public async Task<IActionResult> GetServiceTypes(CancellationToken ct) => Ok(await _service.GetServiceTypesAsync(ct));
    [HttpPost("service-types")]
    public async Task<IActionResult> CreateServiceType(CreateServiceTypeRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateServiceTypeAsync(r, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpGet("rates")]
    public async Task<IActionResult> GetRates([FromQuery] Guid? serviceTypeId, CancellationToken ct) => Ok(await _service.GetRatesAsync(serviceTypeId, ct));
    [HttpPost("rates")]
    public async Task<IActionResult> CreateRate(CreateServiceRateRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateRateAsync(r, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpGet("charges")]
    public async Task<IActionResult> GetCharges([FromQuery] Guid? customerId, [FromQuery] string? status, CancellationToken ct) => Ok(await _service.GetChargesAsync(customerId, status, ct));
    [HttpPost("charges")]
    public async Task<IActionResult> CreateCharge(CreateServiceChargeRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateChargeAsync(r, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpGet("invoices")]
    public async Task<IActionResult> GetInvoices([FromQuery] Guid? customerId, [FromQuery] string? status, CancellationToken ct) => Ok(await _service.GetInvoicesAsync(customerId, status, ct));
    [HttpGet("invoices/{invoiceId:guid}")]
    public async Task<IActionResult> GetInvoiceDetail(Guid invoiceId, CancellationToken ct)
    {
        var invoice = await _service.GetInvoiceDetailAsync(invoiceId, ct);
        return invoice is null ? NotFound(new { message = "Hóa đơn không tồn tại." }) : Ok(invoice);
    }

    [HttpPost("invoices")]
    public async Task<IActionResult> CreateInvoice(CreateInvoiceRequest r, CancellationToken ct)
    { try { return Ok(await _service.CreateInvoiceAsync(r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
    [HttpGet("payments")]
    public async Task<IActionResult> GetPayments([FromQuery] Guid? invoiceId, CancellationToken ct) => Ok(await _service.GetPaymentsAsync(invoiceId, ct));
    [HttpPost("invoices/{invoiceId:guid}/payments")]
    public async Task<IActionResult> RecordPayment(Guid invoiceId, RecordPaymentRequest r, CancellationToken ct)
    { try { return Ok(await _service.RecordPaymentAsync(invoiceId, r, CurrentUserId, ct)); } catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); } }
}
