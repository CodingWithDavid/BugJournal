---
trigger: model_decision
description: Database and Entity Framework Core standards (IDbContextFactory, async queries, migrations). Apply when writing or reviewing data access code.
---

# Database & ORM Standards

## 1. Technology Stack
- **Database Engine**: Neon-hosted PostgreSQL.
- **ORM**: Entity Framework Core (EF Core).
- **Migrations**: Use EF Core Code-First Migrations.

## 2. Architecture Patterns
- **Context Management**
  - NEVER inject `DbContext` directly into Blazor components.
  - MUST use `IDbContextFactory<T>` for all database access to handle Blazor Server concurrency safely.
- **Service/Repository Boundary**
  - Do not access the database directly in Razor files.
  - Wrap all EF Core logic in scoped Services (e.g., `UserRepository`, `ProductService`).

## 3. Implementation Rules
- **Async Only**: All database operations must use `await` (e.g., `ToListAsync`, `FirstOrDefaultAsync`).
- **Connection String**: 
  - The connection string key is `"DefaultConnection"` by convention. This is **not a hardcoded literal** â€” it is a key read from `appsettings.json` via `IConfiguration`.
  - Register the application factory with the pooled `DATABASE_URL` using `UseNpgsql`.
  - Use the direct `DATABASE_URL_UNPOOLED` connection for migrations and other session-level administration.
  - Connection string values come from environment variables or local secret configuration. Never hardcode credentials in C# source.
- **No Tracking**: Use `.AsNoTracking()` for all read-only queries to improve performance.
