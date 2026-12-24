using System;
using System.ServiceModel.Channels;
using System.ServiceModel.Description;
using System.ServiceModel.Dispatcher;
using OnvifEventValidator.Core.Interfaces;

namespace OnvifEventValidator.Core.Security
{
    public sealed class WsSecurityEndpointBehavior : IEndpointBehavior
    {
        private readonly IAppCredentials _credentials;
        private readonly IPasswordDigestCalculator _calculator;
        private readonly TimeSpan _clockOffset;

        public WsSecurityEndpointBehavior(IAppCredentials credentials, IPasswordDigestCalculator calculator, TimeSpan clockOffset = default)
        {
            _credentials = credentials ?? throw new ArgumentNullException(nameof(credentials));
            _calculator = calculator ?? throw new ArgumentNullException(nameof(calculator));
            _clockOffset = clockOffset;
        }

        public void AddBindingParameters(ServiceEndpoint endpoint, BindingParameterCollection bindingParameters) { }

        public void ApplyClientBehavior(ServiceEndpoint endpoint, ClientRuntime clientRuntime)
        {
            clientRuntime.ClientMessageInspectors.Add(new WsSecurityMessageInspector(_credentials, _calculator, _clockOffset));
        }

        public void ApplyDispatchBehavior(ServiceEndpoint endpoint, EndpointDispatcher endpointDispatcher) { }
        public void Validate(ServiceEndpoint endpoint) { }
    }
}