using System;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.ServiceModel.Dispatcher;
using OnvifEventValidator.Core.Interfaces;
using OnvifEventValidator.Core.Models;

namespace OnvifEventValidator.Core.Security
{
    public sealed class WsSecurityMessageInspector : IClientMessageInspector
    {
        private readonly IAppCredentials _credentials;
        private readonly IPasswordDigestCalculator _calculator;
        private readonly TimeSpan _clockOffset;

        public WsSecurityMessageInspector(IAppCredentials credentials, IPasswordDigestCalculator calculator, TimeSpan clockOffset = default)
        {
            _credentials = credentials ?? throw new ArgumentNullException(nameof(credentials));
            _calculator = calculator ?? throw new ArgumentNullException(nameof(calculator));
            _clockOffset = clockOffset;
        }

        public object? BeforeSendRequest(ref Message request, IClientChannel channel)
        {
            PasswordDigestResult digestResult = _calculator.CalculateDigest(_credentials, _clockOffset);
            request.Headers.Add(new WsSecurityHeader(_credentials.Username, digestResult.Digest, digestResult.NonceBase64, digestResult.CreatedTimestamp));
            return null;
        }

        public void AfterReceiveReply(ref Message reply, object correlationState) { }
    }
}