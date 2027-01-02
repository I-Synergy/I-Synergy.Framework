# 🚀 I-Synergy Framework

> **Comprehensive .NET framework for building enterprise-grade backend and frontend applications — targets .NET 10 (LTS) and .NET 11 (STS)**

<div align="center">

[![CI](https://github.com/I-Synergy/I-Synergy.Framework/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/I-Synergy/I-Synergy.Framework/actions/workflows/ci.yml)
[![License](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![.NET](https://img.shields.io/badge/.NET-10%20LTS%20%7C%2011%20STS-512BD4?logo=.net)

[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_I-Synergy.Framework&metric=alert_status)](https://sonarcloud.io/dashboard?id=I-Synergy_I-Synergy.Framework)
[![Bugs](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_I-Synergy.Framework&metric=bugs)](https://sonarcloud.io/dashboard?id=I-Synergy_I-Synergy.Framework)
[![Code Smells](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_I-Synergy.Framework&metric=code_smells)](https://sonarcloud.io/dashboard?id=I-Synergy_I-Synergy.Framework)
[![Vulnerabilities](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_I-Synergy.Framework&metric=vulnerabilities)](https://sonarcloud.io/dashboard?id=I-Synergy_I-Synergy.Framework)
[![Security Rating](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_I-Synergy.Framework&metric=security_rating)](https://sonarcloud.io/dashboard?id=I-Synergy_I-Synergy.Framework)
[![Maintainability Rating](https://sonarcloud.io/api/project_badges/measure?project=I-Synergy_I-Synergy.Framework&metric=sqale_rating)](https://sonarcloud.io/dashboard?id=I-Synergy_I-Synergy.Framework)

</div>

## ✨ Key Features

- 🎯 **CQRS Pattern** - Command Query Responsibility Segregation for scalable applications
- 📱 **Multi-Platform Support** - ASP.NET Core, Blazor, MAUI, WPF, WinUI, UWP
- ☁️ **Cloud Ready** - Azure integration and multi-tenant support
- 📊 **Monitoring & Observability** - OpenTelemetry with Application Insights & Sentry
- 💾 **Data Access** - Entity Framework Core with advanced abstractions
- 📅 **Event Sourcing** - Domain event persistence and aggregate replay with AOT-compatible serialization
- ✉️ **Communication** - Mail, Message Bus, and SignalR capabilities
- 🔐 **Authentication** - Enterprise security patterns and multi-tenancy
- 🌍 **Globalization** - Multi-language and localization support
- 📄 **Document Processing** - PDF, Excel with Syncfusion support
- 🧮 **Scientific Computing** - Financial, Geography, Physics, Mathematics libraries
- 🗂️ **Master Data** - ISO countries, currencies, continents and cultures as immutable records in code (keyed by ISO code, with search and postal code validation), mergeable with your own dynamic collections such as VAT codes

---

## 📦 Core Packages

### 🌐 Web & API Development

| Package | Latest Version |
|:---|:---|
| **I-Synergy.Framework.AspNetCore** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.AspNetCore?label=) |
| **I-Synergy.Framework.AspNetCore.Authentication** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.AspNetCore.Authentication?label=) |

### 🏛️ Enterprise Features

| Package | Latest Version |
|:---|:---|
| **I-Synergy.Framework.AspNetCore.Globalization** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.AspNetCore.Globalization?label=) |
| **I-Synergy.Framework.AspNetCore.Monitoring** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.AspNetCore.Monitoring?label=) |
| **I-Synergy.Framework.AspNetCore.MultiTenancy** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.AspNetCore.MultiTenancy?label=) |

### 🎯 Application Architecture

| Package | Latest Version |
|:---|:---|
| **I-Synergy.Framework.Core** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Core?label=) |
| **I-Synergy.Framework.CQRS** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.CQRS?label=) |
| **I-Synergy.Framework.Automations** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Automations?label=) |

### 💾 Data & Persistence

| Package | Latest Version |
|:---|:---|
| **I-Synergy.Framework.EntityFramework** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.EntityFramework?label=) |
| **I-Synergy.Framework.EventSourcing** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.EventSourcing?label=) |
| **I-Synergy.Framework.EventSourcing.EntityFramework** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.EventSourcing.EntityFramework?label=) |
| **I-Synergy.Framework.EventSourcing.Storage** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.EventSourcing.Storage?label=) |
| **I-Synergy.Framework.EventSourcing.Storage.Azure** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.EventSourcing.Storage.Azure?label=) |
| **I-Synergy.Framework.EventSourcing.Storage.S3** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.EventSourcing.Storage.S3?label=) |
| **I-Synergy.Framework.Storage** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Storage?label=) |
| **I-Synergy.Framework.Storage.Azure** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Storage.Azure?label=) |
| **I-Synergy.Framework.Storage.S3** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Storage.S3?label=) |

### 📧 Communication & Messaging

