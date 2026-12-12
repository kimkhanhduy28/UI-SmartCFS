using System.Data;
using Microsoft.EntityFrameworkCore;
using UI.SmartCFS.Application.Features.Billing.DTOs;
using UI.SmartCFS.Application.Features.Billing.Interfaces;
using UI.SmartCFS.Domain.Entities.Billing;
using UI.SmartCFS.Infrastructure.Persistence;

namespace UI.SmartCFS.Infrastructure.Features.Billing;

public sealed class BillingService : IBillingService
{
    private readonly AppDbContext _db;
    public BillingService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<ServiceTypeDto>> GetServiceTypesAsync(CancellationToken ct) =>
        await _db.ServiceTypes.AsNoTracking().OrderBy(x => x.ServiceName).Select(x => new ServiceTypeDto(x.Id,x.ServiceCode,x.ServiceName,x.Description,x.DefaultUnitPrice,x.Unit,x.IsActive)).ToListAsync(ct);
    public async Task<ServiceTypeDto> CreateServiceTypeAsync(CreateServiceTypeRequest r, CancellationToken ct)
    {
        Code(r.ServiceCode);
        if (string.IsNullOrWhiteSpace(r.ServiceName) || string.IsNullOrWhiteSpace(r.Unit) || r.DefaultUnitPrice < 0) throw new InvalidOperationException("Thông tin dịch vụ không hợp lệ.");
        if (await _db.ServiceTypes.AnyAsync(x => x.ServiceCode == r.ServiceCode.Trim(), ct)) throw new InvalidOperationException("Mã dịch vụ đã tồn tại.");
        var e = new ServiceType { ServiceCode=r.ServiceCode.Trim(), ServiceName=r.ServiceName.Trim(), Description=Clean(r.Description), DefaultUnitPrice=r.DefaultUnitPrice, Unit=r.Unit.Trim() };
        _db.ServiceTypes.Add(e); await _db.SaveChangesAsync(ct); return new(e.Id,e.ServiceCode,e.ServiceName,e.Description,e.DefaultUnitPrice,e.Unit,e.IsActive);
    }
    public async Task<IReadOnlyList<ServiceRateDto>> GetRatesAsync(Guid? serviceTypeId, CancellationToken ct)
    {
        var q=_db.ServiceRates.AsNoTracking().AsQueryable(); if(serviceTypeId.HasValue) q=q.Where(x=>x.ServiceTypeId==serviceTypeId);
        return await q.OrderByDescending(x=>x.EffectiveFrom).Select(x=>new ServiceRateDto(x.Id,x.ServiceTypeId,x.RateCode,x.CustomerType,x.UnitPrice,x.Currency,x.EffectiveFrom,x.EffectiveTo,x.IsActive)).ToListAsync(ct);
    }
    public async Task<ServiceRateDto> CreateRateAsync(CreateServiceRateRequest r, CancellationToken ct)
    {
        Code(r.RateCode);
        if(r.UnitPrice<0 || (r.EffectiveTo.HasValue && r.EffectiveTo<r.EffectiveFrom)) throw new InvalidOperationException("Đơn giá hoặc thời hạn hiệu lực không hợp lệ.");
        if(!await _db.ServiceTypes.AnyAsync(x=>x.Id==r.ServiceTypeId,ct)) throw new InvalidOperationException("Loại dịch vụ không tồn tại.");
        if(await _db.ServiceRates.AnyAsync(x=>x.RateCode==r.RateCode.Trim(),ct)) throw new InvalidOperationException("Mã bảng giá đã tồn tại.");
        var e=new ServiceRate { ServiceTypeId=r.ServiceTypeId,RateCode=r.RateCode.Trim(),CustomerType=Clean(r.CustomerType),UnitPrice=r.UnitPrice,Currency=Currency(r.Currency),EffectiveFrom=r.EffectiveFrom,EffectiveTo=r.EffectiveTo };
        _db.ServiceRates.Add(e); await _db.SaveChangesAsync(ct); return new(e.Id,e.ServiceTypeId,e.RateCode,e.CustomerType,e.UnitPrice,e.Currency,e.EffectiveFrom,e.EffectiveTo,e.IsActive);
    }
    public async Task<IReadOnlyList<ServiceChargeDto>> GetChargesAsync(Guid? customerId,string? status,CancellationToken ct)
    {
        var q=_db.ServiceCharges.AsNoTracking().AsQueryable(); if(customerId.HasValue)q=q.Where(x=>x.CustomerId==customerId); if(!string.IsNullOrWhiteSpace(status))q=q.Where(x=>x.Status==status);
        return await q.OrderByDescending(x=>x.ChargeDate).Select(x=>new ServiceChargeDto(x.Id,x.ChargeCode,x.ServiceTypeId,_db.ServiceTypes.Where(s=>s.Id==x.ServiceTypeId).Select(s=>s.ServiceName).FirstOrDefault()??"",x.CustomerId,x.ShipmentId,x.OutboundOrderId,x.Quantity,x.UnitPrice,x.Subtotal,x.TaxAmount,x.TotalAmount,x.Currency,x.Status,x.ChargeDate,x.Description,x.Notes)).ToListAsync(ct);
    }
    public async Task<ServiceChargeDto> CreateChargeAsync(CreateServiceChargeRequest r,CancellationToken ct)
    {
        Code(r.ChargeCode);
        if(r.Quantity<=0 || r.TaxRate<0 || r.TaxRate>100)throw new InvalidOperationException("Số lượng hoặc thuế suất không hợp lệ.");
        var service=await _db.ServiceTypes.FirstOrDefaultAsync(x=>x.Id==r.ServiceTypeId&&x.IsActive,ct)??throw new InvalidOperationException("Dịch vụ không tồn tại hoặc đã ngừng.");
        if(!await _db.Customers.AnyAsync(x=>x.Id==r.CustomerId&&x.IsActive,ct))throw new InvalidOperationException("Khách hàng không tồn tại hoặc đã ngừng.");
        if(r.ShipmentId.HasValue&&!await _db.Shipments.AnyAsync(x=>x.Id==r.ShipmentId&&x.CustomerId==r.CustomerId,ct))throw new InvalidOperationException("Lô hàng không thuộc khách hàng.");
        if(r.OutboundOrderId.HasValue&&!await _db.OutboundOrders.AnyAsync(x=>x.Id==r.OutboundOrderId&&x.CustomerId==r.CustomerId,ct))throw new InvalidOperationException("Đơn xuất không thuộc khách hàng.");
        if(await _db.ServiceCharges.AnyAsync(x=>x.ChargeCode==r.ChargeCode.Trim(),ct))throw new InvalidOperationException("Mã phí đã tồn tại.");
        // Prefer the latest active, currently effective general rate. Customer-specific
        // rates are intentionally not guessed because Customer has no customer-tier field yet.
        var chargeDate=DateTime.UtcNow;
        var applicableRate = r.UnitPrice.HasValue ? null : await _db.ServiceRates
            .Where(x => x.ServiceTypeId == r.ServiceTypeId && x.IsActive
                && (x.CustomerType == null || x.CustomerType == "")
                && x.EffectiveFrom <= chargeDate
                && (!x.EffectiveTo.HasValue || x.EffectiveTo >= chargeDate))
            .OrderByDescending(x => x.EffectiveFrom)
            .ThenByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(ct);
        var price=r.UnitPrice??applicableRate?.UnitPrice??service.DefaultUnitPrice;
        if(price<0)throw new InvalidOperationException("Đơn giá không hợp lệ.");
        var currency=applicableRate is not null && !r.UnitPrice.HasValue
            ? Currency(applicableRate.Currency)
            : Currency(r.Currency);
        var subtotal=Math.Round(r.Quantity*price,2,MidpointRounding.AwayFromZero);
        var tax=Math.Round(subtotal*r.TaxRate/100m,2,MidpointRounding.AwayFromZero);
        var e=new ServiceCharge { ChargeCode=r.ChargeCode.Trim(),ServiceTypeId=r.ServiceTypeId,CustomerId=r.CustomerId,ShipmentId=r.ShipmentId,OutboundOrderId=r.OutboundOrderId,Quantity=r.Quantity,UnitPrice=price,Subtotal=subtotal,TaxAmount=tax,TotalAmount=subtotal+tax,Currency=currency,ChargeDate=chargeDate,Description=Clean(r.Description),Notes=Clean(r.Notes) };
        _db.ServiceCharges.Add(e);await _db.SaveChangesAsync(ct);
        return new(e.Id,e.ChargeCode,e.ServiceTypeId,service.ServiceName,e.CustomerId,e.ShipmentId,e.OutboundOrderId,e.Quantity,e.UnitPrice,e.Subtotal,e.TaxAmount,e.TotalAmount,e.Currency,e.Status,e.ChargeDate,e.Description,e.Notes);
    }
    public async Task<IReadOnlyList<InvoiceDto>> GetInvoicesAsync(Guid? customerId,string? status,CancellationToken ct)
    {
        var q=_db.Invoices.AsNoTracking().AsQueryable();if(customerId.HasValue)q=q.Where(x=>x.CustomerId==customerId);if(!string.IsNullOrWhiteSpace(status))q=q.Where(x=>x.Status==status);
        return await q.OrderByDescending(x=>x.InvoiceDate).Select(x=>new InvoiceDto(x.Id,x.InvoiceNumber,x.CustomerId,_db.Customers.Where(c=>c.Id==x.CustomerId).Select(c=>c.CompanyName).FirstOrDefault()??"",x.InvoiceDate,x.DueDate,x.Subtotal,x.TaxAmount,x.TotalAmount,x.PaidAmount,x.OutstandingAmount,x.Currency,x.Status,x.Notes)).ToListAsync(ct);
    }
    public async Task<InvoiceDetailDto?> GetInvoiceDetailAsync(Guid invoiceId, CancellationToken ct)
    {
        var invoice = await _db.Invoices.AsNoTracking()
            .Where(x => x.Id == invoiceId)
            .Select(x => new InvoiceDto(x.Id,x.InvoiceNumber,x.CustomerId,
                _db.Customers.Where(c=>c.Id==x.CustomerId).Select(c=>c.CompanyName).FirstOrDefault()??"",
                x.InvoiceDate,x.DueDate,x.Subtotal,x.TaxAmount,x.TotalAmount,x.PaidAmount,
                x.OutstandingAmount,x.Currency,x.Status,x.Notes))
            .SingleOrDefaultAsync(ct);
        if (invoice is null) return null;

        var lines = await (from detail in _db.InvoiceDetails.AsNoTracking()
            join charge in _db.ServiceCharges.AsNoTracking() on detail.ServiceChargeId equals charge.Id
            join service in _db.ServiceTypes.AsNoTracking() on charge.ServiceTypeId equals service.Id
            where detail.InvoiceId == invoiceId
            orderby detail.CreatedAt, detail.Id
            select new InvoiceDetailLineDto(detail.Id, detail.ServiceChargeId,
                charge.ChargeCode, service.ServiceName, detail.Description, detail.Quantity,
                detail.UnitPrice, detail.Subtotal, detail.TaxAmount, detail.TotalAmount))
            .ToListAsync(ct);
        var payments = await _db.Payments.AsNoTracking().Where(x=>x.InvoiceId==invoiceId)
            .OrderByDescending(x=>x.PaymentDate)
            .Select(x=>new PaymentDto(x.Id,x.PaymentCode,x.InvoiceId,x.Amount,x.PaymentMethod,
                x.TransactionReference,x.Currency,x.Status,x.PaymentDate,x.ReceivedBy,x.Notes))
            .ToListAsync(ct);
        return new InvoiceDetailDto(invoice, lines, payments);
    }

