# ONVIF Event Validator

**Zero-Trust ONVIF Camera Event Telemetry & Avigilon Unity Conformance Auditor**

ONVIF Event Validator is a lightweight, zero-install, single-file Windows desktop utility (`C# / .NET 8 / WPF`) built to empirically validate which ONVIF PullPoint events an IP camera emits on the wireâ€”and whether **Avigilon Unity Video** will ingest them cleanly.

* **Interactive Documentation & Field Guide:** `https://dva-moto.github.io/OnvifEventValidator/`
* **Download Portable Windows `.EXE` (No Install Required):** `https://github.com/DVA-MOTO/OnvifEventValidator/releases/latest`

---

## Why This Tool Exists

Standard ONVIF utilities often report a green checkmark simply because a camera advertises `MotionAlarm` or `CellMotionDetector` in its static `GetEventProperties` XML. In field deployments, legacy or non-conformant cameras frequently advertise those topics and emit an initial `PropertyOperation="Initialized"` (`false`) snapshot, yet fail to emit live `PropertyOperation="Changed"` (`true`) triggersâ€”or stamp events with factory-reset `2000-01-05` clocks that Avigilon Unity rejects.

**ONVIF Event Validator enforces a Zero-Trust Empirical Model:**
* **Pending Trigger (`â—‹`):** Event capability is advertised in WSDL, awaiting physical proof on the wire.
* **Verified (`âœ”`):** Issued only after a live `PropertyOperation="Changed"` active payload arrives over PullPoint with a synchronized UTC clock.
* **Failed (`âš `):** Flags critical Avigilon Unity blockers immediately (such as `> 5 min` camera clock skew or empty `<tt:Data>` payloads).
* **WebUI-Free ONVIF Clock Sync:** Pushes your PC's UTC time and local POSIX timezone via `SetSystemDateAndTime` with immediate `GetSystemDateAndTime` read-back verificationâ€”ideal for legacy ActiveX cameras whose web UIs no longer open in modern browsers.

---

## Quick Start (Field Technicians & Integrators)

1. Download **`OnvifEventValidator.exe`** from [GitHub Releases](https://github.com/DVA-MOTO/OnvifEventValidator/releases/latest).
2. Double-click `OnvifEventValidator.exe` on any 64-bit Windows 10/11 or Windows Server machine (no `.NET` install or admin rights required).
3. Select your network interface and click **Scan Local Subnet** (uses Multicast + Broadcast + `.1-.254` Unicast Sweep to bypass switch IGMP snooping), or enter `http://<CAMERA_IP>` manually.
4. Enter the camera's **ONVIF Administrator** credentials and click **Connect & Subscribe**.
5. Walk in front of the camera to verify live `Operation=Changed` (`true`/`false`) events arrive in **Live Event Telemetry** and promote **Video Motion Detection** to **`âœ” Verified`**.

---

## Developer Quick Start (Build & Test From Source)

### Prerequisites
* .NET 8.0 SDK (or .NET 10+ SDK targeting `net8.0` / `net8.0-windows` on Windows)

### Run Tests & Build Portable Single-File Executable
~~~powershell
# Run the xUnit security (XXE / WS-Security Digest) & conformance test suite
dotnet test OnvifEventValidator.Tests\OnvifEventValidator.Tests.csproj -c Release

# Publish standalone single-file win-x64 executable
dotnet publish OnvifEventValidator.UI\OnvifEventValidator.UI.csproj -p:PublishProfile=PortableSingleFile
~~~

Output executable: `OnvifEventValidator.UI\bin\Release\net8.0-windows\publish\win-x64\OnvifEventValidator.exe`

---

## Solution Structure

* `OnvifEventValidator.Core/` â€” WCF SOAP 1.2 PullPoint + OASIS `Renew` engine, triple-vector WS-Discovery, `SecureString` OASIS SHA-1 `PasswordDigest`, XXE-hardened `SecureXmlReaderFactory`, and multi-item `XmlEventParser`.
* `OnvifEventValidator.UI/` â€” WPF MVVM workstation (`CommunityToolkit.Mvvm` + `Microsoft.Extensions.DependencyInjection`).
* `OnvifEventValidator.Tests/` â€” xUnit unit tests verifying cryptographic digest headers, XXE defense, clock-drift rules, and zero-trust states.
* `website/` â€” Interactive Docusaurus v3.7 TypeScript documentation portal deployed to GitHub Pages.