using System.Xml;
using System.Xml.Linq;

namespace PayLink.Modules.Billers.Integration.AquaCo;

internal sealed record AquaCoPaymentResponse(string Status, string? Reason, string? ErrorCode,
    string? Reference, string? Confirmation)
{
    private const string Soap11 = "http://schemas.xmlsoap.org/soap/envelope/";
    private const string Soap12 = "http://www.w3.org/2003/05/soap-envelope";
    internal static readonly XNamespace Water = "urn:paylink:aquaco:v1";

    public static AquaCoPaymentResponse? Parse(string xml)
    {
        var response = ReadBody(xml, "PaymentResponse");
        if (response is null || response.Element(Water + "Status") is not { } status)
            return null;

        return new AquaCoPaymentResponse(status.Value.Trim(), ReadOptional(response, "Reason"),
            ReadOptional(response, "ErrorCode"), ReadOptional(response, "Reference"), ReadOptional(response, "Confirmation"));
    }

    internal static XElement? ReadBody(string xml, string name)
    {
        if (string.IsNullOrWhiteSpace(xml))
            return null;

        try
        {
            using var input = new StringReader(xml);
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 65536 };
            using var reader = XmlReader.Create(input, settings);
            var response = FindResponse(XElement.Load(reader));

            if (response?.Name != Water + name || response.Elements().Any(e => e.HasElements)
                || response.Elements().GroupBy(e => e.Name).Any(g => g.Count() > 1))
                return null;

            return response;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static XElement? FindResponse(XElement envelope)
    {
        var soap = envelope.Name.Namespace;
        if (soap.NamespaceName is not (Soap11 or Soap12) || envelope.Name != soap + "Envelope")
            return null;

        // Reject ambiguous bodies, including a fault alongside a payment response.
        if (envelope.Elements(soap + "Body").ToArray() is not [var body]
            || body.Elements().ToArray() is not [var response])
            return null;

        return response;
    }

    private static string? ReadOptional(XElement response, string field)
    {
        var value = response.Element(Water + field)?.Value.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
