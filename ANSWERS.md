# Architecture & Design Answers

## 1. System Architecture

The solution follows Clean Architecture with three core layers:

```
Domain  ←  Infrastructure  ←  API / Worker
```

- **Domain** — Entities (`Customer`, `Order`, `OrderLineItem`, `OutboxMessage`), enums (`OrderStatus`), and pure business rules (`OrderStateMachine`, `SadcRegionalValidator`). No dependencies on frameworks.
- **Infrastructure** — EF Core `AppDbContext`, entity configurations, RabbitMQ publisher, mocked FX provider. Depends on Domain only.
- **API** — ASP.NET Core Web API. Controllers are thin; they delegate validation to Domain and persistence to Infrastructure. Includes idempotency middleware, Swagger, Serilog, and JWT auth.
- **Worker** — Two hosted services: `OrderCreatedConsumer` (RabbitMQ consumer with dead-letter queue) and `OutboxProcessor` (polls DB every 10s to publish missed events).

The Outbox pattern ensures **at-least-once delivery**: the `OrderCreated` event is written to `OutboxMessages` in the same EF Core transaction as the order. If the direct RabbitMQ publish fails, the `OutboxProcessor` retries within 10 seconds.

## 2. Scaling to 50k Orders/Minute Peak Writes

~833 orders/second requires a multi-layer approach:

**Write path:**
- **Horizontal API scaling** behind a load balancer (Azure App Service, AKS). Each instance is stateless.
- **SQL Server write optimisation**: batch inserts with `AddRangeAsync`, disable change tracking on read paths (`AsNoTracking`), cover indexes on hot query patterns.
- **CQRS split**: separate write model (SQL Server via EF Core) from read model (read replicas or a projected read store like Redis or Cosmos DB for order lookups).
- **Outbox relay**: at high volume, replace the polling `OutboxProcessor` with a transactional outbox relay (e.g., Debezium CDC on SQL Server transaction log) to avoid polling latency and DB load.
- **RabbitMQ capacity**: use a quorum queue cluster with multiple nodes. Set `prefetchCount` appropriately on consumers.

**Database:**
- Partition `Orders` table by `CreatedAt` (monthly) — see SQL section.
- Use SQL Server In-Memory OLTP for the `OutboxMessages` table if write latency is critical.
- Read replicas for all `GET` endpoints.

**Backpressure:**
- Set a max queue depth in RabbitMQ. If consumers fall behind, the API returns `503 Service Unavailable` rather than overloading the broker.
- Rate-limit the `POST /api/orders` endpoint per customer using a sliding window counter (Redis `INCR + EXPIRE`).

## 3. Message Reliability

Three layers of reliability:

1. **Outbox Pattern** — Order creation and event insertion share one DB transaction. Even if the process crashes before publishing, the `OutboxProcessor` will pick up and retry.
2. **Durable queues and exchanges** — All RabbitMQ entities are declared with `durable: true` and messages use `DeliveryMode.Persistent` so they survive broker restarts.
3. **Dead-Letter Queue (DLQ)** — After `MaxRetries` (3) failures, messages are routed to `sadc.orders.created.dlq` via a dead-letter exchange. A separate monitoring process can inspect or replay DLQ messages without losing them.
4. **Manual acknowledgement** — The consumer calls `BasicAck` only after successful processing. A nack requeues the message for retry.

For production, add publisher confirms (`ConfirmSelect`) so the API knows the broker received the message, and idempotent consumer logic (check `ProcessedAt` before processing).

## 4. API Versioning Strategy

URL-based versioning is the most explicit and easiest to route at the infrastructure level:

```
/api/v1/customers
/api/v2/customers
```

**Implementation with ASP.NET Core:**
```csharp
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
});
```

**Strategy:**
- V1 is always supported until formally deprecated (minimum 6-month notice).
- Non-breaking changes (new optional fields, new endpoints) ship in V1.
- Breaking changes (field removals, changed semantics) ship in V2.
- Swagger documents each version separately.
- Header-based versioning (`api-version: 2`) is also acceptable and avoids URL pollution.

## 5. Security — Microsoft Entra / JWT

```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));
```

