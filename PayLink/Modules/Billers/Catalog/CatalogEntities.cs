namespace PayLink.Modules.Billers.Catalog;

public enum CatalogStatus { ACTIVE, DISABLED }
public enum BillerProtocol { REST_JSON, SOAP_XML, ASYNC_REST_CALLBACK, BATCH_CSV }

public sealed class Biller
{
    public Guid Id { get; init; }
    public required string Code { get; init; }
    public required string Name { get; set; }
    public BillerProtocol Protocol { get; set; }
    public int TimeoutSeconds { get; set; }
    public CatalogStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<BillerService> Services { get; } = [];
}

public sealed class BillerService
{
    public Guid Id { get; init; }
    public Guid BillerId { get; init; }
    public required string Code { get; init; }
    public required string Name { get; set; }
    public decimal MinAmount { get; set; }
    public decimal MaxAmount { get; set; }
    public CatalogStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<ServiceInputField> Fields { get; } = [];
}

public sealed class ServiceInputField
{
    public Guid Id { get; init; }
    public Guid ServiceId { get; init; }
    public required string FieldName { get; init; }
    public required string FieldLabel { get; set; }
    public required string FieldType { get; set; }
    public bool IsRequired { get; set; } = true;
    public string? ValidationRegex { get; set; }
}