| Package | Latest Version |
|:---|:---|
| **I-Synergy.Framework.Mail** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Mail?label=) |
| **I-Synergy.Framework.Mail.Microsoft365** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Mail.Microsoft365?label=) |
| **I-Synergy.Framework.Mail.SendGrid** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Mail.SendGrid?label=) |
| **I-Synergy.Framework.MessageBus** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.MessageBus?label=) |
| **I-Synergy.Framework.MessageBus.Azure** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.MessageBus.Azure?label=) |
| **I-Synergy.Framework.MessageBus.RabbitMQ** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.MessageBus.RabbitMQ?label=) |

### 🔑 Key Vault & Secrets

| Package | Latest Version |
|:---|:---|
| **I-Synergy.Framework.KeyVault** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.KeyVault?label=) |
| **I-Synergy.Framework.KeyVault.Azure** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.KeyVault.Azure?label=) |
| **I-Synergy.Framework.KeyVault.OpenBao** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.KeyVault.OpenBao?label=) |

### 🔍 Monitoring & Observability

| Package | Latest Version |
|:---|:---|
| **I-Synergy.Framework.Monitoring** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Monitoring?label=) |
| **I-Synergy.Framework.Monitoring.Client** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Monitoring.Client?label=) |
| **I-Synergy.Framework.AspNetCore.Notifications** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.AspNetCore.Notifications?label=) |
| **I-Synergy.Framework.Notifications** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Notifications?label=) |
| **I-Synergy.Framework.Notifications.Blazor** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Notifications.Blazor?label=) |
| **I-Synergy.Framework.Notifications.Client** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Notifications.Client?label=) |
| **I-Synergy.Framework.Notifications.Maui** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Notifications.Maui?label=) |
| **I-Synergy.Framework.OpenTelemetry** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.OpenTelemetry?label=) |
| **I-Synergy.Framework.OpenTelemetry.ApplicationInsights** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.OpenTelemetry.ApplicationInsights?label=) |
| **I-Synergy.Framework.OpenTelemetry.Sentry** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.OpenTelemetry.Sentry?label=) |

### 🎨 UI & Client Frameworks

| Package | Latest Version |
|:---|:---|
| **I-Synergy.Framework.UI** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.UI?label=) |
| **I-Synergy.Framework.UI.Blazor** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.UI.Blazor?label=) |
| **I-Synergy.Framework.UI.Maui** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.UI.Maui?label=) |
| **I-Synergy.Framework.UI.WinUI** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.UI.WinUI?label=) |
| **I-Synergy.Framework.UI.WPF** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.UI.WPF?label=) |

#### 🎨 Theme Color Palette

All UI packages share a common accent color palette (`ThemeColors.Colors`) — 42 colors across 6 hue families (Red → Orange → Yellow → Green → Blue → Violet), each with 7 shades from mid-light to deep.

> **[Open color preview →](theme-color-preview.html)**
>
> Regenerate at any time by running:
> ```
> dotnet test tests/ISynergy.Framework.UI.Tests --filter GenerateColorPreviewHtml
> ```

### 🧮 Specialized Libraries

| Package | Latest Version |
|:---|:---|
| **I-Synergy.Framework.Documents** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Documents?label=) |
| **I-Synergy.Framework.Documents.Syncfusion** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Documents.Syncfusion?label=) |
| **I-Synergy.Framework.Financial** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Financial?label=) |
| **I-Synergy.Framework.Geography** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Geography?label=) |
| **I-Synergy.Framework.Globalization** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Globalization?label=) |
| **I-Synergy.Framework.IO** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.IO?label=) |
| **I-Synergy.Framework.MasterData** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.MasterData?label=) |
| **I-Synergy.Framework.Mathematics** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Mathematics?label=) |
| **I-Synergy.Framework.Physics** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Physics?label=) |
| **I-Synergy.Framework.Printer.Label** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Printer.Label?label=) |
| **I-Synergy.Framework.Printer.Label.Dymo** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Printer.Label.Dymo?label=) |
| **I-Synergy.Framework.Mvvm** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Mvvm?label=) |

---

<details>
<summary><b>⚠️ Deprecated Packages</b> (Click to expand)</summary>

> These packages are no longer maintained and should not be used in new projects.

