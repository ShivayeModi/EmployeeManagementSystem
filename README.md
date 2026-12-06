# Employee Management System

A web application for managing employees, departments and roles. It has a
token-secured REST API, a SQL database, a browser frontend, and an audit trail
of every change.

| Part | Tech | Folder |
|---|---|---|
| REST API | ASP.NET Core 9 Web API, EF Core 9, JWT bearer auth | `EmployeesApi/EmployeesApi` |
| Database | SQL Server (LocalDB for development); SQLite as an option | migrations in `EmployeesApi/EmployeesApi/Migrations` |
| Frontend | Plain HTML/CSS/JavaScript modules (no framework, no build step), served by a small ASP.NET Core host | `EmployeeManagementWebApp/EmployeeManagementWebApp` |
| Tests | xUnit integration tests against the real HTTP pipeline | `EmployeesApi/EmployeesApi.Tests` |

```
 Browser ──(HTTPS)──► Web host (static SPA + /config.js)
    │
    └──(HTTPS, Authorization: Bearer <JWT>)──► Employees API ──► SQL Server
```

## Features

- **Token-based authentication.** You sign in with email and password and get
  a signed JWT (HS256, 60-minute default lifetime). Every data endpoint requires
  that token. A token stops working as soon as its user is deleted. Login is
  rate limited per IP.
- **Full CRUD** for employees, departments, roles and application users.
- **Employees.** Search by name, email or phone, and filter by department or
  role. Validation runs in the browser and is enforced by the API. Emails are
  unique.
- **Referential integrity.** A department or role that still has employees
  cannot be deleted (the API returns 409 and the UI disables the button).
- **Audit log.** Every create, update and delete records who did it, when, and
  which fields changed from what to what. It is written in the same transaction
  as the change and is read-only through the API. Password fields are redacted.
- **Usable on any screen.** Tables collapse into cards on phones, and the app is
  keyboard and screen-reader friendly.
- **Security hardening.**
  - Passwords are hashed with PBKDF2-SHA512 (210k iterations).
  - Password hashes are never returned by the API.
  - Secrets come from configuration, and the app refuses to start with a weak
    JWT key.
  - CORS is restricted to the web app's origin.
  - The frontend sends a strict Content-Security-Policy, and API data is never
    inserted as HTML.

## Running locally

