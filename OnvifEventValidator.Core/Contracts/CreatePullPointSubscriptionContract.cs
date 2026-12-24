using System;
using System.ServiceModel;
using System.Xml;

namespace OnvifEventValidator.Core.Contracts
{
    [MessageContract(IsWrapped = true, WrapperName = "CreatePullPointSubscription", WrapperNamespace = "http://www.onvif.org/ver10/events/wsdl")]
    public sealed class CreatePullPointSubscriptionRequest
    {
        [MessageBodyMember(Namespace = "http://www.onvif.org/ver10/events/wsdl", Order = 0)]
        public string? Filter { get; set; }

        [MessageBodyMember(Namespace = "http://www.onvif.org/ver10/events/wsdl", Order = 1)]
        public string? InitialTerminationTime { get; set; }

        [MessageBodyMember(Namespace = "http://www.onvif.org/ver10/events/wsdl", Order = 2)]
        public XmlElement? SubscriptionPolicy { get; set; }
    }

    [MessageContract(IsWrapped = true, WrapperName = "CreatePullPointSubscriptionResponse", WrapperNamespace = "http://www.onvif.org/ver10/events/wsdl")]
    public sealed class CreatePullPointSubscriptionResponse
    {
        [MessageBodyMember(Namespace = "http://www.onvif.org/ver10/events/wsdl", Order = 0)]
        public EndpointReference SubscriptionReference { get; set; } = new EndpointReference();

        [MessageBodyMember(Namespace = "http://www.onvif.org/ver10/events/wsdl", Order = 1)]
        public DateTime CurrentTime { get; set; }

        [MessageBodyMember(Namespace = "http://www.onvif.org/ver10/events/wsdl", Order = 2)]
        public DateTime TerminationTime { get; set; }
    }

    public sealed class EndpointReference
    {
        public string Address { get; set; } = string.Empty;
        public XmlElement[]? ReferenceParameters { get; set; }
    }
}