using System.ServiceModel;
using System.ServiceModel.Channels;
using System.Threading.Tasks;

namespace OnvifEventValidator.Core.Contracts
{
    /// <summary>
    /// WCF Service Contract representing the primary ONVIF Event Web Service endpoint.
    /// Uses raw Message exchange to maintain complete resilience against vendor-specific WS-Addressing dialects.
    /// </summary>
    [ServiceContract(Namespace = "http://www.onvif.org/ver10/events/wsdl")]
    public interface IEventsService
    {
        [OperationContract(
            Action = "http://www.onvif.org/ver10/events/wsdl/EventPortType/CreatePullPointSubscriptionRequest",
            ReplyAction = "*")]
        Task<Message> CreatePullPointSubscriptionAsync(Message request);
    }
}