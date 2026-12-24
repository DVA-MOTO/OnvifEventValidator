using System;
using System.ServiceModel;
using System.Xml;

namespace OnvifEventValidator.Core.Contracts
{
    [MessageContract(IsWrapped = true, WrapperName = "PullMessages", WrapperNamespace = "http://www.onvif.org/ver10/events/wsdl")]
    public sealed class PullMessagesRequest
    {
        [MessageBodyMember(Namespace = "http://www.onvif.org/ver10/events/wsdl", Order = 0)]
        public string Timeout { get; set; } = "PT5S";

        [MessageBodyMember(Namespace = "http://www.onvif.org/ver10/events/wsdl", Order = 1)]
        public int MessageLimit { get; set; } = 100;
    }

    [MessageContract(IsWrapped = true, WrapperName = "PullMessagesResponse", WrapperNamespace = "http://www.onvif.org/ver10/events/wsdl")]
    public sealed class PullMessagesResponse
    {
        [MessageBodyMember(Namespace = "http://www.onvif.org/ver10/events/wsdl", Order = 0)]
        public DateTime CurrentTime { get; set; }

        [MessageBodyMember(Namespace = "http://www.onvif.org/ver10/events/wsdl", Order = 1)]
        public DateTime TerminationTime { get; set; }

        [MessageBodyMember(Namespace = "http://www.onvif.org/ver10/events/wsdl", Order = 2)]
        public XmlElement[]? NotificationMessage { get; set; }
    }

    [MessageContract(IsWrapped = true, WrapperName = "Unsubscribe", WrapperNamespace = "http://docs.oasis-open.org/wsn/b-2")]
    public sealed class UnsubscribeRequest
    {
    }

    [MessageContract(IsWrapped = true, WrapperName = "UnsubscribeResponse", WrapperNamespace = "http://docs.oasis-open.org/wsn/b-2")]
    public sealed class UnsubscribeResponse
    {
    }
}