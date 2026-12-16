using System.Xml;
using System.Xml.Linq;
using PayLink.Contracts;

namespace PayLink.Modules.Billers.Integration.AquaCo;

public sealed class AquaCoAdapter
{
    public Outcome MapPaymentResponse(string xml)
    {
        // An unrecognized response cannot justify releasing a payment hold.
        var unknown = new Outcome(BillerOutcome.Inconclusive, null, "Unrecognized AquaCo response.");
        if (string.IsNullOrWhiteSpace(xml))
            return unknown;

        try
        {
            using var input = new StringReader(xml);
            using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
            var envelope = XElement.Load(reader);
            XNamespace soap = envelope.Name.Namespace;
            XNamespace water = "urn:paylink:aquaco:v1";

            if (soap.NamespaceName is not ("http://schemas.xmlsoap.org/soap/envelope/" or "http://www.w3.org/2003/05/soap-envelope")
                || envelope.Name != soap + "Envelope"
                || envelope.Elements(soap + "Body").ToArray() is not [var body]
                || body.Elements().ToArray() is not [var response]
                || response.Name != water + "PaymentResponse")
                return unknown;

            if (response.Elements(water + "Status").ToArray() is not [var status]
                || status.HasElements || status.Value.Trim() != "REJECTED")
                return unknown;

            var reason = response.Element(water + "Reason")?.Value.Trim();
            if (string.IsNullOrWhiteSpace(reason))
                reason = response.Element(water + "ErrorCode")?.Value.Trim();

            return new Outcome(BillerOutcome.Refused, null,
                string.IsNullOrWhiteSpace(reason) ? "AquaCo rejected the payment." : reason);
        }
        catch (XmlException)
        {
            return unknown;
        }
    }
}
