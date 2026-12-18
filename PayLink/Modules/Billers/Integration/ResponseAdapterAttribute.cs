namespace PayLink.Modules.Billers.Integration;

// This name identifies an implementation. Configuration assigns biller codes to it.
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
internal sealed class ResponseAdapterAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