| Package | Status |
|:---|:---|
| **I-Synergy.Framework.Aspire.Proxy** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Aspire.Proxy?label=Deprecated) |
| **I-Synergy.Framework.Logging.ApplicationInsights** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Logging.ApplicationInsights?label=Deprecated) |
| **I-Synergy.Framework.Logging.AppCenter** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Logging.AppCenter?label=Deprecated) |
| **I-Synergy.Framework.UI.Uno** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.UI.Uno?label=Deprecated) |
| **I-Synergy.Framework.UI.Maui.Blazor** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.UI.Maui.Blazor?label=Deprecated) |
| **I-Synergy.Framework.Update** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Update?label=Deprecated) |
| **I-Synergy.Framework.Update.Maui** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Update.Maui?label=Deprecated) |
| **I-Synergy.Framework.Update.WinUI** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Update.WinUI?label=Deprecated) |
| **I-Synergy.Framework.Update.WPF** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Update.WPF?label=Deprecated) |
| **I-Synergy.Framework.Update.Uno** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.Update.Uno?label=Deprecated) |
| **I-Synergy.Framework.AspNetCore.Blazor** | ![Version](https://img.shields.io/nuget/vpre/I-Synergy.Framework.AspNetCore.Blazor?label=) |

</details>

---

## 🏗️ Architecture Highlights

- **Clean Architecture** - Clear separation of concerns across Domain, Application, Infrastructure, and Presentation layers
- **CQRS Pattern** - Command Query Responsibility Segregation for scalable event-driven applications
- **Event Sourcing** - Domain event store with aggregate replay; pluggable `IEventSerializer` supporting both reflection and AOT-safe source-generated JSON
- **Dependency Injection** - Built-in DI throughout all layers
- **Entity Framework Core** - Data access with EF Core `DbSet<T>` primitives directly on the `DataContext` (no repository abstraction)
- **Domain-Driven Design** - Rich domain models with aggregate roots
- **Vertical Slice Architecture** - Feature-organized application structure
- **Trim-aware** - Trim analysis is enabled for the platform UI packages (`UI.WPF`/`UI.WinUI`/`UI.Maui`) and reflection-heavy APIs are annotated with `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]`, with source generators replacing some reflection-based registration. Native AOT is a direction the code is being annotated toward, not yet a per-package guarantee.

---

## 🌟 Supported Platforms

- ✅ **ASP.NET Core 10 and 11** - Web APIs and backend services
- ✅ **Blazor** - Interactive web components
- ✅ **.NET MAUI** - Cross-platform mobile & desktop (iOS, Android, Windows, macOS)
- ✅ **WPF** - Desktop applications
- ✅ **WinUI** - Modern Windows applications
- ✅ **UWP** - Universal Windows Platform

---

## 📊 Build Status

| Component | Status |
|:---|:---|
| **I-Synergy.Framework** | [![CI](https://github.com/I-Synergy/I-Synergy.Framework/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/I-Synergy/I-Synergy.Framework/actions/workflows/ci.yml) |

---

## 🤝 Contributing

Contributions are welcome! Please refer to the [Developer Guide](https://i-synergy.github.io/I-Synergy.Framework/developers/) for guidelines. The documentation site is built from [`docs/`](docs/index.md).

---

## 🤖 Repository Agents

Work in this repository is delegated to the agent definitions under `.ai/agents/` — one file per agent, for example [`architect.md`](.ai/agents/architect.md); the main conversation plans, reviews and coordinates rather than editing code.

| Agent | Use for |
|---|---|
| `architect` | Feature design, pattern selection, component boundaries, architecture analysis |
| `reviewer` | Code quality, SOLID, CQRS compliance, security review, ISO/IEC 25010 finding attribution |
| `security` | Blast-radius and exposure analysis, threat modelling, OWASP review, dependency and secret audits |
| `tester` | MSTest/Reqnroll test design, BDD scenarios, integration test strategy |
| `designer` | Visual design — colour palettes, typography, branding, design tokens |
| `developer` | .NET/C# code — CQRS handlers, API endpoints, Blazor, EF Core, refactoring, builds |
| `programmer` | Programming and code implementation — writes, edits, builds and tests code |
| `ui-developer` | Blazor/MAUI components, layouts, CSS/styling, UX patterns |
| `ui-tester` | Playwright E2E tests, accessibility checks, visual regression |
| `winui-dev` | WinUI 3 desktop applications — Windows App SDK, XAML, features, conversions, bugs |
| `writer` | XML docs, READMEs, ADRs, technical prose |

## 📝 License

This project is licensed under the MIT License - see the LICENSE file for details.

---

<div align="center">

**Made with ❤️ by I-Synergy**

[Azure DevOps](https://dev.azure.com/i-synergy/I-Synergy.Framework) • [NuGet](https://www.nuget.org/packages?q=i-synergy) • [GitHub](https://github.com/I-Synergy/I-Synergy.Framework)

</div>

<!-- BEGIN standards-status -->
## Standards Compatibility

Engineering artifacts produced by this repository correspond to published standards, and their status
is computed from validator runs rather than asserted. The full view — what is produced, what is
aligned in practice only, and what stays outside a code repository's reach — is in
[`COMPLIANCE.md`](COMPLIANCE.md).

| Compatibility | Meaning | Standards |
|---|---|---|
| **Evidence** | An artifact a certification auditor can sample directly | *(none)* |
| **Aligned** | Engineering practice follows the standard's model; no audit artifact is produced | ISO/IEC/IEEE 29119-3:2021, ISO/IEC 25010:2023 |
| **Organizational** | Certifiable only at organization level; this repository supplies nothing for it | ISO/IEC 27001, ISO/IEC 27701 / ISO/IEC 27017 / ISO/IEC 27018, ISO 9001, ISO/IEC 15504 / ISO/IEC 33001, IEC 62304, ISO/IEC 42001 |

**This is not a certification and it asserts no conformity with any standard.** Certification is
issued by an accredited third-party body after auditing an organizational management system; it
cannot be established by a code repository.

<!-- standards-status: source=.ai/reference/standards.md generated=2026-10-06 revision=a98b3bbf validators=none -->
<!-- END standards-status -->