Requirements: [.NET 9 SDK](https://dotnet.microsoft.com/download) and SQL Server
LocalDB (installed with Visual Studio). Without LocalDB, use SQLite (see
[Configuration](#configuration)).

```bash
# 1. API: applies migrations and creates the first admin on first run
cd EmployeesApi/EmployeesApi
dotnet run                     # https://localhost:5001  (Swagger UI at /swagger)

# 2. Frontend, in a second terminal
cd EmployeeManagementWebApp/EmployeeManagementWebApp
dotnet run                     # https://localhost:5003
```

Open https://localhost:5003 and sign in with the development admin account:
**admin@example.com / ChangeMe123!** (set in
`EmployeesApi/EmployeesApi/appsettings.Development.json`). On a fresh database,
create a few departments and roles first, then add employees.

If the browser warns about the certificate, trust the .NET development
certificate once: `dotnet dev-certs https --trust`.

### Tests

```bash
dotnet test EmployeeManagementSystem.sln
```

The integration tests start the real API on a private in-memory SQLite
database. They cover authentication and token revocation, CRUD, validation,
conflicts, filtering and the audit trail.

## API reference

All endpoints except login require `Authorization: Bearer <token>`. Request and
response bodies are JSON. Errors use the standard
[ProblemDetails](https://www.rfc-editor.org/rfc/rfc9457) format: 400 includes
per-field `errors`, and duplicates or in-use items return 409. Swagger UI
(`/swagger`) documents every endpoint in Development.

| Method | Route | Purpose |
|---|---|---|
| POST | `/api/auth/login` | `{ email, password }` → `{ token, expiresAt, user }` |
| GET | `/api/auth/me` | Current user |
| GET | `/api/employees?search=&departmentId=&roleId=` | List or search employees |
| GET/PUT/DELETE | `/api/employees/{id}` | Read, update, delete |
| POST | `/api/employees` | `{ firstName, lastName, email, phone?, hireDate: "YYYY-MM-DD", departmentId, roleId }` |
| GET/POST | `/api/departments` | List (with employee counts), create `{ name }` |
| GET/PUT/DELETE | `/api/departments/{id}` | Read, rename, delete (409 if in use) |
| GET/POST, GET/PUT/DELETE | `/api/roles`, `/api/roles/{id}` | Same as departments |
| GET/POST | `/api/users` | List, create `{ name, email, password }` |
| GET/PUT/DELETE | `/api/users/{id}` | Read, update (password optional), delete (not yourself) |
| GET | `/api/auditlogs?entityName=&entityId=&page=&pageSize=` | Paged audit trail, newest first |
| GET | `/health` | Liveness check (both apps) |

Example:

```bash
TOKEN=$(curl -s https://localhost:5001/api/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"admin@example.com","password":"ChangeMe123!"}' | jq -r .token)

curl -s https://localhost:5001/api/employees -H "Authorization: Bearer $TOKEN"
```

## Configuration

Set values in `appsettings.json` or with environment variables, where `__`
stands for the `:` nesting separator (for example `Jwt__Key`).

**API** (`EmployeesApi`)

| Setting | Required | Description |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | yes | Database connection string |
| `Database:Provider` | no | `SqlServer` (default, uses migrations) or `Sqlite`, e.g. `Data Source=/data/ems.db` |
| `Database:MigrateOnStartup` | no | Default `true`. Applies migrations at startup |
| `Jwt:Key` | yes | Signing secret, at least 32 characters. Keep it secret |
| `Jwt:Issuer` / `Jwt:Audience` / `Jwt:ExpiryMinutes` | no | Defaults: `EmployeesApi` / `EmployeeManagementWebApp` / `60` |
| `Cors:AllowedOrigins` | yes | The frontend's origin(s), e.g. `Cors__AllowedOrigins__0=https://ems.example.com` |
| `Seed:AdminEmail` / `Seed:AdminPassword` / `Seed:AdminName` | first run | Creates the first user when the Users table is empty |
| `RateLimiting:LoginPermitsPerMinute` | no | Default `10` per IP |
| `Swagger:Enabled` | no | Show Swagger outside Development (default `false`) |
| `UseHttpsRedirection` | no | Default `true`. Set `false` when a proxy terminates TLS |

**Web host** (`EmployeeManagementWebApp`)

| Setting | Required | Description |
|---|---|---|
| `ApiBaseUrl` | yes | Public URL of the API, e.g. `https://api.ems.example.com` |
| `UseHttpsRedirection` | no | As above |

Both apps refuse to start with a clear message if a required setting is missing.

## Deployment

The two apps deploy separately: two web services plus a database.

### Option A: Docker Compose (single server)

```bash
cp .env.example .env      # fill in strong secrets
docker compose up --build -d
```

This starts SQL Server 2022, the API on port 8080 and the frontend on port 8082.
For public access, put a TLS reverse proxy (Caddy, nginx, Traefik) in front of
the API and frontend. Set `API_PUBLIC_URL` and `WEB_PUBLIC_URL` in `.env` to the
public HTTPS URLs.

### Option B: Managed hosting (e.g. Azure App Service + Azure SQL)

1. Create an Azure SQL database and two Linux web apps (.NET 9 runtime).
2. Publish each project:
   `dotnet publish EmployeesApi/EmployeesApi -c Release -o out/api`, and the
   same for the web app. Deploy with zip deploy or a GitHub Actions deployment.
3. Set the settings from the tables above as app settings (environment
   variables) on each web app: the connection string, `Jwt__Key`,
   `Cors__AllowedOrigins__0`, `Seed__*` for the first run, and `ApiBaseUrl` on
   the web app.
4. The API applies migrations on startup. If you prefer, generate a script with
   `dotnet ef migrations script --idempotent` and run it yourself, then set
   `Database__MigrateOnStartup=false`.

The Dockerfiles also work on any container platform (Azure Container Apps,
AWS App Runner, Render, Fly.io).

### Production checklist

- [ ] Generate a new random `Jwt:Key` (`openssl rand -base64 48`). Never reuse
      the development key.
- [ ] Use strong passwords for the database and the seeded admin. Remove the
      `Seed__AdminPassword` variable after the first start and change the
      admin's password in the Users screen.
- [ ] Serve both apps over HTTPS, and set `Cors:AllowedOrigins` and
      `ApiBaseUrl` to the real HTTPS URLs.
- [ ] Back up the database.

## Project structure

```
EmployeesApi/EmployeesApi/
  Controllers/      Auth, Employees, NamedItem (shared by Departments + Roles), Users, AuditLogs
  Contracts/        Request/response DTOs with validation attributes
  Data/             ApiDbContext (model, timestamps, audit capture), DbSeeder
  Models/           EF Core entities
  Services/         JWT options and token service, current-user accessor
  Utility/          Password hashing
  Migrations/       EF Core migrations (SQL Server)
EmployeesApi/EmployeesApi.Tests/   Integration tests
EmployeeManagementWebApp/EmployeeManagementWebApp/
  Program.cs        Static host, security headers, /config.js
  wwwroot/          index.html, css/app.css, js/{app,api,ui}.js, js/views/*.js
```
