using System.Xml;
using System.Xml.Linq;

namespace PayLink.Modules.Billers.Integration.AquaCo;

internal sealed record AquaCoPaymentResponse(string Status, string? Reason, string? ErrorCode)
{
    private const string Soap11 = "http://schemas.xmlsoap.org/soap/envelope/";
    private const string Soap12 = "http://www.w3.org/2003/05/soap-envelope";
    private static readonly XNamespace Water = "urn:paylink:aquaco:v1";

    public static AquaCoPaymentResponse? Parse(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            return null;

        try
        {
            using var input = new StringReader(xml);
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
            using var reader = XmlReader.Create(input, settings);
            var response = FindPaymentResponse(XElement.Load(reader));

            if (response is null || response.Elements(Water + "Status").ToArray() is not [var status]
                || status.HasElements)
                return null;

            return new AquaCoPaymentResponse(
                status.Value.Trim(),
                ReadOptional(response, "Reason"),
                ReadOptional(response, "ErrorCode"));
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static XElement? FindPaymentResponse(XElement envelope)
    {
        var soap = envelope.Name.Namespace;
        if (soap.NamespaceName is not (Soap11 or Soap12) || envelope.Name != soap + "Envelope")
            return null;

        // Reject ambiguous bodies, including a fault alongside a payment response.
        if (envelope.Elements(soap + "Body").ToArray() is not [var body]
            || body.Elements().ToArray() is not [var response])
            return null;

        return response.Name == Water + "PaymentResponse" ? response : null;
    }

    private static string? ReadOptional(XElement response, string field)
    {
        var value = response.Element(Water + field)?.Value.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
