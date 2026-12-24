# ONVIF Event Validator - High Level Tracker

## 1. Project Overview
A zero-trust, portable Windows WPF application for field technicians, security integrators, and VMS engineers to discover ONVIF IP cameras, inspect real-time PullPoint SOAP 1.2 event streams, synchronize skewed camera clocks via ONVIF, and empirically verify which motion, tamper, I/O, and analytics events are conformant with Avigilon Unity Video.

## 2. Technical Stack
* **Language/Framework:** C# / .NET 8.0 (`net8.0` Core & Tests, `net8.0-windows` WPF UI)
* **UI Framework:** WPF (Windows Presentation Foundation)
* **Architecture Pattern:** MVVM via `CommunityToolkit.Mvvm` + `Microsoft.Extensions.DependencyInjection`
* **Network Layer:** WCF (`System.ServiceModel`) + Pooled `SocketsHttpHandler` SOAP 1.2 Helper
* **Documentation Portal:** Docusaurus v3.7 (TypeScript, Mermaid 10.9.3, Interactive React 19 Components) on GitHub Pages
* **Distribution:** Single-file self-contained portable `.exe` (`PortableSingleFile.pubxml` -> GitHub Releases)

## 3. High-Level Epic Status
| Epic ID | Description | Status |
|---|---|---|
| EPC-01 | Foundational Core & Models | COMPLETED |
| EPC-02 | WCF Communication, Renewal & Security Layer | COMPLETED |
| EPC-03 | UI Development, Zero-Trust Empirical Conformance & Clock Sync | COMPLETED |
| EPC-04 | Unit Testing & Single-File Portable Packaging | COMPLETED |
| EPC-05 | Release Packaging, Interactive GitHub Pages Portal, Repo Hygiene & Launch | IN PROGRESS |