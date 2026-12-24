import React, {useState} from 'react';

interface SubsystemSpec {
  id: string;
  title: string;
  layer: 'Presentation (WPF MVVM)' | 'Core Services' | 'Security & XML Hardening' | 'WCF SOAP Transport';
  protocol: string;
  summary: string;
  resilienceDesign: string;
  repoPaths: string[];
}

const SUBSYSTEMS: SubsystemSpec[] = [
  {
    id: 'discovery',
    title: 'Triple-Vector WS-Discovery Engine',
    layer: 'Core Services',
    protocol: 'UDP 3702 (Multicast 239.255.255.250 + Directed Broadcast + Unicast Sweep)',
    summary:
      'Locates ONVIF cameras across multi-homed laptops and managed enterprise switches where IGMP snooping frequently drops standard multicast probes, while stripping digital I/O relay noise from camera display names.',
    resilienceDesign:
      'Executes concurrent socket listeners per IPv4 interface with linked cancellation timeouts and vendor regex normalization (Avigilon H4A/H5A, Axis, Hanwha, Hikvision, Dahua, Bosch, Honeywell).',
    repoPaths: [
      'OnvifEventValidator.Core/Services/OnvifDiscoveryService.cs',
      'OnvifEventValidator.Core/Models/DiscoveredDevice.cs',
      'OnvifEventValidator.Core/Models/NetworkAdapterInfo.cs',
    ],
  },
  {
    id: 'pullpoint',
    title: 'PullPoint Subscription & OASIS Auto-Renew Engine',
    layer: 'WCF SOAP Transport',
    protocol: 'SOAP 1.2 + WS-Addressing 1.0 (CreatePullPointSubscription, PullMessages, Renew, Unsubscribe)',
    summary:
      'Emulates Avigilon Unity Video long-polling against camera Event Services while maintaining a background 3-minute OASIS Renew lease loop so multi-hour field validation tests do not drop after initial lease expiry.',
    resilienceDesign:
      'Serializes WCF channel operations with SemaphoreSlim, rewrites loopback (127.0.0.1/localhost) camera XAddrs back to the routed IP, and runs non-deadlocking ThreadPool teardown on window close.',
    repoPaths: [
      'OnvifEventValidator.Core/Services/OnvifEventService.cs',
      'OnvifEventValidator.Core/Contracts/IEventsService.cs',
      'OnvifEventValidator.Core/Contracts/IPullPointSubscription.cs',
    ],
  },
  {
    id: 'security',
    title: 'WS-Security Digest & XXE Defense Layer',
    layer: 'Security & XML Hardening',
    protocol: 'OASIS UsernameToken PasswordDigest (SHA-1(Nonce + Created + Password)) & Hardened XmlReader',
    summary:
      'Protects camera passwords in unmanaged BSTR/SecureString memory, compensates outgoing WS-Security timestamps for camera clock skew, escapes custom SOAP XML fields, and blocks DTD/XXE payloads.',
    resilienceDesign:
      'Zeroes unmanaged BSTR and byte buffers immediately after hashing; enforces DtdProcessing.Prohibit and XmlResolver = null on every inbound SOAP response and notification payload.',
    repoPaths: [
      'OnvifEventValidator.Core/Security/AppCredentials.cs',
      'OnvifEventValidator.Core/Security/PasswordDigestCalculator.cs',
      'OnvifEventValidator.Core/Security/SecureXmlReaderFactory.cs',
      'OnvifEventValidator.Core/Security/WsSecurityMessageInspector.cs',
    ],
  },
  {
    id: 'auditor',
    title: 'Zero-Trust Unity Conformance & Clock Sync Auditor',
    layer: 'Core Services',
    protocol: 'WS-BaseNotification TopicSet + ONVIF SetSystemDateAndTime / GetProfiles',
    summary:
      'Refuses to trust static camera WSDL advertisements. Holds Motion, Analytics, Tamper, and I/O capabilities at Pending Trigger until a live PropertyOperation="Changed" active payload arrives with a synced clock.',
    resilienceDesign:
      'Distinguishes historical Initialized baseline snapshots from real-time Changed transitions, extracts all multi-attribute SimpleItem/ElementItem pairs, and verifies manual ONVIF UTC clock sync via read-back.',
    repoPaths: [
      'OnvifEventValidator.Core/Services/XmlEventParser.cs',
      'OnvifEventValidator.Core/Services/DeviceCapabilitiesService.cs',
      'OnvifEventValidator.Core/Services/MediaStreamService.cs',
      'OnvifEventValidator.Core/Models/OnvifProfileFeature.cs',
    ],
  },
  {
    id: 'mvvm',
    title: 'WPF MVVM Workstation & Raw SOAP Inspector',
    layer: 'Presentation (WPF MVVM)',
    protocol: '.NET 8 WPF + CommunityToolkit.Mvvm + Microsoft.Extensions.DependencyInjection',
    summary:
      'Provides a three-tab diagnostic console (Profile Conformance Matrix, Video Streams with RTSP copy, and Live Event Telemetry with raw formatted XML inspection) compiled as a standalone single-file executable.',
    resilienceDesign:
      'Clones self-disposing AppCredentials for concurrent background queries with session CancellationTokenSource isolation so rapid Disconnect clicks do not race against unmanaged memory disposal.',
    repoPaths: [
      'OnvifEventValidator.UI/ViewModels/MainViewModel.cs',
      'OnvifEventValidator.UI/MainWindow.xaml',
      'OnvifEventValidator.UI/App.xaml.cs',
      'OnvifEventValidator.UI/Hosting/ServiceCollectionExtensions.cs',
    ],
  },
];