**Key points:**
- All endpoints require `[Authorize]`. The `POST /api/orders` endpoint additionally checks the `orders.write` scope.
- Tokens are validated server-side by the JWT bearer middleware (audience, issuer, signature, expiry).
- Never trust the `CustomerId` in the token payload without verifying it matches the DB record.
- Use **RBAC roles** (e.g., `OrderManager`, `ReadOnly`) to gate status transitions.
- Rotate client secrets via Entra Managed Identities in production (no secrets in config files).
- Enforce HTTPS; use HSTS headers.
- Rate-limit unauthenticated endpoints (`/swagger`, `/health`) behind API Gateway.

**CORS** is open in Development. In production, restrict to known origins.

## 6. Testing Strategy (Test Pyramid)

```
        /  E2E (Playwright)  \        ← few, slow, highest confidence
       /  Integration Tests   \      ← API layer with WebApplicationFactory + InMemory DB
      /    Unit Tests           \    ← Domain logic, validators, state machine
```

**Unit Tests (fast, isolated):**
- `OrderStateMachineTests` — all valid and invalid transitions.
- `SadcRegionalValidatorTests` — all country/currency pairings.
- FX rounding logic (when extracted to a pure function).

**Integration Tests (medium speed):**
- `CustomersControllerTests` and `OrdersControllerTests` use `WebApplicationFactory<Program>` with EF Core InMemory database and a mocked `IMessagePublisher`. Tests cover happy paths, validation errors, status transitions, and idempotency.

**What would be added for production:**
- Consumer tests: spin up RabbitMQ in a Docker container (Testcontainers), publish a message, verify DB state changes.
- Outbox tests: verify `OutboxProcessor` picks up unprocessed messages and publishes them.
- Load tests: k6 scripts for 833 req/s write scenarios.

## 7. Observability

**Structured Logging — Serilog:**
```csharp
Log.Information("Order {OrderId} created for {CustomerId}", order.Id, order.CustomerId);
```
All logs emit JSON in production. Sink to Azure Monitor / Application Insights or ELK.

**Correlation IDs:**
A middleware injects `X-Correlation-Id` (from request header or generated) into `ILogger` scope and response headers so logs can be traced across API → Worker.

**Metrics — OpenTelemetry:**
```csharp
builder.Services.AddOpenTelemetryMetrics(b => b
    .AddAspNetCoreInstrumentation()
    .AddRuntimeInstrumentation()
    .AddMeter("SadcOrders"));
```
Custom metrics: `orders.created.total`, `orders.processing.latency`, `outbox.pending.count`.

**Distributed Tracing:**
OpenTelemetry traces exported to Jaeger / Zipkin / Azure Monitor. Instrument RabbitMQ publish/consume to correlate the full request chain.

**Health Checks:**
```
GET /health        → liveness
GET /health/ready  → readiness (checks DB + RabbitMQ)
```

## 8. Performance Considerations

**Indexes** (see `OrderConfiguration.cs`):
```sql
-- Composite covering index for the most common list query
CREATE INDEX IX_Orders_CustomerId_Status_CreatedAt
ON Orders (CustomerId, Status, CreatedAt DESC)
INCLUDE (CurrencyCode, TotalAmount);
```
This avoids a key lookup for the order list endpoint.

**Caching:**
- FX rates: `IMemoryCache` with 15-minute TTL (already implemented in `MockedFxProvider`).
- Customer lookups: short-lived cache (30s) in Redis for repeated order creation from the same customer.
- Response caching: `ETag` / `Last-Modified` headers on `GET /api/orders/{id}` to allow conditional requests.

**Backpressure:**
- Set `BasicQos(prefetchCount: 1)` on consumers (already done) to prevent a slow consumer from buffering unbounded messages.
- Add a circuit breaker (Polly) on the SQL Server connection in the Worker.

**Query optimisation:**
- All list endpoints use `AsNoTracking()`.
- Pagination uses `OFFSET/FETCH` (EF Core `Skip/Take`) — for very large datasets, use keyset pagination (`WHERE CreatedAt < @lastSeen`) to avoid expensive offset scans.

## 9. Data Retention and POPIA Compliance

