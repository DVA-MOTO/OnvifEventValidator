using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using OnvifEventValidator.Core.Contracts;
using OnvifEventValidator.Core.Interfaces;
using OnvifEventValidator.Core.Models;
using OnvifEventValidator.Core.Security;

namespace OnvifEventValidator.Core.Services
{
    public sealed class OnvifEventService : IOnvifEventService, IDisposable
    {
        private const string CreatePullPointAction = "http://www.onvif.org/ver10/events/wsdl/EventPortType/CreatePullPointSubscriptionRequest";
        private const string PullMessagesAction = "http://www.onvif.org/ver10/events/wsdl/PullPointSubscription/PullMessagesRequest";
        private const string RenewAction = "http://docs.oasis-open.org/wsn/bw-2/SubscriptionManager/RenewRequest";
        private const string UnsubscribeAction = "http://docs.oasis-open.org/wsn/bw-2/SubscriptionManager/UnsubscribeRequest";
        private const string GetSystemDateAndTimeAction = "http://www.onvif.org/ver10/device/wsdl/GetSystemDateAndTime";
        private const string GetCapabilitiesAction = "http://www.onvif.org/ver10/device/wsdl/GetCapabilities";
        private const string GetEventPropertiesAction = "http://www.onvif.org/ver10/events/wsdl/GetEventProperties";

        private static readonly TimeSpan RenewalInterval = TimeSpan.FromMinutes(3);

        private readonly IPasswordDigestCalculator _digestCalculator;
        private readonly IXmlEventParser _xmlEventParser;
        private readonly SemaphoreSlim _channelLock = new(1, 1);

        private CancellationTokenSource? _pollingCts;
        private Task? _pollingTask;
        private Task? _renewalTask;
        private IPullPointSubscription? _subscriptionClient;
        private ChannelFactory<IPullPointSubscription>? _subChannelFactory;
        private IAppCredentials? _activeCredentials;
        private HashSet<string> _advertisedTopics = new(StringComparer.OrdinalIgnoreCase);
        private bool _isSubscribed;
        private TimeSpan _cameraClockOffset = TimeSpan.Zero;

        public event EventHandler<OnvifEvent>? EventReceived;
        public event EventHandler<string>? StatusMessageUpdated;
        public bool IsSubscribed => _isSubscribed;
        public TimeSpan CameraClockOffset => _cameraClockOffset;
        public IReadOnlySet<string> AdvertisedTopics => _advertisedTopics;

        public OnvifEventService(IPasswordDigestCalculator digestCalculator, IXmlEventParser xmlEventParser)
        {
            _digestCalculator = digestCalculator ?? throw new ArgumentNullException(nameof(digestCalculator));
            _xmlEventParser = xmlEventParser ?? throw new ArgumentNullException(nameof(xmlEventParser));
        }

        public async Task StartSubscriptionAsync(string deviceEndpoint, IAppCredentials credentials, CancellationToken cancellationToken = default)
        {
            if (_isSubscribed) await StopSubscriptionAsync();
            if (credentials == null) throw new ArgumentNullException(nameof(credentials));

            _activeCredentials = new AppCredentials(credentials.Username, credentials.SecurePassword);
            Uri targetUri = OnvifSoapClientHelper.NormalizeEndpoint(deviceEndpoint);

            StatusMessageUpdated?.Invoke(this, $"Synchronizing device clock with {targetUri.Host}...");
            DateTime? camUtc = await OnvifSoapClientHelper.QueryCameraUtcTimeAsync(targetUri, _digestCalculator, _activeCredentials, cancellationToken); _cameraClockOffset = camUtc.HasValue ? (camUtc.Value - DateTime.UtcNow) : TimeSpan.Zero;
            StatusMessageUpdated?.Invoke(this, $"Clock synchronized (offset: {_cameraClockOffset.TotalSeconds:F1}s). Resolving services...");

            Uri resolvedEventsUri = await ResolveEventsEndpointAsync(targetUri, _activeCredentials, cancellationToken);
            _advertisedTopics = await QueryAdvertisedTopicsAsync(resolvedEventsUri, _activeCredentials, cancellationToken);

            StatusMessageUpdated?.Invoke(this, $"Connecting to event service at {resolvedEventsUri} ({_advertisedTopics.Count} topic node(s) advertised)...");

            CustomBinding binding = CreateOnvifBinding();
            ChannelFactory<IEventsService>? eventsFactory = null;
            IEventsService? eventsClient = null;
            Message? responseMessage = null;

            try
            {
                eventsFactory = new ChannelFactory<IEventsService>(binding, new EndpointAddress(resolvedEventsUri));
                eventsFactory.Endpoint.EndpointBehaviors.Add(new WsSecurityEndpointBehavior(_activeCredentials, _digestCalculator, _cameraClockOffset));
                eventsClient = eventsFactory.CreateChannel();

                string createPullPointSoapBody = "<tev:CreatePullPointSubscription xmlns:tev=\"http://www.onvif.org/ver10/events/wsdl\"><tev:InitialTerminationTime>PT600S</tev:InitialTerminationTime></tev:CreatePullPointSubscription>";
                using XmlReader createReader = SecureXmlReaderFactory.CreateReader(createPullPointSoapBody);
                using Message requestMessage = Message.CreateMessage(MessageVersion.Soap12WSAddressing10, CreatePullPointAction, createReader);

                responseMessage = await eventsClient.CreatePullPointSubscriptionAsync(requestMessage).WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);

                ((IClientChannel)eventsClient).Close();
                eventsFactory.Close();
            }
            catch (Exception ex)
            {
                if (eventsClient != null) { try { ((IClientChannel)eventsClient).Abort(); } catch { } }
                if (eventsFactory != null) { try { eventsFactory.Abort(); } catch { } }
                _activeCredentials.Dispose();
                _activeCredentials = null;
                throw new InvalidOperationException($"Subscription negotiation failed at {resolvedEventsUri}: {ex.Message}. Verify user permissions and credentials.", ex);
            }

