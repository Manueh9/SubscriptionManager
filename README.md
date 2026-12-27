# 📦 Subscription Manager

🇬🇧 **English** | [🇪🇸 Español](./README.es.md)

> Local-first subscription management application to track recurring payments, manage subscriptions, monitor price changes and visualize monthly and yearly expenses. Runs entirely on your own machine — no cloud infrastructure required.

[Application Features](docs/Features/Features.en.md) details the app's current capabilities in plain language.

---

## 🛠 Tech Stack

| Layer | Technology |
|---|---|
| Backend / API | ASP.NET Core Web API (.NET 10), C# |
| Persistence | Entity Framework Core + SQLite |
| Frontend | React, TypeScript, Vite, CSS Modules, GSAP |
| Testing | xUnit |

## 🚦 Project Status

**Current version: `0.2.0`** — see the [Changelog](CHANGELOG.md) for exactly what that includes. `1.0.0` is reserved for a more polished release; this is already the first end-to-end usable MVP.

- ✅ **Backend API** — recurring-expense CRUD (`RecurringExpense`, with manual charges and settings), with every calculated field from the calendar engine, the embedded service catalog, the bank-statement importer, ICS calendar export, backup, Wallos import, and demo mode. See the [API Reference](docs/Api/Api.en.md) for the full endpoint list.
- ✅ **Frontend** — the prototype's 7 screens (Welcome, Import, Your Snapshot, Summary, Detail, Forecast, New/Edit Expense) plus the settings menu. A person can now use the whole app without touching the API directly.
- Want to understand it all, step by step? Start with the [Reading Guide](docs/GuiaDeLectura.es.md) (Spanish only).

## ▶️ Getting Started

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

**Run the API** (from `backend/src/SubscriptionManager.API`):
```
dotnet run
```
The console prints the URL it's listening on (e.g. `http://localhost:5166`).

**Run the automated tests** (from `backend/tests/SubscriptionManager.API.Tests`):
```
dotnet test
```
See the [Testing Guide](docs/Testing/Testing.en.md) for how to exercise the endpoints manually.

## 📚 Documentation

| Doc | 🇬🇧 English | 🇪🇸 Español |
|---|---|---|
| **Reading Guide (start here)** | — | [Español](docs/GuiaDeLectura.es.md) |
| Application Features | [English](docs/Features/Features.en.md) | [Español](docs/Features/Features.es.md) |
| Concepts & How It Works | [English](docs/Concepts/Concepts.en.md) | [Español](docs/Concepts/Concepts.es.md) |
| Code Guide (line-by-line) | — | [Español](docs/CodeGuide/CodeGuide.es.md) |
| V1 Specification | — | [Español](docs/Specification/SpecificationV1.es.md) |
| V1 Features (Summary) | [English](docs/Features/FeaturesV1.en.md) | [Español](docs/Features/FeaturesV1.es.md) |
| Changelog | [English](CHANGELOG.md) | [Español](CHANGELOG.es.md) |
| Project Scope | [English](docs/ProjectScope/ProjectScope.en.md) | [Español](docs/ProjectScope/ProjectScope.es.md) |
| Roadmap | [English](docs/Roadmap/Roadmap.en.md) | [Español](docs/Roadmap/Roadmap.es.md) |
| Architecture & Request Lifecycle | [English](docs/Architecture/Architecture.en.md) | [Español](docs/Architecture/Architecture.es.md) |
| Database | [English](docs/Database/Database.en.md) | [Español](docs/Database/Database.es.md) |
| API Reference | [English](docs/Api/Api.en.md) | [Español](docs/Api/Api.es.md) |
| Testing Guide | [English](docs/Testing/Testing.en.md) | [Español](docs/Testing/Testing.es.md) |
| Design — Dashboard | — | [Español](docs/Design/Dashboard.es.md) |

## 📜 License

Subscription Manager is free software: you can use, study, modify and redistribute it under the terms of the GNU Affero General Public License v3.0 or later (AGPL-3.0-or-later). See the [LICENSE](LICENSE) file.

If you modify the application and make it available to others over a network, the AGPL requires you to make the source code of your version available to them.

Contributions require accepting the [Contributor License Agreement](CLA.md). See [CONTRIBUTING.md](CONTRIBUTING.md).

If you need to use Subscription Manager under terms other than the AGPL, write to manuel.garcia.rodriguez.010@gmail.com.

Copyright (C) 2026 Manuel Garcia Rodriguez
