# Commands

## First run

```bash
docker compose -f tools/docker-compose.yaml up -d          # PostgreSQL on localhost:5432
cp src/InternalApi/appsettings.Local.json.example src/InternalApi/appsettings.Local.json   # put your OpenAI key in it
dotnet run --project src/InternalApi                       # applies migrations + seeds demo accounts (Development)
cd src/EducationAssistant.FE/client && npm install && npm start   # http://localhost:5034, /api proxied to :5033
```

Demo logins (password `Demo123!`, see `Database:DemoPassword`): `admin@ea.local`, `teacher@ea.local`, `student1@ea.local`, `student2@ea.local`.

## Backend (.NET 8)

```bash
dotnet build EducationAssistant.sln -p:SkipClientBuild=true   # Build without running npm (FE project builds Angular by default)
dotnet run --project src/InternalApi                          # Run API (http://localhost:5033)
dotnet test                                                   # Run all tests — tests/Application.Tests (xUnit)
dotnet test tests/Application.Tests --filter FullyQualifiedName~SuspiciousFragmentParserTests
dotnet ef migrations add <Name> --project src/Infrastructure.Migrations --startup-project src/Infrastructure.Migrations
dotnet ef database update --project src/Infrastructure.Migrations --startup-project src/Infrastructure.Migrations
```

Migrations are applied automatically on API start (`Database:MigrateOnStartup`, default `true`); `dotnet ef database update` is only needed when you want to migrate without starting the API. Always use `src/Infrastructure.Migrations` as `--startup-project` — InternalApi has no EF Design package.

## Frontend (Angular 17)

```bash
cd src/EducationAssistant.FE/client
npm install
npm start            # Dev server (http://localhost:5034), proxies /api → localhost:5033, uses environment.development.ts
npm run build        # Development build → ../wwwroot/browser
npm run build:prod   # Production build (environment.ts, apiBaseUrl = same origin)
npm test             # Jasmine/Karma
```

`dotnet build` on `EducationAssistant.FE.csproj` runs `npm install` + `npm run build`; pass `-p:SkipClientBuild=true` to skip.

## Containers

```bash
cp .env.example .env                     # fill in POSTGRES_PASSWORD, JWT_SIGNING_KEY, OPENAI_API_KEY
docker compose up -d --build             # postgres + api + web (nginx on http://localhost:8080, /api → api:8080)
docker compose logs -f api
```

Images: `src/InternalApi/Dockerfile`, `src/EducationAssistant.FE/Dockerfile` (+ `deploy/nginx.conf`). CI (`.github/workflows/ci.yml`) builds backend, frontend and both images on every push / PR.

## Dev URLs

- Swagger UI (dev only): `http://localhost:5033/swagger`
- Health check: `GET http://localhost:5033/health`
- Hangfire dashboard (dev only): `http://localhost:5033/Dashboard`
