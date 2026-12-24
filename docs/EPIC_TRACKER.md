# ONVIF Event Validator - Epic & Task Tracker

## EPC-01: Foundational Core & Models
**Status:** COMPLETED
| Task ID | Description | Status |
|---|---|---|
| TSK-01.1 | Define ONVIF Models, Multi-Item Dictionaries, and Core Interfaces | COMPLETED |
| TSK-01.2 | Implement Thread-Safe Cloneable `AppCredentials` (`SecureString`) | COMPLETED |
| TSK-01.3 | Configure Dependency Injection Container in WPF Host | COMPLETED |

## EPC-02: WCF Communication & Security Layer
**Status:** COMPLETED
| Task ID | Description | Status |
|---|---|---|
| TSK-02.1 | WCF Service Contracts (`CreatePullPointSubscription`, `PullMessages`, `Renew`, `Unsubscribe`) | COMPLETED |
| TSK-02.2 | WS-Security Message Inspector & XML-Escaped `OnvifSoapClientHelper` | COMPLETED |
| TSK-02.3 | Secure XML Parsing (`DtdProcessing.Prohibit` XXE Protection) & Auto-Renew Loop | COMPLETED |

## EPC-03: UI Development & Avigilon Unity Conformance
**Status:** COMPLETED
| Task ID | Description | Status |
|---|---|---|
| TSK-03.1 | Main Window, Triple-Vector WS-Discovery, Profile Conformance & Video Stream Tabs | COMPLETED |
| TSK-03.2 | Session Cancellation, Non-Deadlocking Shutdown & Cloned Credential Lifetimes | COMPLETED |
| TSK-03.3 | Zero-Trust Empirical Event Verification & ONVIF `SetSystemDateAndTime` Sync | COMPLETED |

## EPC-04: Finalization & Packaging
**Status:** COMPLETED
| Task ID | Description | Status |
|---|---|---|
| TSK-04.1 | xUnit Security, XXE, Clock-Drift & Zero-Trust Conformance Test Suite (10 Tests) | COMPLETED |
| TSK-04.2 | Single-File Portable `.exe` Publish Profile (`PortableSingleFile.pubxml`) | COMPLETED |

## EPC-05: Release Packaging, Interactive GitHub Pages Portal, Repo Hygiene & Launch
**Status:** IN PROGRESS
| Task ID | Description | Status |
|---|---|---|
| TSK-05.1 | Workspace Discovery, `.gitignore` Hardening & Release Binary Audit | COMPLETED |
| TSK-05.2 | Scaffold Docusaurus v3.7 Interactive Documentation Portal (`website/`) | COMPLETED |
| TSK-05.3 | Author Modular End-User & Developer MDX Guides & Verify Static Build | COMPLETED |
| TSK-05.4 | Public GitHub Push, Zero-Server GitHub Pages CI/CD & `v1.0.0` Release | NOT STARTED |
| TSK-05.5 | Deep Repository Hygiene & Dead-Code Audit | NOT STARTED |
| TSK-05.6 | Clean-Room Clone, Compile & Release Smoke Test + Dual-Audience Announcement | NOT STARTED |