# Configuration

## Precedence (last wins)

```
appsettings.json                      committed — non-secret defaults, empty placeholders for secrets
appsettings.{Environment}.json        committed — Development / Production overrides, NO secrets
user-secrets                          Development only (`dotnet user-secrets`), UserSecretsId in InternalApi.csproj
appsettings.Local.json                gitignored — your personal secrets for local runs
environment variables                 production — ConnectionStrings__Postgres, Jwt__SigningKey, OpenAI__ApiKey
command line
```

`appsettings.Local.json` is inserted *before* the environment-variables source (see `Program.cs`), so env vars always win — a stray Local file can never override a production deployment.

## Local setup

```bash
cd src/InternalApi
cp appsettings.Local.json.example appsettings.Local.json   # then put your OpenAI key in it
```

or, without a file:

```bash
dotnet user-secrets set "OpenAI:ApiKey" "sk-proj-..." --project src/InternalApi
```

`appsettings.Development.json` already carries the local Postgres connection string (matches `tools/docker-compose.yaml`) and a dev-only JWT signing key. The app **refuses to start** without `OpenAI:ApiKey` and a 32+ char `Jwt:SigningKey` (`ValidateOnStart`).

`dotnet ef` uses `src/Infrastructure.Migrations/appsettings.json`, overridable by `src/Infrastructure.Migrations/appsettings.Local.json` or `ConnectionStrings__Postgres`.

## Production

Only environment variables (or a secret store that injects them). See `.env.example` + `docker-compose.yml`.

```
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__Postgres=Host=...;Database=...;Username=...;Password=...
Jwt__SigningKey=<32+ char secret>
OpenAI__ApiKey=<key>
OpenAI__Model=gpt-4.1-mini            # optional, per-agent overrides: OpenAI__CodeReviewerModel etc.
Database__MigrateOnStartup=true       # default true
Database__SeedDemoData=false          # refused in Production even if true
```

## `Database` section

| Key | Default | Meaning |
|---|---|---|
| `MigrateOnStartup` | `true` | Apply pending EF migrations when the API starts. |
| `SeedDemoData` | `false` (`true` in Development) | When the `users` table is empty, create demo stream/groups/accounts (`DemoDataSeeder`). Ignored in Production. |
| `DemoPassword` | `Demo123!` | Password for all demo accounts. |

Demo accounts: `admin@ea.local`, `teacher@ea.local` (assigned to both groups), `student1@ea.local`, `student2@ea.local`.

## Feature sections

- `OpenAI:ApiKey`, `OpenAI:Model` + per-agent `CodeReviewerModel` / `ReportReviewerModel` / `SuspicionModel` / `RecommendationModel`.
- `LabAnalysisPipeline` — see [Agentic Pipeline](labs/pipeline.md).
- `AiSuspicionDetection` — see [Suspicious Fragments](labs/suspicious-fragments.md).
- `LabTopics:Map` and `TopicWeaknessWeights` — see [Student Analytics](analytics/student.md).

## Secret hygiene

- Never put a real key into any committed `appsettings*.json`. `.gitignore` blocks `appsettings.Local.json`, `.env`, `secrets.json`.
- A key that was ever committed is compromised: rotate it. Rewriting history (`git filter-repo`) removes it from clones but not from anyone who already fetched.