South Africa's **Protection of Personal Information Act (POPIA)** applies to all customer PII.

**Retention policy:**
- Customer PII (`Name`, `Email`) — retain for the duration of the business relationship + 5 years (statutory).
- Orders — 7 years for financial records (Companies Act).
- Logs containing PII — 90-day rolling retention with masking.

**Implementation:**
- Add a `DeletedAt` column to `Customers` (soft delete). A nightly job hard-deletes records older than the retention window.
- Anonymise order records instead of deleting (set `CustomerId` to a tombstone GUID, strip email from logs).
- Encrypt PII at rest using SQL Server Transparent Data Encryption (TDE) and column-level encryption for `Email`.
- Audit log: record who accessed PII and when (for data subject access requests).
- Right to erasure: endpoint `DELETE /api/customers/{id}` anonymises the record and cascades to order line items.

## 10. When GraphQL Would Make Sense

GraphQL is a good fit here when:

1. **Multiple client shapes** — A mobile app needs `{id, status}` but a reporting dashboard needs full order with nested line items and customer details. GraphQL lets clients request exactly what they need, avoiding over- or under-fetching.
2. **Complex nested queries** — Fetching an order with its customer details and all line items in one round trip: `query { order(id: "...") { customer { name } lineItems { productSku unitPrice } } }`.
3. **Real-time subscriptions** — `subscription { orderStatusChanged(customerId: "...") { id status } }` for live order tracking in the Web UI.

**Where REST is still better:**
- Simple CRUD operations (`POST /api/orders`) — mutation overhead in GraphQL is not worth it.
- File uploads and binary responses.
- External partner APIs where discoverability and caching semantics of HTTP are important.

**N+1 prevention:** Use DataLoader (Greendonut for .NET) to batch customer lookups when resolving `order.customer` across a list.

**Schema design:**
```graphql
type Order {
  id: ID!
  status: OrderStatus!
  currencyCode: String!
  totalAmount: Float!
  customer: Customer!
  lineItems: [OrderLineItem!]!
}
type Query {
  order(id: ID!): Order
  orders(customerId: ID, status: OrderStatus, page: Int, pageSize: Int): OrdersPage!
}
```

---

# SQL Section

## 1. Pagination Query for Listing Orders

```sql
-- Keyset pagination (efficient for large tables, avoids OFFSET scans)
SELECT o.Id, o.CustomerId, o.Status, o.CreatedAt, o.CurrencyCode, o.TotalAmount
FROM Orders o
WHERE o.CustomerId = @CustomerId
  AND (@StatusFilter IS NULL OR o.Status = @StatusFilter)
  AND o.CreatedAt < @LastCreatedAt          -- keyset: cursor from previous page
ORDER BY o.CreatedAt DESC
OFFSET 0 ROWS FETCH NEXT @PageSize ROWS ONLY;

-- Classic OFFSET pagination (simpler, fine for small datasets)
SELECT o.Id, o.CustomerId, o.Status, o.CreatedAt, o.CurrencyCode, o.TotalAmount
FROM Orders o
WHERE (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
  AND (@Status    IS NULL OR o.Status = @Status)
ORDER BY o.CreatedAt DESC
OFFSET (@Page - 1) * @PageSize ROWS
FETCH NEXT @PageSize ROWS ONLY;
```

## 2. Top Spenders — Last 90 Days

```sql
SELECT
    c.Id           AS CustomerId,
    c.Name,
    c.Email,
    SUM(o.TotalAmount) AS TotalSpend,
    o.CurrencyCode
FROM Customers c
JOIN Orders o ON o.CustomerId = c.Id
WHERE o.CreatedAt >= DATEADD(DAY, -90, GETUTCDATE())
  AND o.Status <> 'Cancelled'
GROUP BY c.Id, c.Name, c.Email, o.CurrencyCode
ORDER BY TotalSpend DESC
OFFSET 0 ROWS FETCH NEXT 10 ROWS ONLY;
```

## 3. Index Strategy

