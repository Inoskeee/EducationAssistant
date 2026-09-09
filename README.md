# EducationAssistant

AI-assisted checking of student laboratory works: teachers create labs with rubrics, students submit code and reports, a multi-stage LLM pipeline produces a structured review, and analytics summarise progress for students and teachers.

- Backend: .NET 8, Clean Architecture, MediatR, EF Core + PostgreSQL, Hangfire.
- Frontend: Angular 17 (standalone components).

## Quick start

```bash
docker compose -f tools/docker-compose.yaml up -d                     # PostgreSQL
cp src/InternalApi/appsettings.Local.json.example src/InternalApi/appsettings.Local.json   # add your OpenAI key
dotnet run --project src/InternalApi                                  # http://localhost:5033 — migrates DB, seeds demo accounts
cd src/EducationAssistant.FE/client && npm install && npm start      # http://localhost:5034
```

Demo accounts (password `Demo123!`): `admin@ea.local`, `teacher@ea.local`, `student1@ea.local`, `student2@ea.local`.

Full stack in containers: `cp .env.example .env`, fill in secrets, `docker compose up -d --build` → http://localhost:8080.

## Documentation

Start at [CLAUDE.md](CLAUDE.md) (index) and [docs/](docs/): [commands](docs/commands.md), [configuration](docs/configuration.md), [architecture](docs/architecture.md), [strategy & roadmap](docs/strategy-2026-09.md).
