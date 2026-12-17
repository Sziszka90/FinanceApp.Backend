# 💼 Finance App - Backend

## Purchase planner demo

Use **Try demo** on the Angular frontend home or login page to open the purchase
planner. The button calls `POST /api/v1/demo/login`, which sets the normal authentication cookies for the
seeded demo user. The account contains synthetic EUR transactions for November
2025 through October 2026. Its opening balance is EUR 3,000 as of November 1,
2025; the planner derives the balance as of October 31, 2026 from those entries.
Every application startup seeds or repairs the shared demo history, including in
the test host. Every **Try demo** sign-in resets its data to the canonical seed
before issuing authentication cookies. Changes are shared while demo users are
signed in and are reset by the next demo sign-in.
The demo login is an identity, separate from a bank account balance.

After login, the frontend uses the existing user, transaction, and transaction
group endpoints to build the planner context and calculate an estimate in memory.
Planner inputs and results are not saved. Demo transaction and group data can be
edited, then resets on the next demo sign-in. Groceries and other essential
groups are protected from savings suggestions.

## 📦 A sophisticated personal finance management platform with intelligent transaction processing

This project is a full-stack personal finance application designed to help users track, categorize, and analyze their financial transactions with AI-powered insights. It provides a complete solution from frontend UI to backend APIs, intelligent processing, and secure data management.

## 🎯 Current Features

✅ **User Management**

- Login, registration, password reset with JWT integration and email confirmation
- User profile where users can set their preferred currency
- User-managed merchant categorization rules and bank-specific PDF statement prompts
- JWT-based authentication with token caching and invalidation, using HTTP-only cookies for security reasons
- Separated tokens for password reset, login and email confirmation

✅ **Transactions**

- Create, read, update, and delete transactions with input validation
- Cursor-paginated transaction search with filters for name, date, type, and transaction group
- Import bank statement PDFs with Azure OpenAI extraction, backend reconciliation, and asynchronous categorization through RabbitMQ and SignalR
- Track PDF imports by correlation ID and query their queued, processing, completed, or failed status

✅ **Transaction Groups**

- Create, read, update, delete transaction groups with input validation

✅ **MCP server**

- The Web API hosts the official Model Context Protocol C# SDK over Streamable HTTP at `/api/v1/mcp`.
- MCP requests require the authenticated user's access token; tools resolve the current user from the request identity instead of accepting a caller-supplied user ID.
- Available read-only tools: `get_top_transaction_groups` and `get_monthly_transaction_context`.
- The monthly context tool returns selected-month transactions plus up to 12 preceding months, with amounts converted to the user's base currency.

✅ **Monthly AI insights**

- `POST /api/v1/transactions/monthly-insights` authenticates the user, calls AIAnalytics with the service token, and forwards the current user's access token for MCP authorization.
- AIAnalytics discovers and calls the read-only monthly transaction tools, then returns up to three insight cards for the selected month.

✅ **Currency Exchange**

- Frankfurter supplies current rates, which the background job saves at most once per seven days; Redis caches the saved snapshots
- Transactions use a saved rate for their posting date. If the date has no published rate (for example, a weekend) or no snapshot is saved, the backend fetches the applicable historical rate from Frankfurter and saves it; it never substitutes today's rate
- New transactions retain the EUR conversion rate and snapshot date used. Pending database migrations are applied automatically when the backend starts.

✅ **Email Services**

- SMTP integration for notifications

## 🔮 Upcoming Features

