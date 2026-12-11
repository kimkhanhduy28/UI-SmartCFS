namespace UI.SmartCFS.Application.Features.MasterData.DTOs;

public sealed record CustomerDto(
    Guid Id, string CustomerCode, string CompanyName, string? TaxCode,
    string? ContactPerson, string? Email, string? PhoneNumber, string? Address, bool IsActive);

public sealed record CreateCustomerRequest(
    string CustomerCode, string CompanyName, string? TaxCode,
    string? ContactPerson, string? Email, string? PhoneNumber, string? Address);

public sealed record UpdateCustomerRequest(
    string CustomerCode, string CompanyName, string? TaxCode,
    string? ContactPerson, string? Email, string? PhoneNumber, string? Address, bool IsActive);

public sealed record WarehouseDto(
    Guid Id, string WarehouseCode, string WarehouseName, string? Address,
    string? Description, decimal TotalArea, bool IsActive);

public sealed record CreateWarehouseRequest(
    string WarehouseCode, string WarehouseName, string? Address, string? Description, decimal TotalArea);

public sealed record UpdateWarehouseRequest(
    string WarehouseCode, string WarehouseName, string? Address, string? Description, decimal TotalArea, bool IsActive);

public sealed record WarehouseZoneDto(
    Guid Id, Guid WarehouseId, string WarehouseCode, string ZoneCode,
    string ZoneName, string? Description, bool IsActive);

public sealed record CreateWarehouseZoneRequest(
    Guid WarehouseId, string ZoneCode, string ZoneName, string? Description);

public sealed record UpdateWarehouseZoneRequest(
    Guid WarehouseId, string ZoneCode, string ZoneName, string? Description, bool IsActive);

public sealed record WarehouseLocationDto(
    Guid Id, Guid ZoneId, string WarehouseCode, string ZoneCode, string LocationCode,
    string? Description, decimal? MaxWeight, decimal? MaxVolume, bool IsActive);

public sealed record CreateWarehouseLocationRequest(
    Guid ZoneId, string LocationCode, string? Description, decimal? MaxWeight, decimal? MaxVolume);

public sealed record UpdateWarehouseLocationRequest(
    Guid ZoneId, string LocationCode, string? Description, decimal? MaxWeight, decimal? MaxVolume, bool IsActive);