    public async Task<InvoiceDto> CreateInvoiceAsync(CreateInvoiceRequest r,Guid? userId,CancellationToken ct)
    {
        Code(r.InvoiceNumber);
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if(r.DueDate<r.InvoiceDate||r.ServiceChargeIds is null||r.ServiceChargeIds.Count==0)throw new InvalidOperationException("Ngày hạn hoặc danh sách phí không hợp lệ.");
        if(!await _db.Customers.AnyAsync(x=>x.Id==r.CustomerId,ct))throw new InvalidOperationException("Khách hàng không tồn tại.");
        if(await _db.Invoices.AnyAsync(x=>x.InvoiceNumber==r.InvoiceNumber.Trim(),ct))throw new InvalidOperationException("Số hóa đơn đã tồn tại.");
        if(r.ServiceChargeIds.Distinct().Count()!=r.ServiceChargeIds.Count)throw new InvalidOperationException("Danh sách phí bị trùng.");
        var charges=await _db.ServiceCharges.Where(x=>r.ServiceChargeIds.Contains(x.Id)&&x.CustomerId==r.CustomerId&&x.Status=="Pending").ToListAsync(ct);
        if(charges.Count!=r.ServiceChargeIds.Count)throw new InvalidOperationException("Có phí không tồn tại, khác khách hàng hoặc đã lập hóa đơn.");
        var invoiceCurrency=Currency(r.Currency);
        if(charges.Any(x=>!string.Equals(x.Currency,invoiceCurrency,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Tiền tệ của hóa đơn phải trùng với tiền tệ của tất cả khoản phí.");
        var subtotal=charges.Sum(x=>x.Subtotal);var tax=charges.Sum(x=>x.TaxAmount);
        var e=new Invoice { InvoiceNumber=r.InvoiceNumber.Trim(),CustomerId=r.CustomerId,InvoiceDate=r.InvoiceDate,DueDate=r.DueDate,Subtotal=subtotal,TaxAmount=tax,TotalAmount=subtotal+tax,Currency=invoiceCurrency,Status="Issued",Notes=Clean(r.Notes),CreatedBy=userId };
        _db.Invoices.Add(e);
        foreach(var ch in charges){_db.InvoiceDetails.Add(new InvoiceDetail{InvoiceId=e.Id,ServiceChargeId=ch.Id,Description=ch.Description??"Phí dịch vụ",Quantity=ch.Quantity,UnitPrice=ch.UnitPrice,Subtotal=ch.Subtotal,TaxAmount=ch.TaxAmount,TotalAmount=ch.TotalAmount});ch.Status="Invoiced";}
        await _db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return await InvoiceDtoAsync(e.Id,ct);
    }
    public async Task<IReadOnlyList<PaymentDto>> GetPaymentsAsync(Guid? invoiceId,CancellationToken ct)
    {
        var q=_db.Payments.AsNoTracking().AsQueryable();if(invoiceId.HasValue)q=q.Where(x=>x.InvoiceId==invoiceId);
        return await q.OrderByDescending(x=>x.PaymentDate).Select(x=>new PaymentDto(x.Id,x.PaymentCode,x.InvoiceId,x.Amount,x.PaymentMethod,x.TransactionReference,x.Currency,x.Status,x.PaymentDate,x.ReceivedBy,x.Notes)).ToListAsync(ct);
    }
    public async Task<PaymentDto> RecordPaymentAsync(Guid invoiceId,RecordPaymentRequest r,Guid? userId,CancellationToken ct)
    {
        Code(r.PaymentCode);
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if(r.Amount<=0 || r.Amount>9999999999999999.99m || decimal.Round(r.Amount,2)!=r.Amount
            || string.IsNullOrWhiteSpace(r.PaymentMethod)
            || string.IsNullOrWhiteSpace(r.TransactionReference)
            || r.TransactionReference.Trim().Length>100)
            throw new InvalidOperationException("Số tiền phải lớn hơn 0, tối đa 2 chữ số thập phân; phương thức và mã giao dịch phải hợp lệ (mã giao dịch tối đa 100 ký tự).");
        var invoice=await _db.Invoices.FirstOrDefaultAsync(x=>x.Id==invoiceId,ct)??throw new InvalidOperationException("Hóa đơn không tồn tại.");
        if(invoice.Status is "Paid" or "Cancelled")throw new InvalidOperationException("Hóa đơn không nhận thêm thanh toán.");
        if(!string.Equals(Currency(r.Currency),invoice.Currency,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Tiền tệ thanh toán phải trùng với tiền tệ của hóa đơn.");
        if(r.Amount>invoice.TotalAmount-invoice.PaidAmount)throw new InvalidOperationException("Số tiền thanh toán vượt dư nợ.");
        if(await _db.Payments.AnyAsync(x=>x.PaymentCode==r.PaymentCode.Trim()||x.TransactionReference==r.TransactionReference.Trim(),ct))throw new InvalidOperationException("Mã thanh toán hoặc mã giao dịch đã tồn tại.");
        var e=new Payment{PaymentCode=r.PaymentCode.Trim(),InvoiceId=invoiceId,Amount=r.Amount,PaymentMethod=r.PaymentMethod.Trim(),TransactionReference=r.TransactionReference.Trim(),Currency=invoice.Currency,Status="Completed",PaymentDate=r.PaymentDate,ReceivedBy=userId,Notes=Clean(r.Notes)};
        _db.Payments.Add(e);invoice.PaidAmount+=r.Amount;invoice.Status=invoice.PaidAmount>=invoice.TotalAmount?"Paid":"PartiallyPaid";invoice.UpdatedAt=DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new(e.Id,e.PaymentCode,e.InvoiceId,e.Amount,e.PaymentMethod,e.TransactionReference,e.Currency,e.Status,e.PaymentDate,e.ReceivedBy,e.Notes);
    }
    private Task<InvoiceDto> InvoiceDtoAsync(Guid id,CancellationToken ct)=>_db.Invoices.Where(x=>x.Id==id).Select(x=>new InvoiceDto(x.Id,x.InvoiceNumber,x.CustomerId,_db.Customers.Where(c=>c.Id==x.CustomerId).Select(c=>c.CompanyName).FirstOrDefault()??"",x.InvoiceDate,x.DueDate,x.Subtotal,x.TaxAmount,x.TotalAmount,x.PaidAmount,x.OutstandingAmount,x.Currency,x.Status,x.Notes)).SingleAsync(ct);
    private static string? Clean(string? x)=>string.IsNullOrWhiteSpace(x)?null:x.Trim();
    private static string Currency(string? x){var v=string.IsNullOrWhiteSpace(x)?"VND":x.Trim().ToUpperInvariant();if(v.Length!=3)throw new InvalidOperationException("Mã tiền tệ phải có 3 ký tự.");return v;}
    private static void Code(string? x){if(string.IsNullOrWhiteSpace(x)||x.Trim().Length>50)throw new InvalidOperationException("Mã bắt buộc và tối đa 50 ký tự.");}
}