For detailed upcoming features and development progress, please check our [GitHub Issues](https://github.com/Sziszka90/FinanceApp.Backend/issues).

## 🏗️ Architecture

```mermaid
flowchart TB
    User[User] --> Frontend[Angular frontend]
    Frontend -->|REST API and SignalR| Backend[ASP.NET Core backend]
    Backend -->|Transactions and users| Database[(SQL Server)]
    Backend -->|Cache and SignalR backplane| Redis[(Redis)]
    Backend -->|PDF import and categorization jobs| Queue[RabbitMQ queues]
    Queue --> AI[Python AIAnalytics service]
    Backend -->|Monthly analytics request| AI
    AI -->|PDF extraction and category suggestions| AzureOpenAI[Azure OpenAI]
    AI -->|Authenticated MCP requests for monthly insights| Backend
    AI -->|Insight cards| Backend
    Backend --> Frontend
```

### **Clean Architecture Principles**

```
📁 FinanceApp.Backend.Presentation.WebApi              # Controllers, middleware, API endpoints
📁 FinanceApp.Backend.Application                      # Business logic, CQRS, DTOs
📁 FinanceApp.Backend.Domain                           # Entities, interfaces, domain rules
📁 FinanceApp.Backend.Infrastructure                   # Core infrastructure services
📁 FinanceApp.Backend.Infrastructure.Cache             # Redis caching implementation
📁 FinanceApp.Backend.Infrastructure.EntityFramework   # Base EF Core abstractions
    └── .Common                                        # Shared EF configurations & context
    └── .Mssql                                         # SQL Server specific implementation
    └── .Sqlite                                        # SQLite specific implementation
📁 FinanceApp.Backend.Infrastructure.RabbitMq          # Message queuing & async communication
```

### **Key Architectural Patterns**

- **CQRS** (Command Query Responsibility Segregation)
- **Repository Pattern** with Entity Framework
- **Domain Layer** Domain objects enforce self-mutation constraints
- **Service Layer Pattern** - Business logic encapsulation in dedicated services
- **Client Pattern** - External API integration through dedicated client classes
- **Background Jobs** - Scheduled and recurring tasks for operations
- **Dependency Injection** throughout all layers
- **Async/Await** for non-blocking operations
- **Event-Driven Architecture** with RabbitMQ

## 💻 Tech Stack

- **ASP.NET Core 10** - Web API framework
- **Mapperly** - Compile-time object-to-object mapping
- **FluentValidation** - Input validation
- **MediatR** - CQRS implementation
- **JWT & HTTP Only Cookies** - Authentication & authorization
- **Swagger/OpenAPI** - API documentation
- **SignalR** - Push notifications
- **Entity Framework Core 10** - ORM with Code-First migrations
- **Microsoft SQL Server** - Primary production database with full ACID compliance
- **SQLite** - Lightweight database for development and testing environments
- **Redis** - High-performance in-memory caching and session management
- **RabbitMQ** - Reliable message broker for async communication

## 📋 API Documentation

### **Authentication Endpoints**

```http
POST   /api/v1/auth/login                   # User login
POST   /api/v1/auth/logout                  # User logout
GET    /api/v1/auth/check                   # Check if user authenticated
```

### **Token Endpoints**

```http
POST   /api/v1/token/validate               # Validate token
POST   /api/v1/token/refresh                # Refresh token endpoint
```

### **MCP**

```http
POST   /api/v1/mcp                          # Streamable HTTP MCP endpoint; the SDK handles protocol and tool discovery
```

### **User Management Endpoints**

```http
GET    /api/v1/users/{id}/email-confirmation    # Confirm user email with token
POST   /api/v1/users/email-confirmation         # Resend email confirmation
POST   /api/v1/users/password-reset             # Request password reset email
PATCH  /api/v1/users/password                   # Update password
GET    /api/v1/users/{id}                       # Get user by ID
GET    /api/v1/users                            # Get current active user (requires auth)
POST   /api/v1/users                            # Register new user
PUT    /api/v1/users                            # Update current user (requires auth)
DELETE /api/v1/users/{id}                       # Delete user by ID (requires auth)
```

### **Transaction Endpoints**

```http
GET    /api/v1/transactions                 # Get all transactions (requires auth)
GET    /api/v1/transactions/page            # Cursor-paginated transactions; accepts name, date, type, and group-name filters (requires auth)
GET    /api/v1/transactions/{id}            # Get transaction by ID (requires auth)
POST   /api/v1/transactions                 # Create new transaction (requires auth)
PUT    /api/v1/transactions/{id}            # Update transaction (requires auth)
DELETE /api/v1/transactions/{id}            # Delete transaction (requires auth)
GET    /api/v1/transactions/summary         # Get transaction summary/analytics (requires auth)
POST   /api/v1/transactions/import          # PDF upload; returns 202 with correlation ID (requires auth)
GET    /api/v1/transactions/import/{correlationId}/status # Read PDF import status (requires auth)
POST   /api/v1/transactions/monthly-insights # Generate AI insights for a month (requires auth)
```

### **Transaction Group Endpoints**

```http
GET    /api/v1/transactiongroups            # Get all transaction groups (requires auth)
GET    /api/v1/transactiongroups/{id}       # Get transaction group by ID (requires auth)
POST   /api/v1/transactiongroups            # Create new transaction group (requires auth)
PUT    /api/v1/transactiongroups/{id}       # Update transaction group (requires auth)
DELETE /api/v1/transactiongroups/{id}       # Delete transaction group (requires auth)
GET    /api/v1/transactiongroups/top        # Get top transaction groups (requires auth)
```

### **Categorization Rule Endpoints**

```http
GET    /api/v1/categorizationrules          # Get the active user's rules (requires auth)
POST   /api/v1/categorizationrules          # Create a merchant-to-group rule (requires auth)
PUT    /api/v1/categorizationrules/{id}     # Update a rule (requires auth)
DELETE /api/v1/categorizationrules/{id}     # Delete a rule (requires auth)
```

Rules match text in transaction descriptions during categorization. When multiple rules match, the longest matching merchant text takes precedence.

### **Wakeup Endpoints**

```http
POST   /api/v1/wakeup                       # Wakeup endpoint to wakeup cloud services
```

## 🧪 Testing and Quality

Unit and integration tests, coverage reports, and lint checks run in the CI/CD pipeline. Coverage varies by build; the generated report is the source of the current coverage figures.

## 🚀 Deployment

### **Azure Container Apps**

The application is deployed as **containerized microservices** on **Azure Container Apps** using GitHub Actions.

The backend applies pending Entity Framework Core migrations during startup before accepting requests. EF Core 9 and later coordinate concurrent migration attempts with a database-wide lock, so multiple starting backend replicas do not apply the same migration simultaneously. The backend database identity must have permission to modify the schema.

**Deployment Flow:**

1. **Push to main** → Triggers GitHub Actions workflow
2. **Build & Test** → Runs automated test suite and linting
3. **Bundle** → Creates production build
4. **Deploy** → Updates hosting platform with new version
5. **Verify** → Automated health checks ensure successful deployment

### **Azure Key Vault**

The Web API loads secrets from Azure Key Vault using the vault URI in `appsettings.json` and a managed identity with the **Key Vault Secrets User** role. Local development can authenticate through the Azure CLI with `az login`.

The following Key Vault secret names are mapped into the existing application configuration:

| Key Vault secret                   | Application configuration          |
| ---------------------------------- | ---------------------------------- |
| `cache-connection-string`          | `CacheSettings:ConnectionString`   |
| `finance-app-db-connection-string` | `ConnectionStrings:MsSql`          |
| `ai-analytics-api-token`          | `AIAnalyticsSettings:Token`       |
| `openai-api-key`                   | `OpenAISettings:ApiKey`            |
| `rabbitmq-password`                | `RabbitMqSettings:Password`        |
| `redis-password`                   | `RedisSettings:Password`           |
| `smtp-password`                    | `SmtpSettings:SmtpPass`            |
| `auth-secret-key`                  | `AuthenticationSettings:SecretKey` |

The production vault URI is configured in `appsettings.json`; the Backend reads secrets directly from Key Vault using its managed identity. Do not put secret values in tracked configuration files, source control, or container images. Existing values that were exposed must be revoked and replaced in their respective providers.

Configuration is split into tracked files: `appsettings.json` for shared and production defaults, `appsettings.Development.json` for local frontend/API URLs, `appsettings.Database.json` for database and cache settings, `appsettings.Messaging.json` for RabbitMQ settings, and `appsettings.Testing.json` for test-only overrides. The confirmation and password-reset emails, plus confirmation redirects, use `ApplicationUrls:ApiBaseUrl` and `ApplicationUrls:FrontendBaseUrl`. Production values live in the tracked appsettings files; Bicep supplies only the user-assigned managed identity client ID needed to access Key Vault.

For local-only development, use these ignored files:

- `FinanceApp.Backend.Presentation.WebApi/appsettings.Local.json` for application secrets and local service URLs
- `FinanceApp.Backend.Presentation.WebApi/appsettings.Database.Local.json` for database and cache credentials
- `FinanceApp.Backend.Presentation.WebApi/appsettings.Messaging.Local.json` for local RabbitMQ overrides and credentials

The local overlays are loaded only outside the `Testing` environment. The shared Key Vault URI can remain in `appsettings.json`; the local overlay sets an empty URI so local development uses its local values without contacting Azure Key Vault. Keep all local files uncommitted and rotate any credentials that have already been exposed.

## 📊 Monitoring & Logging

- **Health Checks** for database and external services
- **Logging** for easy debugging

## 🤝 Contributing

1. Fork the repository
2. Create a feature branch (`git checkout -b feature/amazing-feature`)
3. Commit your changes (`git commit -m 'Add amazing feature'`)
4. Push to the branch (`git push origin feature/amazing-feature`)
5. Open a Pull Request

## 👤 Author

**Szilard Ferencz**  
🌐 [szilardferencz.dev](https://www.szilardferencz.dev)  
💼 [LinkedIn](https://www.linkedin.com/in/szilard-ferencz/)  
🐙 [GitHub](https://github.com/Sziszka90)

## 📄 License

Distributed under the MIT License. See `LICENSE` for more information.

---

⭐ **Star this repo if you find it helpful!** ⭐

## Investments module

The authenticated `api/v1/investments` endpoints provide the supported US-stock/ETF catalog, per-user watchlist, aligned daily price history, and analysis history. The `Investments` Angular page in the frontend calls only these backend endpoints. Analysis requests are persisted before they are sent to `financeapp.investments.analysis.requests`; the Python worker returns a correlated result to `financeapp.investments.analysis.results`, which updates the report and sends `InvestmentAnalysisUpdated` to the owning user's SignalR group.

Price history defaults to the clearly labeled `SyntheticDemo` provider for public portfolio demos. To enable privately licensed EOD market data, configure `InvestmentMarketDataSettings:ProviderMode=MassivePersonal` and the Key Vault secret `massive-api-key`. The provider uses the shared Redis rate limiter, caches permitted API responses for 30 minutes, retries transient/429 failures, and the hosted ingestion job stores only selected watchlist instruments plus SPY/QQQ/XLK. Ensure provider licensing permits the intended use before enabling the real-data mode.

The `AddInvestments` migration is present for SQL Server and SQLite. Apply normal application migrations before starting the API. RabbitMQ settings for the investment queues are in `appsettings.Messaging.json`.