```sql
-- Supports: filter by CustomerId, Status, sort by CreatedAt
-- INCLUDE covers TotalAmount and CurrencyCode to avoid key lookups
CREATE NONCLUSTERED INDEX IX_Orders_Customer_Status_Created
ON Orders (CustomerId ASC, Status ASC, CreatedAt DESC)
INCLUDE (CurrencyCode, TotalAmount);

-- Supports: filter by Status only (e.g., admin views of all Pending orders)
CREATE NONCLUSTERED INDEX IX_Orders_Status_Created
ON Orders (Status ASC, CreatedAt DESC);

-- Outbox: polling unprocessed messages
CREATE NONCLUSTERED INDEX IX_OutboxMessages_Unprocessed
ON OutboxMessages (ProcessedAt ASC, RetryCount ASC)
WHERE ProcessedAt IS NULL;
```

## 4. Execution Plan Analysis — Removing Key Lookups

A **key lookup** (RID or bookmark lookup) occurs when an index seek finds the row locator but still needs to fetch columns not in the index from the clustered index.

**Diagnosis:** Run `SET STATISTICS IO ON` or view the execution plan — look for a "Key Lookup" operator with high estimated cost.

**Fix:** Add the needed columns to the `INCLUDE` clause of the nonclustered index:
```sql
-- Before: key lookup fetching CurrencyCode and TotalAmount
CREATE INDEX IX_Orders_Customer ON Orders (CustomerId);

-- After: covering index eliminates lookup
CREATE INDEX IX_Orders_Customer ON Orders (CustomerId, CreatedAt DESC)
INCLUDE (Status, CurrencyCode, TotalAmount);
```

## 5. Optimistic Concurrency Using rowversion

The `Order` table has a `RowVersion` column of type `rowversion` (8-byte binary, auto-incremented on every update).

```sql
-- EF Core configuration
builder.Property(o => o.RowVersion).IsRowVersion().IsConcurrencyToken();

-- Manual SQL update with optimistic check
UPDATE Orders
SET Status = @NewStatus
WHERE Id = @OrderId
  AND RowVersion = @ClientRowVersion;   -- fails silently if version mismatch

IF @@ROWCOUNT = 0
    THROW 50409, 'Conflict: order was modified by another request.', 1;
```

The API returns `RowVersion` as Base64 in responses. Clients include it in status update requests; EF Core automatically adds the `WHERE RowVersion = @current` clause and throws `DbUpdateConcurrencyException` on mismatch.

## 6. Deadlock Scenario and Mitigation

**Scenario:** Two concurrent requests both try to update the same order's status AND insert an outbox message.

