namespace PayLink.Modules.Billers.Catalog;

// Fixed identifiers and timestamps keep EF model snapshots stable across builds.
internal static class CatalogSeed
{
    private static readonly DateTimeOffset Created = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);

    internal static readonly Biller[] Billers =
    [
        Provider("30100000-0000-0000-0000-000000000001", "ElectroCo", BillerProtocol.REST_JSON),
        Provider("30100000-0000-0000-0000-000000000002", "AquaCo", BillerProtocol.SOAP_XML),
        Provider("30100000-0000-0000-0000-000000000003", "TopUpNet", BillerProtocol.ASYNC_REST_CALLBACK)
    ];

    internal static readonly BillerService[] Services =
    [
        Service("30200000-0000-0000-0000-000000000001", Billers[0], "electricity", "Electricity bill"),
        Service("30200000-0000-0000-0000-000000000002", Billers[1], "water", "Water bill"),
        Service("30200000-0000-0000-0000-000000000003", Billers[2], "mobile", "Mobile top-up")
    ];

    internal static readonly ServiceInputField[] Fields =
    [
        Field("30300000-0000-0000-0000-000000000001", Services[0], "meter_number", "Meter number", "^[0-9]{10}$"),
        Field("30300000-0000-0000-0000-000000000002", Services[1], "invoice_reference", "Invoice reference", null),
        Field("30300000-0000-0000-0000-000000000003", Services[2], "phone_number", "Phone number", "^[0-9]{11}$")
    ];

    private static Biller Provider(string id, string code, BillerProtocol protocol) => new()
    {
        Id = Guid.Parse(id),
        Code = code,
        Name = code,
        Protocol = protocol,
        Status = CatalogStatus.ACTIVE,
        TimeoutSeconds = 10,
        CreatedAt = Created
    };

    private static BillerService Service(string id, Biller biller, string code, string name) => new()
    {
        Id = Guid.Parse(id),
        BillerId = biller.Id,
        Code = code,
        Name = name,
        Status = CatalogStatus.ACTIVE,
        MinAmount = 5m,
        MaxAmount = 10000m,
        CreatedAt = Created
    };

    private static ServiceInputField Field(string id, BillerService service, string name, string label, string? pattern) => new()
    {
        Id = Guid.Parse(id),
        ServiceId = service.Id,
        FieldName = name,
        FieldLabel = label,
        FieldType = "string",
        IsRequired = true,
        ValidationRegex = pattern
    };
}
