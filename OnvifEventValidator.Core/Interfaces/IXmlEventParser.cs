using System;
using System.Collections.Generic;
using OnvifEventValidator.Core.Models;

namespace OnvifEventValidator.Core.Interfaces
{
    public interface IXmlEventParser
    {
        OnvifEvent? ParseNotificationMessage(
            string xmlContent,
            IReadOnlySet<string>? advertisedTopics = null,
            TimeSpan? verifiedCameraClockOffset = null);

        IReadOnlyList<OnvifEvent> ParsePullMessagesResponse(
            string soapResponseXml,
            IReadOnlySet<string>? advertisedTopics = null,
            TimeSpan? verifiedCameraClockOffset = null);
    }
}
