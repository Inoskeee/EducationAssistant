# Architecture

Clean Architecture full-stack app: .NET 8 API + Angular 17 frontend.

## Backend Layer Dependency

```
InternalApi → Application → Infrastructure → Domain
```

- **Domain** (`src/Domain`): Entities and enums only. No external dependencies.
- **Application** (`src/Application`): MediatR CQRS handlers + all interfaces (`IUserRepository`, `ILabSubmissionRepository`, `ILaboratoryWorkRepository`, `ILabAnalysisPipeline`, `IUnitOfWork`, etc.). Interfaces are owned here; implementations live in outer layers. The agentic pipeline orchestrator (`Application/Labs/Pipeline/`) lives in Application, but the agent interfaces (`ICodeReviewAgent`, `IReportReviewAgent`, `ISuspicionAgent`, `IStudentRecommendationAgent`, `IDocxTextExtractor`) are implemented in `InternalApi/AI/`.
- **Infrastructure** (`src/Infrastructure`): EF Core `EducationAssistantDbContext`, repository implementations, `Pbkdf2PasswordHasher`. PostgreSQL with snake_case column naming.
- **Infrastructure.Migrations** (`src/Infrastructure.Migrations`): Separate EF migrations project; requires `--startup-project src/Infrastructure.Migrations` (not `src/InternalApi` — InternalApi lacks EF Design reference).
- **InternalApi** (`src/InternalApi`): ASP.NET Core host. Controllers call `_mediator.Send()` only — no business logic. Owns the four pipeline agents (`CodeReviewAgent`, `ReportReviewAgent`, `SuspicionAgent`, `StudentRecommendationAgent`) plus `OpenAiAgentBase`, `AgentContextBuilder`, `OpenAiDocxTextExtractor`, `OpenAiLabRubricCompiler`, and `JwtAccessTokenProvider`. The legacy one-shot `OpenAiLabAnalyzer`/`ZipContentExtractor` are removed.

## Frontend (Angular 17 Standalone — no NgModules)

- **`app/core/`**: `AuthService` (signal-based auth state), `InternalApiService` (typed HTTP client), `authInterceptor` (auto-attaches JWT), `auth.guard.ts`, `role.guard.ts`.
- **`app/features/`**: `login/`, `home/` (shell layout with sidebar nav), `analytics/`, `labs/`.
- `HomeComponent` is the authenticated shell — contains the topbar, sidebar nav, and `<router-outlet>`. Sub-routes (labs, analytics) render inside it.
- `HomeIndexComponent` is the empty-template default child of `/` — redirects Teacher → `/analytics`, all others → `/labs`.
- `LabsComponent` is a single-component multi-view: `view` signal toggles between `'list'`, `'lab-detail'`, and `'submission-detail'`.
- Routes: `/login` (guest-only), `/` → `HomeComponent` (authenticated shell), `/labs` (authenticated), `/labs/create` (teacher/admin), `/labs/edit/:id` (teacher/admin), `/analytics` (authenticated — all roles).
- `TeacherLabCreateComponent` is used for both create and edit — detects edit mode via `:id` route param, loads existing lab data, and patches the form.
- JWT token in `localStorage` key `ea.auth.token`; user object in `ea.auth.user`.

## Authentication

1. `POST /api/auth/login` → validates PBKDF2 hash → returns signed JWT.
2. `authInterceptor` attaches `Authorization: Bearer <token>` to all requests.
3. `ClaimTypes.NameIdentifier` (mapped) or `sub` (raw) claim holds the integer user ID; parsed in controllers via `int.TryParse`.

## Database

PostgreSQL 12+ on `localhost:5432`, database `educationassistant`, user `postgres:postgres`. All tables use snake_case column names. Serializable transactions are used when computing `AttemptNumber` to ensure correctness under concurrency (`IUnitOfWork.ExecuteInSerializableTransactionAsync`).

## NuGet Packages (confirmed versions)

- `Microsoft.Extensions.AI`: 10.3.0
- `Microsoft.Extensions.AI.OpenAI`: 10.3.0
- `Microsoft.Extensions.Logging.Abstractions`: 8.0.2
- `Microsoft.Extensions.Options`: 8.0.2 (added to `Application.csproj` for task11 weights/topic options)
- `Hangfire.PostgreSql` (Infrastructure), `Hangfire.AspNetCore` (InternalApi)
- `DocumentFormat.OpenXml`: used by `OpenAiDocxTextExtractor` (`InternalApi/AI/`, implements `IDocxTextExtractor`) for DOCX text extraction inside the pipeline's `ArtifactPreprocessor`