- Transaction A: `UPDATE Orders WHERE Id=X` (acquires X-lock on row X), then `INSERT OutboxMessages`.
- Transaction B: `INSERT OutboxMessages`, then `UPDATE Orders WHERE Id=X` (waits for A's X-lock).
- A waits for B's lock on the outbox sequence page → deadlock.

**Mitigations:**
1. **Consistent lock ordering** — Always update `Orders` before inserting `OutboxMessages` (already the case in the controller). Deadlocks only occur when lock order is inconsistent across transactions.
2. **`READ_COMMITTED_SNAPSHOT`** — Enable RCSI at the database level so readers don't block writers: `ALTER DATABASE SadcOrders SET READ_COMMITTED_SNAPSHOT ON`. This eliminates most read/write deadlocks.
3. **Retry logic** — Catch `SqlException` with error number `1205` (deadlock victim) and retry the transaction up to 3 times with exponential backoff.
4. **Short transactions** — Keep the transaction as short as possible (no network calls inside).

## 7. Window Function — Running Totals Per Customer

```sql
SELECT
    o.CustomerId,
    c.Name,
    o.CreatedAt,
    o.TotalAmount,
    SUM(o.TotalAmount) OVER (
        PARTITION BY o.CustomerId
        ORDER BY o.CreatedAt ASC
        ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW
    ) AS RunningTotal
FROM Orders o
JOIN Customers c ON c.Id = o.CustomerId
WHERE o.Status <> 'Cancelled'
ORDER BY o.CustomerId, o.CreatedAt;
```

`PARTITION BY CustomerId` resets the running total per customer. `ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW` is the standard frame for a running sum.

## 8. Partitioning Strategy

For a high-volume orders table, use **range partitioning by `CreatedAt`** (monthly):

```sql
-- Partition function: monthly buckets
CREATE PARTITION FUNCTION pf_OrdersByMonth (DATETIME2)
AS RANGE RIGHT FOR VALUES (
    '2024-01-01', '2024-02-01', '2024-03-01', /* ... */
    '2025-01-01', '2025-02-01'
);

-- Partition scheme: map all partitions to PRIMARY (or separate filegroups)
CREATE PARTITION SCHEME ps_OrdersByMonth
AS PARTITION pf_OrdersByMonth ALL TO ([PRIMARY]);

-- Partitioned table
CREATE TABLE Orders (
    Id           UNIQUEIDENTIFIER NOT NULL,
    CustomerId   UNIQUEIDENTIFIER NOT NULL,
    Status       NVARCHAR(20) NOT NULL,
    CreatedAt    DATETIME2 NOT NULL,
    CurrencyCode NCHAR(3) NOT NULL,
    TotalAmount  DECIMAL(18,4) NOT NULL,
    RowVersion   ROWVERSION NOT NULL,
    CONSTRAINT PK_Orders PRIMARY KEY (Id, CreatedAt)  -- partition key must be in PK
) ON ps_OrdersByMonth(CreatedAt);
```

**Benefits:** Partition elimination means queries with a `CreatedAt` range only scan relevant partitions. Old partitions can be archived by switching them out to a separate filegroup or table with zero downtime.

## 9. Outbox Pattern Database Design

```sql
CREATE TABLE OutboxMessages (
    Id          UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    EventType   NVARCHAR(100) NOT NULL,
    Payload     NVARCHAR(MAX) NOT NULL,       -- JSON payload
    CreatedAt   DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    ProcessedAt DATETIME2 NULL,              -- NULL = not yet published
    RetryCount  INT NOT NULL DEFAULT 0,
    Error       NVARCHAR(2000) NULL
);

-- Efficient polling: only unprocessed messages, ordered by creation
CREATE INDEX IX_OutboxMessages_Unprocessed
ON OutboxMessages (ProcessedAt, CreatedAt)
WHERE ProcessedAt IS NULL;
```

**Flow:**
1. API: `INSERT INTO Orders ...` + `INSERT INTO OutboxMessages ...` in one transaction.
2. Worker polls `WHERE ProcessedAt IS NULL ORDER BY CreatedAt TAKE 50`.
3. For each message: publish to RabbitMQ, then `UPDATE SET ProcessedAt = NOW()`.
4. On failure: `UPDATE SET RetryCount += 1, Error = @err`.
5. After `MaxRetries`: mark with a specific error, alert on-call.

## 10. Stored Procedure — Transaction Report

```sql
CREATE OR ALTER PROCEDURE sp_OrderTransactionReport
    @StartDate  DATETIME2,
    @EndDate    DATETIME2,
    @CountryCode NCHAR(2) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        c.CountryCode,
        o.CurrencyCode,
        o.Status,
        COUNT(*)                        AS OrderCount,
        SUM(o.TotalAmount)              AS TotalAmount,
        AVG(o.TotalAmount)              AS AverageOrderValue,
        MIN(o.TotalAmount)              AS MinOrderValue,
        MAX(o.TotalAmount)              AS MaxOrderValue,
        SUM(SUM(o.TotalAmount)) OVER (
            PARTITION BY c.CountryCode
            ORDER BY o.Status
        )                               AS CountryRunningTotal
    FROM Orders o
    JOIN Customers c ON c.Id = o.CustomerId
    WHERE o.CreatedAt BETWEEN @StartDate AND @EndDate
      AND (@CountryCode IS NULL OR c.CountryCode = @CountryCode)
    GROUP BY
        c.CountryCode,
        o.CurrencyCode,
        o.Status
    ORDER BY
        c.CountryCode,
        o.CurrencyCode,
        o.Status;
END;
GO

-- Usage
EXEC sp_OrderTransactionReport
    @StartDate  = '2024-01-01',
    @EndDate    = '2024-12-31',
    @CountryCode = 'ZA';
```
