namespace UI.SmartCFS.Application.Features.Billing.DTOs;

public sealed record CreateServiceTypeRequest(string ServiceCode, string ServiceName, string? Description, decimal DefaultUnitPrice, string Unit);
public sealed record ServiceTypeDto(Guid Id, string ServiceCode, string ServiceName, string? Description, decimal DefaultUnitPrice, string Unit, bool IsActive);
public sealed record CreateServiceRateRequest(Guid ServiceTypeId, string RateCode, string? CustomerType, decimal UnitPrice, string Currency, DateTime EffectiveFrom, DateTime? EffectiveTo);
public sealed record ServiceRateDto(Guid Id, Guid ServiceTypeId, string RateCode, string? CustomerType, decimal UnitPrice, string Currency, DateTime EffectiveFrom, DateTime? EffectiveTo, bool IsActive);
public sealed record CreateServiceChargeRequest(string ChargeCode, Guid ServiceTypeId, Guid CustomerId, Guid? ShipmentId, Guid? OutboundOrderId, decimal Quantity, decimal? UnitPrice, decimal TaxRate, string Currency, string? Description, string? Notes);
public sealed record ServiceChargeDto(Guid Id, string ChargeCode, Guid ServiceTypeId, string ServiceName, Guid CustomerId, Guid? ShipmentId, Guid? OutboundOrderId, decimal Quantity, decimal UnitPrice, decimal Subtotal, decimal TaxAmount, decimal TotalAmount, string Currency, string Status, DateTime ChargeDate, string? Description, string? Notes);
public sealed record CreateInvoiceRequest(string InvoiceNumber, Guid CustomerId, DateTime InvoiceDate, DateTime DueDate, string Currency, IReadOnlyList<Guid> ServiceChargeIds, string? Notes);
public sealed record InvoiceDto(Guid Id, string InvoiceNumber, Guid CustomerId, string CustomerName, DateTime InvoiceDate, DateTime DueDate, decimal Subtotal, decimal TaxAmount, decimal TotalAmount, decimal PaidAmount, decimal OutstandingAmount, string Currency, string Status, string? Notes);
public sealed record RecordPaymentRequest(string PaymentCode, decimal Amount, string PaymentMethod, string TransactionReference, string Currency, DateTime PaymentDate, string? Notes);
public sealed record PaymentDto(Guid Id, string PaymentCode, Guid InvoiceId, decimal Amount, string PaymentMethod, string TransactionReference, string Currency, string Status, DateTime PaymentDate, Guid? ReceivedBy, string? Notes);

public sealed record InvoiceDetailLineDto(Guid Id, Guid ServiceChargeId, string ChargeCode, string ServiceName, string Description, decimal Quantity, decimal UnitPrice, decimal Subtotal, decimal TaxAmount, decimal TotalAmount);
public sealed record InvoiceDetailDto(InvoiceDto Invoice, IReadOnlyList<InvoiceDetailLineDto> Lines, IReadOnlyList<PaymentDto> Payments);