export default function InteractiveArchitectureExplorer(): React.ReactElement {
  const [selectedId, setSelectedId] = useState<string>(SUBSYSTEMS[0].id);
  const active = SUBSYSTEMS.find((s) => s.id === selectedId) ?? SUBSYSTEMS[0];

  return (
    <div
      style={{
        border: '1px solid var(--ifm-color-emphasis-300)',
        borderRadius: '10px',
        padding: '1.25rem',
        marginBottom: '1.75rem',
        background: 'var(--ifm-background-surface-color)',
      }}>
      <div style={{marginBottom: '0.9rem', fontWeight: 700, fontSize: '1.05rem'}}>
        Interactive Architecture Explorer — Click a Subsystem to Inspect Internals
      </div>

      <div style={{display: 'flex', flexWrap: 'wrap', gap: '0.5rem', marginBottom: '1.25rem'}}>
        {SUBSYSTEMS.map((item) => {
          const isSelected = item.id === active.id;
          return (
            <button
              key={item.id}
              type="button"
              onClick={() => setSelectedId(item.id)}
              style={{
                padding: '0.5rem 0.85rem',
                borderRadius: '6px',
                border: isSelected
                  ? '2px solid var(--ifm-color-primary)'
                  : '1px solid var(--ifm-color-emphasis-300)',
                background: isSelected
                  ? 'var(--ifm-color-primary-darkest)'
                  : 'var(--ifm-color-emphasis-100)',
                color: isSelected ? '#ffffff' : 'var(--ifm-font-color-base)',
                cursor: 'pointer',
                fontWeight: 600,
                fontSize: '0.86rem',
              }}>
              {item.title}
            </button>
          );
        })}
      </div>

      <div
        style={{
          padding: '1rem',
          borderRadius: '8px',
          border: '1px solid var(--ifm-color-emphasis-200)',
        }}>
        <div style={{display: 'flex', flexWrap: 'wrap', justifyContent: 'space-between', gap: '0.5rem', marginBottom: '0.6rem'}}>
          <span style={{fontWeight: 700, fontSize: '1.1rem'}}>{active.title}</span>
          <span
            style={{
              fontSize: '0.78rem',
              padding: '0.2rem 0.6rem',
              borderRadius: '999px',
              background: 'var(--ifm-color-emphasis-200)',
              fontWeight: 600,
            }}>
            {active.layer}
          </span>
        </div>

        <p style={{marginBottom: '0.6rem'}}>
          <strong>Protocol / Interface:</strong> <code>{active.protocol}</code>
        </p>
        <p style={{marginBottom: '0.6rem'}}>{active.summary}</p>
        <p style={{marginBottom: '0.75rem'}}>
          <strong>Resilience &amp; Security Design:</strong> {active.resilienceDesign}
        </p>

        <div>
          <strong>Repository Source Files:</strong>
          <ul style={{marginTop: '0.35rem', marginBottom: 0}}>
            {active.repoPaths.map((p) => (
              <li key={p}>
                <code>{p}</code>
              </li>
            ))}
          </ul>
        </div>
      </div>
    </div>
  );
}