# Modular Monolith

A **modular monolith** reference application built with **ASP.NET Core (.NET 10)**, **Clean Architecture**, **CQRS with MediatR**, and **EF Core / SQL Server**, plus an **Angular 20** front end.

The system covers three business modules (**Identity**, **Inventory**, and **Sales**) that are deployed as a single process but kept strictly isolated by project boundaries, database schemas, and explicit contracts. This makes it straightforward to extract any module into its own service later.

---

## Table of Contents

- [Features](#features)
- [Architecture](#architecture)
- [Project Structure](#project-structure)
- [Modules](#modules)
- [Cross-Cutting Concerns](#cross-cutting-concerns)
- [Getting Started](#getting-started)
- [Database & Migrations](#database--migrations)
- [Running the Front End](#running-the-front-end)
- [Testing](#testing)
- [API Reference](#api-reference)
- [Authentication & Authorization](#authentication--authorization)
- [Roadmap](#roadmap)

---

## Features

- **Modular monolith**: one deployable host, independently structured modules
- **Clean Architecture per module**: `Domain → Application → Infrastructure → Api`
- **CQRS** with MediatR commands, queries, and pipeline behaviors (logging and validation)
- **Rich domain model**: aggregates, factory methods, invariants, domain events, value objects
- **Result pattern** (`Result`, `Result<T>`, `Error`) for expected failures instead of exceptions
- **Schema-per-module** persistence on a single SQL Server database
- **Optimistic concurrency** (`rowversion`) and DB-enforced unique constraints
- **JWT authentication** with rotating **refresh tokens in HttpOnly cookies**
- **Permission-based authorization** (`[HasPermission(...)]`) backed by roles stored in the database
- **Auditing & soft delete** via EF Core interceptors and entity behaviors
- **Global exception handling** middleware
- **Angular 20 SPA** with SSR support, Bootstrap 5, and a layered auth core (domain / application / infrastructure)

---

## Architecture

```mermaid
flowchart LR
    SPA[Angular SPA<br/>localhost:4200] -->|HTTPS + JWT| Host

    subgraph Host[WebHost: ASP.NET Core]
        direction TB
        MW[Exception Middleware · CORS · AuthN · AuthZ]
        subgraph Identity
            IA[Api] --> IApp[Application] --> ID[Domain]
            IInf[Infrastructure] --> IApp
        end
        subgraph Inventory
            InvA[Api] --> InvApp[Application] --> InvD[Domain]
            InvInf[Infrastructure] --> InvApp
        end
        subgraph Sales
            SA[Api] --> SApp[Application] --> SD[Domain]
            SInf[Infrastructure] --> SApp
        end
        SInf -. "GetProductInfoQuery<br/>(in-process contract)" .-> InvApp
    end

    IInf --> DB[(SQL Server<br/>schemas: identity · inventory · sales)]
    InvInf --> DB
    SInf --> DB
```

### Key principles

| Principle | How it is applied |
|---|---|
| **Module isolation** | Each module owns its `DbContext`, schema, and migration history table (`<schema>.__EFMigrationsHistory`). Modules never reference each other's projects. |
| **Explicit contracts** | Cross-module calls go through public contracts in `BuildingBlocks.Application.Contracts`. For example, Sales calls `GetProductInfoQuery` through an `InventoryGateway`, and Inventory handles it. |
| **Dependency rule** | Domain depends only on `SharedKernel`. Application depends on Domain plus `BuildingBlocks`. Infrastructure and Api depend inward. |
| **Composition root** | `WebHost` registers every module (`AddIdentityModule`, `AddInventoryModules`, `AddSalesModules`) and loads its controllers as application parts. |

---

## Project Structure

```
src/
├── WebHost/                      # Composition root: Program.cs, auth, CORS, pipeline
├── BuildingBlocks/
│   ├── SharedKernel/             # Result/Error, AggregateRoot, DomainEvent, BaseEntity,
│   │                             # Guard, exceptions, permission constants
│   └── BuildingBlocks.Application/
│       ├── CQRS/                 # ICommand, IQuery, handlers, IUnitOfWork
│       ├── Behaviors/            # LoggingBehavior, ValidationBehavior (MediatR)
│       ├── Contracts/            # Cross-module queries (GetProductInfoQuery)
│       ├── Interceptors/         # AuditableEntityInterceptor
│       ├── Middlewares/          # GlobalExceptionHandlerMiddleware
│       ├── Persistence/          # BaseUnitOfWork, BaseRepository
│       ├── Pagination/           # PagedList, PagedRequest
│       ├── Security/             # HasPermissionAttribute, IPermissionService
│       └── Integration/          # IEventBus, IntegrationEvent (groundwork)
├── Modules/
│   ├── Identity/   { Api, Application, Domain, Infrastructure }
│   ├── Inventory/  { Api, Application, Domain, Infrastructure }
│   └── Sales/      { Api, Application, Domain, Infrastructure }
├── tests/
│   ├── BuildingBlocks.UnitTests/ # xUnit
│   └── Inventory.UnitTests/      # xUnit + NSubstitute
├── FrontEnd/                     # Angular 20 SPA
└── ModularCleanArchDemo.sln
```

---

## Modules

### Identity
Users, roles, permissions, and authentication.
- **Entities:** `User`, `Role`, `RolePermission`, `UserRole`, `RefreshToken`; value object `Email`
- Login, registration, refresh-token rotation and revocation, forgot/reset password (hashed, time-limited reset tokens with request throttling)
- Passwords hashed with **BCrypt**
- Role and permission management, user role assignment, profile updates, password change
- Seeds the `Admin` and `User` roles, grants **all permissions** to `Admin`, and creates a default admin user on startup

### Inventory
Product catalog, warehouses, and stock levels.
- **Entities:** `Product`, `Warehouse`, `StockItem` (`StockStatus`)
- Product CRUD with activate/deactivate (soft delete), lookup by id or SKU
- **Unique SKU** enforced by the database (`IX_Products_Sku_Unique`). Duplicates return `Error.Duplicate` (HTTP 400).
- **Optimistic concurrency** on `Product` via `RowVersion` (`rowversion`)
- Stock add/reduce, per-warehouse and total quantity, low-stock thresholds
- Exposes `GetProductInfoQuery` to other modules

### Sales
Orders.
- **Entities:** `Order`, `OrderItem`, `OrderStatus`
- Create orders, update quantities, mark as paid, confirm, delete
- Resolves product data from Inventory through `InventoryGateway` (in-process MediatR contract, no project reference)

---

## Cross-Cutting Concerns

| Concern | Implementation |
|---|---|
| Validation | FluentValidation validators run by `ValidationBehavior<,>` |
| Logging | `LoggingBehavior<,>` around every MediatR request |
| Error handling | `GlobalExceptionHandlerMiddleware` maps `ValidationException` → 400 (with per-field `errors`), `NotFoundException` → 404, `DomainException` → 400, and anything else → 500 with a generic message (details are logged, never returned) |
| Expected failures | `Result` / `Result<T>` with typed `Error` codes (`NotFound`, `Validation`, `Conflict`, `Duplicate`) |
| Auditing | `AuditableEntityInterceptor` + `IAuditableEntity`, using `ICurrentUserService` |
| Soft delete | `ISoftDeletable` / `BaseEntity.IsDeleted` |
| Domain events | `AggregateRoot` collects `IDomainEvent`s |
| Pagination | `PagedRequest` → `PagedList<T>` |
| JSON | Enums serialized as strings; unmapped members rejected |

---

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server (LocalDB, Express, Developer, or a Docker container)
- [Node.js 20+](https://nodejs.org/) and npm (for the front end)
- EF Core CLI: `dotnet tool install --global dotnet-ef`

### 1. Clone

```bash
git clone https://github.com/ahmedyousef0412/Modular-Monolith.git
cd Modular-Monolith/src
```

### 2. Configure

`WebHost/appsettings.json` ships with an **empty JWT key**. Set one with user secrets (at least 32 characters) instead of committing it:

```bash
cd WebHost
dotnet user-secrets set "JwtSettings:Key" "<a-long-random-secret-of-at-least-32-chars>"
```

Adjust the connection string if you are not using a default local SQL Server instance:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=ModularMonolithDb;User Id=sa;Password=<pwd>;TrustServerCertificate=true"
```

Other settings (`appsettings.json`):

| Key | Default | Purpose |
|---|---|---|
| `JwtSettings:Issuer` / `Audience` | `https://localhost:7050` / `ModularMonolith.Server` | Token validation |
| `JwtSettings:DurationInMinutes` | `30` | Access token lifetime |
| `JwtSettings:RefreshTokenExpirationInDays` | `14` | Refresh token lifetime |
| `CORS:SpaOrigins` | `["http://localhost:4200"]` | Allowed SPA origins |

### 3. Create the database

See [Database & Migrations](#database--migrations).

### 4. Run the API

```bash
cd src
dotnet run --project WebHost --launch-profile https
```

- API: `https://localhost:7050` (HTTP: `http://localhost:5225`)
- OpenAPI document (Development): `https://localhost:7050/openapi/v1.json`
- Sample requests: `WebHost/WebHost.http`

On first start the seeder creates the roles and a default admin account:

| Email | Password |
|---|---|
| `admin@modularmonolith.com` | `Admin123` |

> ⚠️ These credentials are for **local development only**. Change or remove them before deploying anywhere.

---

## Database & Migrations

All modules share one database (`ModularMonolithDb`) but each uses **its own schema and migration history**. Apply migrations for every module, from `src/`:

```bash
dotnet ef database update -c IdentityDbContext  -p Modules/Identity/Identity.Infrastructure   -s WebHost
dotnet ef database update -c InventoryDbContext -p Modules/Inventory/Inventory.Infrastructure -s WebHost
dotnet ef database update -c SalesDbContext     -p Modules/Sales/Sales.Infrastructure         -s WebHost
```

Add a new migration to a module:

```bash
dotnet ef migrations add <Name> -c InventoryDbContext -p Modules/Inventory/Inventory.Infrastructure -s WebHost
```

---

## Running the Front End

```bash
cd src/FrontEnd
npm install
npm start          # ng serve → http://localhost:4200
```

The API base URL is set in `src/environments/environment.ts` (`apiUrl: 'https://localhost:7050'`). Trust the ASP.NET Core dev certificate (`dotnet dev-certs https --trust`) so the browser accepts the API and its refresh-token cookie.

**Front-end layout**

```
src/app/
├── core/
│   ├── auth/
│   │   ├── domain/           # models
│   │   ├── application/      # AuthFacade, commands, signal-based state
│   │   ├── infrastructure/   # AuthApi (HTTP), TokenStorage
│   │   └── auth.config.ts    # AUTH_ROUTES injection token
│   ├── config/               # providers
│   └── utils/
├── features/auth/            # login, register, forget-password, reset-password
└── shared/                   # header, UI components, admin/auth layouts
```

Other scripts: `npm run build`, `npm test` (Karma/Jasmine), `npm run serve:ssr:FrontEnd`.

---

## Testing

```bash
cd src
dotnet test
```

`tests/BuildingBlocks.UnitTests` (xUnit) covers how `GlobalExceptionHandlerMiddleware` maps each exception type to a status code and response body.

`tests/Inventory.UnitTests` (xUnit + NSubstitute) covers:
- `Product` domain invariants
- `Result` / `Error` behavior
- `CreateProductCommandHandler` (success, duplicate SKU mapping, exception propagation)
- `ProductsController.Create` HTTP results
- EF Core model configuration (row version concurrency token, unique SKU index)

---

## API Reference

All endpoints except `auth` and `/api/permissions` require a **Bearer token**. Most also require a specific permission.

### Identity: `/api/identity`

| Method | Route | Permission |
|---|---|---|
| POST | `/auth/login` · `/auth/register` · `/auth/refresh-token` · `/auth/revoke` | none |
| POST | `/auth/forgot-password` · `/auth/reset-password` | none |
| PUT | `/profile/info` · `/profile/change-password` | authenticated |
| GET | `/users` · `/users/{id}` | `Users.View` |
| POST / DELETE | `/users/assign-role` · `/users/{userId}/roles/{roleId}` | `Users.ManageRoles` |
| GET | `/roles` · `/roles/{id}` | `Roles.View` |
| POST | `/roles` | `Roles.Create` |
| PUT | `/roles/{id}` · `/roles/{id}/permissions` | `Roles.Edit` |
| DELETE | `/roles/{id}` | `Roles.Delete` |
| GET | `/api/permissions` | none (no `[Authorize]`) |

### Inventory: `/api/inventory`

| Method | Route | Permission |
|---|---|---|
| GET | `/products` · `/products/{id}` · `/products/{sku}` | `Products.View` |
| POST | `/products` | `Products.Create` |
| PUT / PATCH | `/products/{id}` · `/products/{id}/activate` · `/products/{id}/deactivate` | `Products.Edit` |
| GET | `/warehouses` · `/warehouses/{id}` | `Warehouse.View` |
| POST | `/warehouses` | `Warehouse.Create` |
| PUT / PATCH | `/warehouses/{id}` · `/warehouses/{id}/activate` · `/warehouses/{id}/deactivate` | `Warehouse.Edit` |
| GET / POST | `/stocks/product/{productId}` · `/stocks/multiple` · `/stocks/{productId}/warehouse/{warehouseId}` · `/stocks/{productId}/total-quantity` | `Inventory.View` |
| POST | `/stocks` | `Inventory.Create` |
| POST / PUT | `/stocks/reduce` · `/stocks/thresholds` | `Inventory.Edit` |

### Sales: `/api/sales/orders`

| Method | Route | Permission |
|---|---|---|
| GET | `/` · `/{id}` · `/customer/{customerId}` | `Sales.View` |
| POST | `/` | `Sales.Create` |
| PUT / POST | `/update-order-quantity/{orderId}` · `/{orderId}/mark-as-paid` · `/{orderId}/confirm` | `Sales.Edit` |
| DELETE | `/{orderId}` | `Sales.Delete` |

Permission names are prefixed with `Permissions.` (for example `Permissions.Products.View`) and are defined in `SharedKernel/Constants/PermissionsHelper.cs`.

---

## Authentication & Authorization

1. **Login** returns a short-lived **JWT access token** in the response body and sets a **refresh token** as an `HttpOnly`, `Secure`, `SameSite=None` cookie.
2. The SPA sends the access token as `Authorization: Bearer <token>`.
3. **Refresh** (`/auth/refresh-token`) rotates the refresh token. **Revoke** invalidates it. Changing the password revokes all of a user's refresh tokens.
4. Each permission is a named policy. `[HasPermission(X)]` maps to `[Authorize(Policy = X)]`, and `PermissionAuthorizationHandler` checks the user's role permissions through `IPermissionService` against the Identity database.
5. Adding a constant to `PermissionsHelper` automatically grants it to the `Admin` role on the next startup.

---

## Roadmap

- [ ] Require authorization on `GET /api/permissions`
- [ ] Email delivery for password reset (token generation is in place)
- [ ] Integration event bus between modules (`IEventBus` abstraction exists)
- [ ] Handle `DbUpdateConcurrencyException` on update endpoints (HTTP 409)
- [ ] Register MediatR pipeline behaviors in the Inventory and Sales modules
- [ ] Unit tests for Identity and Sales, plus integration tests
- [ ] CI pipeline (GitHub Actions) and Docker Compose for API + SQL Server
- [ ] Front-end feature pages for Inventory and Sales
