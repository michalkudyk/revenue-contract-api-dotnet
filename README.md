# Revenue & Contract Management API (.NET 9)

[![.NET CI](https://github.com/michalkudyk/revenue-contract-api-dotnet/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/michalkudyk/revenue-contract-api-dotnet/actions/workflows/ci.yml)

A layered REST API built with **ASP.NET Core (.NET 9)**, **Entity Framework Core**, and **SQL Server** for managing software clients, license contracts, installment payments, and multi-currency revenue reporting.

Originally developed as a final project for the *Database Applications (APBD)* course at **PJATK** and refactored for portfolio presentation with PBKDF2 password hashing, environment-based configuration, Docker Compose, and GitHub Actions CI.

---

## Features

- **Client Management (TPH Inheritance & Soft Delete)** — Supports both `IndividualClient` (unique PESEL, soft-deletable) and `CompanyClient` (unique KRS, non-deletable) stored in a single table using EF Core Table-Per-Hierarchy (TPH) discriminator mapping.
- **Contract Pricing & Discounts** — Calculates contract pricing automatically from base software price, optional extended support (0–3 years at 1,000 PLN/year), the highest active promotional discount, and a 5% returning-client loyalty discount. Prevents overlapping active contracts for the same client and software.
- **Transactional Installment Payments** — Accepts partial payments within a 3–30 day window inside a database transaction, prevents overpayments, automatically marks contracts as signed once paid in full, and refunds incomplete payments if a payment is attempted past the contract deadline.
- **Revenue Reporting & NBP Currency Conversion** — Computes current (signed) and expected (signed + active unsigned) revenue across the company or per software product, with live currency conversion via the **National Bank of Poland (NBP) Web API** (`api.nbp.pl`, Table A) cached in memory (`IMemoryCache`) for 10 minutes per currency code (case-insensitive; errors are not cached).
- **JWT Authentication & Role-Based Authorization** — Issues HS256 JWT Bearer tokens with `Admin` and `User` roles, backed by ASP.NET Core `PasswordHasher<User>` (PBKDF2 with salt).
- **Centralized Exception Handling & Swagger** — Maps domain exceptions (`ArgumentException`, `NotFoundException`, `ConflictException`, `UnauthorizedAccessException`) to consistent JSON HTTP responses (`400`, `404`, `409`, `401`, `500`) and includes Swagger UI with request payload examples.

---

## Tech Stack

- **Runtime & Framework:** C# / .NET 9, ASP.NET Core Web API
- **Data Access:** Entity Framework Core 9, Microsoft SQL Server 2022
- **Authentication:** JWT Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`), `PasswordHasher<User>`
- **Documentation:** Swagger / OpenAPI (`Swashbuckle.AspNetCore`, `Swashbuckle.AspNetCore.Filters`)
- **Testing:** xUnit (`income_verifier_xUnit_tests`) with in-memory fake repositories and HTTP integration tests (`WebApplicationFactory<Program>`)
- **DevOps:** Docker, Docker Compose, GitHub Actions CI

---

## Architecture

The solution follows a clean **layered architecture** separating HTTP concerns, business rules, and data persistence:

```text
revenue-contract-api-dotnet/
├── income_verifier/                 # Main ASP.NET Core Web API project
│   ├── Controllers/                 # HTTP endpoints, routing, and [Authorize] policies
│   ├── Services/                    # Business logic (pricing, payments, revenue, NBP API)
│   ├── Repositories/                # EF Core data access & transaction management
│   ├── Data/                        # AppDbContext, Fluent API config, seed data
│   ├── Migrations/                  # EF Core SQL Server migrations
│   ├── Models/                      # Domain entities (Client TPH hierarchy, Contract, Payment, etc.)
│   ├── DTOs/ & Mappers/             # Request/response contracts and manual mappers
│   ├── Examples/                    # Swashbuckle request examples for Swagger UI
│   └── Middlewares/                 # GlobalExceptionHandler & custom domain exceptions
├── income_verifier_xUnit_tests/     # xUnit unit test project
│   ├── Fakes/                       # In-memory fake repositories & deterministic NBP test double
│   └── Tests/                       # Service & AuthController unit tests
├── Dockerfile                       # Multi-stage .NET 9 build & runtime image
├── docker-compose.yml               # API + SQL Server 2022 local stack
└── .github/workflows/ci.yml         # Automated restore, build, and xUnit test pipeline
```

---

## API Endpoints

All endpoints except `/api/auth/*` require a valid `Authorization: Bearer <token>` header.

### Authentication
| Method | Endpoint | Access | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/auth/register` | Public | Register a new user (`User` or `Admin`) |
| `POST` | `/api/auth/login` | Public | Authenticate and obtain a JWT token |

### Clients
| Method | Endpoint | Access | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/clients` | User, Admin | List all active clients |
| `GET` | `/api/clients/{id}` | User, Admin | Get client details by ID |
| `POST` | `/api/clients/individual` | Admin | Create an individual client |
| `POST` | `/api/clients/company` | Admin | Create a company client |
| `PUT` | `/api/clients/individual/{id}` | Admin | Partially update an individual client |
| `PUT` | `/api/clients/company/{id}` | Admin | Partially update a company client |
| `DELETE` | `/api/clients/{id}` | Admin | Soft-delete an individual client |

### Contracts
| Method | Endpoint | Access | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/contracts/{id}` | User, Admin | Get contract by ID |
| `GET` | `/api/clients/{clientId}/contracts` | User, Admin | Get all contracts for a client |
| `POST` | `/api/contracts` | User, Admin | Create a contract with automatic pricing & discounts |
| `DELETE` | `/api/contracts/{id}` | User, Admin | Soft-delete a contract |

### Payments
| Method | Endpoint | Access | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/payments/by-contract/{contractId}` | User, Admin | List payments for a contract |
| `GET` | `/api/payments/total-paid/{contractId}` | User, Admin | Get total amount paid for a contract |
| `GET` | `/api/payments/is-fully-paid/{contractId}` | User, Admin | Check whether a contract is fully paid |
| `POST` | `/api/payments` | User, Admin | Record a payment (auto-signs when fully paid) |

### Revenues
| Method | Endpoint | Access | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/revenues/current?productId=` | User, Admin | Current revenue in PLN (optional product filter) |
| `GET` | `/api/revenues/expected?productId=` | User, Admin | Expected revenue in PLN (optional product filter) |
| `GET` | `/api/revenues/current-in-currency?currencyCode=&productId=` | User, Admin | Current revenue converted via NBP API (e.g. `EUR`, `USD`) |
| `GET` | `/api/revenues/expected-in-currency?currencyCode=&productId=` | User, Admin | Expected revenue converted via NBP API (e.g. `EUR`, `USD`) |

### Software & Discounts
| Method | Endpoint | Access | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/software` | User, Admin | List all software products |
| `GET` | `/api/software/{id}` | User, Admin | Get software product by ID |
| `GET` | `/api/discounts/active` | User, Admin | List currently active discounts |
| `GET` | `/api/discounts/{id}` | User, Admin | Get discount by ID |

---

## Getting Started

### Option 1: Docker Compose (Recommended)

1. Copy the environment template and set your own secrets (JWT key must be at least 32 characters; SQL Server requires a strong password with uppercase, lowercase, digits, and a symbol):
   ```bash
   cp .env.example .env
   ```
2. Start SQL Server and the API:
   ```bash
   docker compose up --build -d
   ```
3. Apply EF Core migrations to initialize the schema and seed data:
   ```bash
   dotnet ef database update --project income_verifier
   ```
4. Open Swagger UI at [http://localhost:5000/swagger](http://localhost:5000/swagger).

### Option 2: Run Locally with .NET 9 SDK

1. Start SQL Server (e.g. via Docker):
   ```bash
   cp .env.example .env
   docker compose up -d db
   ```
2. Configure connection string and JWT secret using `dotnet user-secrets` (recommended) or environment variables (see `income_verifier/appsettings.Example.json`):
   ```bash
   cd income_verifier
   dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=apbd_fin;User ID=sa;Password=ChangeMe_StrongPass123!;TrustServerCertificate=True;"
   dotnet user-secrets set "Jwt:Key" "ChangeMe_SuperSecretJwtKey_AtLeast32CharsLong!"
   ```
3. Apply migrations and run the API:
   ```bash
   dotnet ef database update
   dotnet run
   ```
4. Open Swagger UI at [http://localhost:5000/swagger](http://localhost:5000/swagger).

### Demo Credentials (Seed Data)

After applying migrations, two demo accounts are available for testing in Swagger:

| Role | Username | Password |
| :--- | :--- | :--- |
| `Admin` | `admin` | `admin123` |
| `User` | `user` | `user123` |

> Use `POST /api/auth/login`, copy the returned `token`, click **Authorize** in Swagger UI, and paste the token.

### Quick Walkthrough (`curl`)

```bash
# 1. Authenticate as admin and capture the JWT token
TOKEN=$(curl -s -X POST http://localhost:5000/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"admin123"}' | jq -r '.token')

# 2. List active clients
curl -H "Authorization: Bearer $TOKEN" http://localhost:5000/api/clients

# 3. Check current recognized revenue in PLN and converted to EUR via NBP API
curl -H "Authorization: Bearer $TOKEN" http://localhost:5000/api/revenues/current
curl -H "Authorization: Bearer $TOKEN" "http://localhost:5000/api/revenues/current-in-currency?currencyCode=EUR"
```

---

## Running Tests

Unit tests use in-memory fake repositories and a deterministic exchange-rate test double (`TestRevenueService`), and HTTP integration tests use `WebApplicationFactory<Program>` to verify the OpenAPI/Swagger endpoint and JWT/RBAC enforcement (`401` / `403`). No SQL Server instance or external network access is required:

```bash
dotnet test final.sln --verbosity normal
```
