# SADC Order Management System

Senior Full Stack Developer Take-Home Assessment — Amrod

## Project Structure

```
SadcOrderManagement/
├── src/
│   ├── SadcOrderManagement.Api/          # ASP.NET Core 8 Web API
│   ├── SadcOrderManagement.Domain/       # Entities, enums, business rules
│   ├── SadcOrderManagement.Infrastructure/ # EF Core, RabbitMQ, FX
│   ├── SadcOrderManagement.Worker/       # Background service (consumer + outbox)
│   └── SadcOrderManagement.Web/          # React + TypeScript frontend
└── tests/
    └── SadcOrderManagement.Tests/        # xUnit unit + integration tests
```

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8)
- [Node.js 18+](https://nodejs.org/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)

## Quick Start (Docker Compose)

```bash
# Start SQL Server, RabbitMQ, API, Worker, and Web
docker-compose up --build

# API:     http://localhost:5000
# Swagger: http://localhost:5000/swagger
# Web:     http://localhost:3000
# RabbitMQ management: http://localhost:15672 (guest/guest)
```

## Local Development (Without Docker)

### 1. Start infrastructure

```bash
# SQL Server
docker run -e ACCEPT_EULA=Y -e SA_PASSWORD=YourStrong@Passw0rd -p 1433:1433 -d mcr.microsoft.com/mssql/server:2022-latest

# RabbitMQ
docker run -p 5672:5672 -p 15672:15672 -d rabbitmq:3.13-management
```

### 2. Run the API

```bash
cd src/SadcOrderManagement.Api
dotnet run
# → http://localhost:5000/swagger
```

The API auto-migrates the database on first run in Development mode.

### 3. Run the Worker

```bash
cd src/SadcOrderManagement.Worker
dotnet run
```

### 4. Run the Frontend

```bash
cd src/SadcOrderManagement.Web
npm install
npm run dev
# → http://localhost:3000
```

## Running Tests

```bash
# All 47 tests
dotnet test tests/SadcOrderManagement.Tests

# With coverage (requires coverlet)
dotnet test tests/SadcOrderManagement.Tests --collect:"XPlat Code Coverage"
```

## EF Core Migrations

```bash
# Create a new migration
dotnet ef migrations add <MigrationName> \
  --project src/SadcOrderManagement.Infrastructure \
  --startup-project src/SadcOrderManagement.Api

# Apply migrations
dotnet ef database update \
  --project src/SadcOrderManagement.Infrastructure \
  --startup-project src/SadcOrderManagement.Api

# Generate SQL script (for production deployments)
dotnet ef migrations script \
  --project src/SadcOrderManagement.Infrastructure \
  --startup-project src/SadcOrderManagement.Api \
  -o migrations.sql
```

## API Endpoints

| Method | Path | Description |
|--------|------|-------------|
| POST | /api/customers | Create customer |
| GET | /api/customers/{id} | Get customer by ID |
| GET | /api/customers?search=&page=&pageSize= | List customers |
| POST | /api/orders | Create order |
| GET | /api/orders/{id} | Get order by ID |
| GET | /api/orders?customerId=&status=&page=&pageSize=&sort= | List orders |
| PUT | /api/orders/{id}/status | Transition order status |
| GET | /api/reports/orders/zar | Orders converted to ZAR |
| GET | /api/reports/customers/top-spenders | Top spenders last 90 days |

Full Swagger UI available at `/swagger` when running.

## Key Design Decisions

- **Clean Architecture** — Domain, Infrastructure, API are separate projects with a dependency rule pointing inward.
- **Outbox Pattern** — Events are written to `OutboxMessages` in the same DB transaction as the order, then published by the Worker. This prevents lost events if the broker is unavailable.
- **Optimistic Concurrency** — `Order.RowVersion` (SQL `rowversion`) protects against concurrent status updates.
- **SADC Validation** — `SadcRegionalValidator` enforces ISO 3166-1 alpha-2 country codes and ISO 4217 currency codes, including CMA relationships (ZAR accepted in NA, LS, SZ).
- **Idempotency** — `Idempotency-Key` header caches responses for 24 hours, preventing duplicate writes on client retries.
- **FX Conversion** — `MockedFxProvider` returns hard-coded rates with 15-minute in-memory caching. Replace with a real provider in production.

## Assumptions & Tradeoffs

1. **Microsoft Entra** is mocked — the `[Authorize]` attribute is commented out to allow Swagger testing without a token. The JWT configuration is in `appsettings.json` for reference.
2. **FX rates** are static mocks. A real implementation would call an external API (e.g., Open Exchange Rates) and cache results in Redis.
3. **InMemory DB** is used only in tests. The app always uses SQL Server.
4. **`rowversion`** concurrency is configured via EF Core's `IsRowVersion()` and exposed as Base64 in API responses.
5. The React frontend has **no styling** per the assessment spec — it demonstrates functionality, not UI design.