            using (responseMessage)
            {
                if (responseMessage.IsFault)
                {
                    MessageFault fault = MessageFault.CreateFault(responseMessage, int.MaxValue);
                    string faultReason = fault.Reason.GetMatchingTranslation().Text;
                    string faultCode = fault.Code?.SubCode?.Name ?? fault.Code?.Name ?? "SoapFault";
                    _activeCredentials.Dispose();
                    _activeCredentials = null;
                    throw new InvalidOperationException($"Camera SOAP Fault [{faultCode}]: {faultReason}");
                }

                string responseBodyXml;
                using (XmlReader bodyReader = responseMessage.GetReaderAtBodyContents())
                {
                    responseBodyXml = bodyReader.ReadOuterXml();
                }

                (string subAddress, List<AddressHeader> addressHeaders) = ExtractSubscriptionEndpoint(responseBodyXml);
                if (string.IsNullOrWhiteSpace(subAddress))
                {
                    _activeCredentials.Dispose();
                    _activeCredentials = null;
                    throw new InvalidOperationException($"Camera response did not contain a Subscription Address. Payload: {responseBodyXml}");
                }

                Uri subUri = ResolveSubscriptionEndpoint(resolvedEventsUri, subAddress);
                EndpointAddress subEndpointAddress = addressHeaders.Count > 0
                    ? new EndpointAddress(subUri, addressHeaders.ToArray())
                    : new EndpointAddress(subUri);

                StatusMessageUpdated?.Invoke(this, "Subscription established. Actively monitoring telemetry (Auto-Renew active)...");

                _subChannelFactory = new ChannelFactory<IPullPointSubscription>(binding, subEndpointAddress);
                _subChannelFactory.Endpoint.EndpointBehaviors.Add(new WsSecurityEndpointBehavior(_activeCredentials, _digestCalculator, _cameraClockOffset));

                _subscriptionClient = _subChannelFactory.CreateChannel();
                _isSubscribed = true;
                _pollingCts = new CancellationTokenSource();

                _pollingTask = Task.Run(() => PollMessagesLoopAsync(_subscriptionClient, _pollingCts.Token));
                _renewalTask = Task.Run(() => RenewalLoopAsync(_subscriptionClient, _pollingCts.Token));
            }
        }

