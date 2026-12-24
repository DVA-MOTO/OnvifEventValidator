using System.ServiceModel;
using System.ServiceModel.Channels;
using System.Threading.Tasks;

namespace OnvifEventValidator.Core.Contracts
{
    [ServiceContract(Namespace = "http://www.onvif.org/ver10/events/wsdl")]
    public interface IPullPointSubscription
    {
        [OperationContract(
            Action = "http://www.onvif.org/ver10/events/wsdl/PullPointSubscription/PullMessagesRequest",
            ReplyAction = "*")]
        Task<Message> PullMessagesAsync(Message request);

        [OperationContract(
            Action = "http://docs.oasis-open.org/wsn/bw-2/SubscriptionManager/RenewRequest",
            ReplyAction = "*")]
        Task<Message> RenewAsync(Message request);

        [OperationContract(
            Action = "http://docs.oasis-open.org/wsn/bw-2/SubscriptionManager/UnsubscribeRequest",
            ReplyAction = "*")]
        Task<Message> UnsubscribeAsync(Message request);
    }
}
