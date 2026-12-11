using UI.SmartCFS.Application.Features.Billing.DTOs;

namespace UI.SmartCFS.Application.Features.Billing.Interfaces;

public interface IBillingService
{
    Task<IReadOnlyList<ServiceTypeDto>> GetServiceTypesAsync(CancellationToken ct);
    Task<ServiceTypeDto> CreateServiceTypeAsync(CreateServiceTypeRequest request, CancellationToken ct);
    Task<IReadOnlyList<ServiceRateDto>> GetRatesAsync(Guid? serviceTypeId, CancellationToken ct);
    Task<ServiceRateDto> CreateRateAsync(CreateServiceRateRequest request, CancellationToken ct);
    Task<IReadOnlyList<ServiceChargeDto>> GetChargesAsync(Guid? customerId, string? status, CancellationToken ct);
    Task<ServiceChargeDto> CreateChargeAsync(CreateServiceChargeRequest request, CancellationToken ct);
    Task<IReadOnlyList<InvoiceDto>> GetInvoicesAsync(Guid? customerId, string? status, CancellationToken ct);
    Task<InvoiceDetailDto?> GetInvoiceDetailAsync(Guid invoiceId, CancellationToken ct);
    Task<InvoiceDto> CreateInvoiceAsync(CreateInvoiceRequest request, Guid? userId, CancellationToken ct);
    Task<IReadOnlyList<PaymentDto>> GetPaymentsAsync(Guid? invoiceId, CancellationToken ct);
    Task<PaymentDto> RecordPaymentAsync(Guid invoiceId, RecordPaymentRequest request, Guid? userId, CancellationToken ct);
}