        private async Task RenewalLoopAsync(IPullPointSubscription client, CancellationToken token)
        {
            using var timer = new PeriodicTimer(RenewalInterval);
            try
            {
                while (await timer.WaitForNextTickAsync(token))
                {
                    await _channelLock.WaitAsync(token);
                    try
                    {
                        string renewBody = "<wsnt:Renew xmlns:wsnt=\"http://docs.oasis-open.org/wsn/b-2\"><wsnt:TerminationTime>PT600S</wsnt:TerminationTime></wsnt:Renew>";
                        using XmlReader renewReader = SecureXmlReaderFactory.CreateReader(renewBody);
                        using Message renewRequest = Message.CreateMessage(MessageVersion.Soap12WSAddressing10, RenewAction, renewReader);
                        using Message renewResponse = await client.RenewAsync(renewRequest);

                        if (renewResponse.IsFault)
                        {
                            MessageFault fault = MessageFault.CreateFault(renewResponse, int.MaxValue);
                            StatusMessageUpdated?.Invoke(this, $"Subscription Renew warning: {fault.Reason.GetMatchingTranslation().Text}");
                        }
                        else
                        {
                            StatusMessageUpdated?.Invoke(this, $"PullPoint lease renewed (+600s) at {DateTime.Now:HH:mm:ss}.");
                        }
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
                    catch (Exception ex) { StatusMessageUpdated?.Invoke(this, $"Subscription Renew notice: {ex.Message}"); }
                    finally { _channelLock.Release(); }
                }
            }
            catch (OperationCanceledException) { }
        }

        private async Task<HashSet<string>> QueryAdvertisedTopicsAsync(Uri eventsUri, IAppCredentials credentials, CancellationToken token)
        {
            var topics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string soap = OnvifSoapClientHelper.BuildAuthenticatedSoapEnvelope(
                    _digestCalculator,
                    credentials,
                    GetEventPropertiesAction,
                    eventsUri.ToString(),
                    "<tev:GetEventProperties xmlns:tev=\"http://www.onvif.org/ver10/events/wsdl\"/>",
                    _cameraClockOffset);

                XDocument? doc = await OnvifSoapClientHelper.PostSoapAsync(eventsUri, GetEventPropertiesAction, soap, TimeSpan.FromSeconds(6), token);
                XElement? topicSet = doc?.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("TopicSet", StringComparison.OrdinalIgnoreCase));
                if (topicSet != null) ExtractTopicPaths(topicSet, string.Empty, topics);
            }
            catch { }

