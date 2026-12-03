# OrderManager Monolith

A .NET 8 + Angular 17 monolith application demonstrating tightly coupled modules sharing a single database. This is the **"before"** state for monolith-to-microservices decomposition demos.

## Architecture

The application contains four tightly coupled modules:

| Module | Description |
|--------|-------------|
| **Orders** | Order creation, status tracking, fulfillment |
| **Products** | Product catalog, pricing, categories |
| **Customers** | Customer profiles, addresses, preferences |
| **Inventory** | Stock levels, warehouse locations, reorder |

All modules share a single SQLite database and are deployed as one unit.

## Tech Stack

- **Backend**: .NET 8, C#, Entity Framework Core, SQLite
- **Frontend**: Angular 17, TypeScript
- **API**: RESTful with Swagger/OpenAPI

## Getting Started

### Prerequisites
- .NET 8 SDK
- Node.js 18+
- Angular CLI (`npm install -g @angular/cli`)

### Run the application

```bash
# Restore .NET dependencies
dotnet restore src/OrderManager.Api/OrderManager.Api.csproj

# Install Angular dependencies
cd client-app && npm install && cd ..

# Run the API (serves Angular app too)
dotnet run --project src/OrderManager.Api/OrderManager.Api.csproj
```

The application will be available at `https://localhost:5001`.

## Decomposition Targets

This monolith is designed to be decomposed into microservices that conform to the
[platform-engineering-shared-services](https://github.com/Cognition-Partner-Workshops/platform-engineering-shared-services) standard.

See the companion IaC repo: [app_dotnet-angular-monolith-iac](https://github.com/Cognition-Partner-Workshops/app_dotnet-angular-monolith-iac)

## Feature flags

Declare feature flags in the `FeatureManagement` section of `src/OrderManager.Api/appsettings*.json` (the [Microsoft.FeatureManagement](https://learn.microsoft.com/azure/azure-app-configuration/feature-management-dotnet-reference) format). Flags are meant to be short-lived. The [Feature flag age](.github/workflows/feature-flags.yml) check runs on every PR, on pushes to `main`, and daily. It fails when a flag has been in the codebase for more than 30 days, counted from the commit that last added the flag's name to its settings file. To fix a failure, remove the flag and its dead code path. Run the check locally with `python3 scripts/check-feature-flag-age.py`.

## Releases

Versions, tags, Docker images and GitHub Releases are produced automatically from [Conventional Commits](https://www.conventionalcommits.org/) merged to `main`. See [RELEASING.md](RELEASING.md) for the commit format and release process, and [CHANGELOG.md](CHANGELOG.md) for release history. Images are published to `ghcr.io/codev-workshops/ordermanager-monolith`.

## License

MIT
