# Build context: repository root.
#   docker build -f src/InternalApi/Dockerfile -t educationassistant-api .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore first so layer cache survives source changes.
COPY EducationAssistant.sln ./
COPY src/Domain/Domain.csproj src/Domain/
COPY src/Application/Application.csproj src/Application/
COPY src/Infrastructure/Infrastructure.csproj src/Infrastructure/
COPY src/Infrastructure.Migrations/Infrastructure.Migrations.csproj src/Infrastructure.Migrations/
COPY src/InternalApi/InternalApi.csproj src/InternalApi/
RUN dotnet restore src/InternalApi/InternalApi.csproj

COPY src/ src/
RUN dotnet publish src/InternalApi/InternalApi.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true
COPY --from=build /app ./
# Secrets are injected via environment variables (ConnectionStrings__Postgres, Jwt__SigningKey, OpenAI__ApiKey).
RUN rm -f appsettings.Development.json appsettings.Local.json appsettings.Local.json.example
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=40s --retries=3 \
  CMD curl -fsS http://localhost:8080/health || exit 1
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
USER app
ENTRYPOINT ["dotnet", "InternalApi.dll"]