            return topics;
        }

        private static void ExtractTopicPaths(XElement parent, string currentPath, HashSet<string> results)
        {
            foreach (XElement child in parent.Elements())
            {
                if (child.Name.LocalName.Equals("documentation", StringComparison.OrdinalIgnoreCase) ||
                    child.Name.LocalName.Equals("MessageDescription", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string nextPath = string.IsNullOrEmpty(currentPath) ? child.Name.LocalName : $"{currentPath}/{child.Name.LocalName}";
                results.Add(nextPath);

                ExtractTopicPaths(child, nextPath, results);
            }
        }

        private async Task<TimeSpan> GetCameraClockOffsetAsync(Uri baseUri, CancellationToken token)
        {
            Uri deviceServiceUri = new Uri(new Uri(baseUri.GetLeftPart(UriPartial.Authority)), "/onvif/device_service");
            string soap = "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                          "<soap:Envelope xmlns:soap=\"http://www.w3.org/2003/05/soap-envelope\" " +
                          "xmlns:wsa=\"http://www.w3.org/2005/08/addressing\" " +
                          "xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\">" +
                          "<soap:Header>" +
                          $"<wsa:Action>{GetSystemDateAndTimeAction}</wsa:Action>" +
                          $"<wsa:To>{OnvifSoapClientHelper.EscapeXml(deviceServiceUri.ToString())}</wsa:To>" +
                          "</soap:Header>" +
                          "<soap:Body><tds:GetSystemDateAndTime /></soap:Body>" +
                          "</soap:Envelope>";

            try
            {
                XDocument? doc = await OnvifSoapClientHelper.PostSoapAsync(deviceServiceUri, GetSystemDateAndTimeAction, soap, TimeSpan.FromSeconds(5), token);
                XElement? utcElem = doc?.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("UTCDateTime", StringComparison.OrdinalIgnoreCase));
                if (utcElem != null)
                {
                    XElement? date = utcElem.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Date", StringComparison.OrdinalIgnoreCase));
                    XElement? time = utcElem.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Time", StringComparison.OrdinalIgnoreCase));
                    if (date != null && time != null)
                    {
                        int year = int.Parse(date.Elements().First(e => e.Name.LocalName.Equals("Year", StringComparison.OrdinalIgnoreCase)).Value);
                        int month = int.Parse(date.Elements().First(e => e.Name.LocalName.Equals("Month", StringComparison.OrdinalIgnoreCase)).Value);
                        int day = int.Parse(date.Elements().First(e => e.Name.LocalName.Equals("Day", StringComparison.OrdinalIgnoreCase)).Value);
                        int hour = int.Parse(time.Elements().First(e => e.Name.LocalName.Equals("Hour", StringComparison.OrdinalIgnoreCase)).Value);
                        int minute = int.Parse(time.Elements().First(e => e.Name.LocalName.Equals("Minute", StringComparison.OrdinalIgnoreCase)).Value);
                        int second = int.Parse(time.Elements().First(e => e.Name.LocalName.Equals("Second", StringComparison.OrdinalIgnoreCase)).Value);

                        return new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc) - DateTime.UtcNow;
                    }
                }
            }
            catch { }

            return TimeSpan.Zero;
        }

        private async Task<Uri> ResolveEventsEndpointAsync(Uri baseUri, IAppCredentials credentials, CancellationToken token)
        {
            Uri deviceServiceUri = new Uri(new Uri(baseUri.GetLeftPart(UriPartial.Authority)), "/onvif/device_service");
            string getCapabilitiesSoap = OnvifSoapClientHelper.BuildAuthenticatedSoapEnvelope(
                _digestCalculator,
                credentials,
                GetCapabilitiesAction,
                deviceServiceUri.ToString(),
                "<tds:GetCapabilities xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\"><tds:Category>Events</tds:Category></tds:GetCapabilities>",
                _cameraClockOffset);

            try
            {
                XDocument? doc = await OnvifSoapClientHelper.PostSoapAsync(deviceServiceUri, GetCapabilitiesAction, getCapabilitiesSoap, TimeSpan.FromSeconds(6), token);
                XElement? eventsElem = doc?.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("Events", StringComparison.OrdinalIgnoreCase));
                XElement? xAddrElem = eventsElem?.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("XAddr", StringComparison.OrdinalIgnoreCase));
                if (xAddrElem != null && Uri.TryCreate(xAddrElem.Value.Trim(), UriKind.Absolute, out Uri? xAddrUri))
                {
                    return new UriBuilder(xAddrUri) { Host = baseUri.Host, Port = baseUri.Port }.Uri;
                }
            }
            catch { }

            string path = baseUri.AbsolutePath.TrimEnd('/');
            return !string.IsNullOrEmpty(path) && path != "/" ? baseUri : new Uri(baseUri, "/onvif/services");
        }

        public async Task StopSubscriptionAsync()
        {
            if (!_isSubscribed) return;

            try
            {
                StatusMessageUpdated?.Invoke(this, "Terminating active subscription...");
                _pollingCts?.Cancel();

                var runningTasks = new List<Task>();
                if (_pollingTask != null) runningTasks.Add(_pollingTask);
                if (_renewalTask != null) runningTasks.Add(_renewalTask);
                if (runningTasks.Count > 0) await Task.WhenAny(Task.WhenAll(runningTasks), Task.Delay(3000));

                if (_subscriptionClient != null)
                {
                    try
                    {
                        string unsubBody = "<Unsubscribe xmlns=\"http://docs.oasis-open.org/wsn/b-2\"/>";
                        using XmlReader unsubReader = SecureXmlReaderFactory.CreateReader(unsubBody);
                        using Message unsubMessage = Message.CreateMessage(MessageVersion.Soap12WSAddressing10, UnsubscribeAction, unsubReader);
                        using Message _ = await _subscriptionClient.UnsubscribeAsync(unsubMessage);
                    }
                    catch { }

                    try { ((IClientChannel)_subscriptionClient).Close(); }
                    catch { ((IClientChannel)_subscriptionClient).Abort(); }
                }

                if (_subChannelFactory != null)
                {
                    try { _subChannelFactory.Close(); }
                    catch { _subChannelFactory.Abort(); }
                }
            }
            finally
            {
                _isSubscribed = false;
                _pollingCts?.Dispose();
                _pollingCts = null;
                _subscriptionClient = null;
                _subChannelFactory = null;
                _pollingTask = null;
                _renewalTask = null;
                _activeCredentials?.Dispose();
                _activeCredentials = null;
                StatusMessageUpdated?.Invoke(this, "Disconnected. Ready.");
            }
        }

        private async Task PollMessagesLoopAsync(IPullPointSubscription client, CancellationToken token)
        {
            int pollCycle = 0;

            while (!token.IsCancellationRequested)
            {
                pollCycle++;
                try
                {
                    Message pullResponse;
                    await _channelLock.WaitAsync(token);
                    try
                    {
                        string pullBody = "<PullMessages xmlns=\"http://www.onvif.org/ver10/events/wsdl\"><Timeout>PT5S</Timeout><MessageLimit>50</MessageLimit></PullMessages>";
                        using XmlReader pullReader = SecureXmlReaderFactory.CreateReader(pullBody);
                        using Message pullRequest = Message.CreateMessage(MessageVersion.Soap12WSAddressing10, PullMessagesAction, pullReader);
                        pullResponse = await client.PullMessagesAsync(pullRequest);
                    }
                    finally { _channelLock.Release(); }

                    using (pullResponse)
                    {
                        if (pullResponse.IsFault)
                        {
                            MessageFault fault = MessageFault.CreateFault(pullResponse, int.MaxValue);
                            StatusMessageUpdated?.Invoke(this, $"Camera SOAP Fault [Cycle #{pollCycle}]: {fault.Reason.GetMatchingTranslation().Text}");
                            await Task.Delay(2000, token);
                            continue;
                        }

                        using XmlReader reader = pullResponse.GetReaderAtBodyContents();
                        string pullBodyXml = reader.ReadOuterXml();
                        var parsedEvents = _xmlEventParser.ParsePullMessagesResponse(pullBodyXml, _advertisedTopics, _cameraClockOffset);

                        if (parsedEvents.Count > 0)
                        {
                            foreach (OnvifEvent parsedEvent in parsedEvents)
                                EventReceived?.Invoke(this, parsedEvent);

                            StatusMessageUpdated?.Invoke(this, $"Active: Dispatched {parsedEvents.Count} event(s) from camera [Cycle #{pollCycle}].");
                        }
                        else
                        {
                            StatusMessageUpdated?.Invoke(this, $"Listening for events... [Cycle #{pollCycle} OK at {DateTime.Now:HH:mm:ss}]");
                        }
                    }
                }
                catch (TimeoutException)
                {
                    StatusMessageUpdated?.Invoke(this, $"Listening for events... [Cycle #{pollCycle} OK at {DateTime.Now:HH:mm:ss}]");
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    if (token.IsCancellationRequested) break;
                    StatusMessageUpdated?.Invoke(this, $"Polling notice [Cycle #{pollCycle}]: {ex.Message}. Retrying...");
                    await Task.Delay(2000, token);
                }
            }
        }

        private static (string Address, List<AddressHeader> Headers) ExtractSubscriptionEndpoint(string xmlContent)
        {
            using XmlReader reader = SecureXmlReaderFactory.CreateReader(xmlContent);
            XDocument doc = XDocument.Load(reader);

            string address = doc.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("Address", StringComparison.OrdinalIgnoreCase))?.Value?.Trim() ?? string.Empty;
            var headers = new List<AddressHeader>();
            XElement? refParamsElem = doc.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals("ReferenceParameters", StringComparison.OrdinalIgnoreCase));

            if (refParamsElem != null)
            {
                foreach (XElement child in refParamsElem.Elements())
                    headers.Add(AddressHeader.CreateAddressHeader(child.Name.LocalName, child.Name.NamespaceName, child.Value));
            }

            return (address, headers);
        }

        private static CustomBinding CreateOnvifBinding()
        {
            var encoding = new TextMessageEncodingBindingElement { MessageVersion = MessageVersion.Soap12WSAddressing10, WriteEncoding = Encoding.UTF8 };
            var transport = new HttpTransportBindingElement { MaxReceivedMessageSize = 6553600, AuthenticationScheme = System.Net.AuthenticationSchemes.Anonymous, KeepAliveEnabled = true };

            return new CustomBinding(encoding, transport)
            {
                SendTimeout = TimeSpan.FromSeconds(8),
                ReceiveTimeout = TimeSpan.FromSeconds(15),
                OpenTimeout = TimeSpan.FromSeconds(5),
                CloseTimeout = TimeSpan.FromSeconds(5)
            };
        }

        private static Uri ResolveSubscriptionEndpoint(Uri baseUri, string subAddress)
        {
            if (Uri.TryCreate(subAddress, UriKind.Absolute, out Uri? absoluteSubUri))
            {
                if (absoluteSubUri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                    absoluteSubUri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                    absoluteSubUri.Host.Equals("0.0.0.0", StringComparison.OrdinalIgnoreCase))
                {
                    return new UriBuilder(absoluteSubUri) { Scheme = baseUri.Scheme, Host = baseUri.Host, Port = baseUri.Port }.Uri;
                }
                return absoluteSubUri;
            }
            return new Uri(baseUri, subAddress);
        }

        public void Dispose()
        {
            _pollingCts?.Cancel(); try { _subChannelFactory?.Abort(); } catch { }
            _channelLock.Dispose();
        }
    }
}


