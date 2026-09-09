using EducationAssistant.Application;
using EducationAssistant.Application.Abstractions;
using EducationAssistant.Application.Analytics;
using EducationAssistant.Application.Labs;
using EducationAssistant.Application.Labs.Pipeline;
using EducationAssistant.Infrastructure;
using EducationAssistant.Infrastructure.Persistence;
using EducationAssistant.Infrastructure.Persistence.Seeding;
using EducationAssistant.InternalApi.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;
using EducationAssistant.InternalApi.Security;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;

var builder = WebApplication.CreateBuilder(args);

// Configuration precedence (last wins):
//   appsettings.json → appsettings.{Environment}.json → user-secrets (Development)
//   → appsettings.Local.json (gitignored, personal secrets) → environment variables → command line.
// Local.json is inserted *before* the environment-variables source so that env vars still win in prod.
{
    var local = new JsonConfigurationSource { Path = "appsettings.Local.json", Optional = true, ReloadOnChange = true };
    // The host registers two env-var sources: a prefixed one (ASPNETCORE_/DOTNET_) *before* the JSON files
    // and the general one *after* them. We want to sit right before the general (last) one.
    var envIndex = -1;
    for (var i = 0; i < builder.Configuration.Sources.Count; i++)
        if (builder.Configuration.Sources[i] is EnvironmentVariablesConfigurationSource { Prefix: null or "" })
            envIndex = i;
    if (envIndex > 0) builder.Configuration.Sources.Insert(envIndex, local);
    else builder.Configuration.Sources.Add(local);
}

// Options — bind, validate via data annotations, fail fast on startup
builder.Services
    .AddOptions<JwtOptions>()
    .BindConfiguration("Jwt")
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<OpenAiOptions>()
    .BindConfiguration("OpenAI")
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<LabTopicOptions>()
    .BindConfiguration(LabTopicOptions.Section);

builder.Services
    .AddOptions<TopicWeaknessWeightsOptions>()
    .BindConfiguration(TopicWeaknessWeightsOptions.Section);

builder.Services
    .AddOptions<AiSuspicionDetectionOptions>()
    .BindConfiguration(AiSuspicionDetectionOptions.SectionName);

builder.Services
    .AddOptions<LabAnalysisPipelineOptions>()
    .BindConfiguration(LabAnalysisPipelineOptions.SectionName);

// Plain-old options instance for use by ArtifactPreprocessor (constructor takes the value, not IOptions<>)
builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<LabAnalysisPipelineOptions>>().Value);

// Controllers (REST)
builder.Services.AddControllers();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Hangfire: use PostgreSQL storage (same connection as app DB)
var hangfireConnectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("ConnectionString 'Postgres' is missing");
builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UsePostgreSqlStorage(options => options.UseNpgsqlConnection(hangfireConnectionString)));
builder.Services.AddHangfireServer();

builder.Services.AddScoped<IAccessTokenProvider, JwtAccessTokenProvider>();

// IChatClient — default (used by OpenAiLabRubricCompiler and any non-agent consumer).
// Each pipeline agent resolves its own IChatClient via [FromKeyedServices(...)] so the
// model can vary per agent (cost optimization — see docs/ai-cost-optimization.md).
builder.Services.AddSingleton<IChatClient>(sp =>
{
    var opts = sp.GetRequiredService<IOptions<OpenAiOptions>>().Value;
    return BuildChatClient(opts.ApiKey, opts.Model, sp);
});

builder.Services.AddKeyedSingleton<IChatClient>(AgentChatClientKeys.CodeReviewer, (sp, _) =>
{
    var opts = sp.GetRequiredService<IOptions<OpenAiOptions>>().Value;
    return BuildChatClient(opts.ApiKey, opts.ResolveCodeReviewerModel(), sp);
});
builder.Services.AddKeyedSingleton<IChatClient>(AgentChatClientKeys.ReportReviewer, (sp, _) =>
{
    var opts = sp.GetRequiredService<IOptions<OpenAiOptions>>().Value;
    return BuildChatClient(opts.ApiKey, opts.ResolveReportReviewerModel(), sp);
});
builder.Services.AddKeyedSingleton<IChatClient>(AgentChatClientKeys.Suspicion, (sp, _) =>
{
    var opts = sp.GetRequiredService<IOptions<OpenAiOptions>>().Value;
    return BuildChatClient(opts.ApiKey, opts.ResolveSuspicionModel(), sp);
});
builder.Services.AddKeyedSingleton<IChatClient>(AgentChatClientKeys.Recommendation, (sp, _) =>
{
    var opts = sp.GetRequiredService<IOptions<OpenAiOptions>>().Value;
    return BuildChatClient(opts.ApiKey, opts.ResolveRecommendationModel(), sp);
});

static IChatClient BuildChatClient(string apiKey, string model, IServiceProvider sp)
{
    IChatClient inner = new OpenAIClient(apiKey).GetChatClient(model).AsIChatClient();
    return new ChatClientBuilder(inner)
        .UseLogging(sp.GetRequiredService<ILoggerFactory>())
        .Build();
}
builder.Services.AddScoped<ILabRubricCompiler, OpenAiLabRubricCompiler>();

// Token-aware agentic pipeline (task17)
builder.Services.AddSingleton<IDocxTextExtractor, OpenAiDocxTextExtractor>();
builder.Services.AddScoped<IArtifactPreprocessor, ArtifactPreprocessor>();
builder.Services.AddScoped<ICodeReviewAgent, CodeReviewAgent>();
builder.Services.AddScoped<IReportReviewAgent, ReportReviewAgent>();
builder.Services.AddScoped<ISuspicionAgent, SuspicionAgent>();
builder.Services.AddScoped<IStudentRecommendationAgent, StudentRecommendationAgent>();
builder.Services.AddScoped<ILabAnalysisPipeline, LabAnalysisPipeline>();

// JWT Bearer — configured via IConfigureNamedOptions, not inline closure
builder.Services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptions>();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

// Swagger (Dev only)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS: FE runs on a separate origin in local dev.
builder.Services.AddCors(options =>
{
    options.AddPolicy("DevAllowFrontend", p =>
        p.AllowAnyHeader()
         .AllowAnyMethod()
         .SetIsOriginAllowed(_ => true)
         .AllowCredentials());
});

var app = builder.Build();

// Schema + demo data (both governed by the "Database" section).
using (var scope = app.Services.CreateScope())
{
    var dbOptions = scope.ServiceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
    if (dbOptions.MigrateOnStartup)
    {
        var db = scope.ServiceProvider.GetRequiredService<EducationAssistantDbContext>();
        var known = db.Database.GetMigrations().ToList();
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (known.Count == 0)
            app.Logger.LogError("No migrations discovered in assembly 'Infrastructure.Migrations' — schema will NOT be updated");
        app.Logger.LogInformation("Migrations: {Known} known, {Pending} pending{Details}",
            known.Count, pending.Count, pending.Count > 0 ? ": " + string.Join(", ", pending) : string.Empty);
        await db.Database.MigrateAsync();
    }

    if (dbOptions.SeedDemoData)
    {
        if (app.Environment.IsProduction())
            app.Logger.LogWarning("Database:SeedDemoData is enabled in Production — refusing to seed demo accounts");
        else
            await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync();
    }
}

// Re-enqueue any Processing submissions that survived a previous crash before Enqueue was called.
using (var scope = app.Services.CreateScope())
{
    var submissions = scope.ServiceProvider.GetRequiredService<ILabSubmissionRepository>();
    var scheduler = scope.ServiceProvider.GetRequiredService<ILabAnalysisJobScheduler>();
    var orphanIds = await submissions.GetAllProcessingIdsAsync();
    foreach (var id in orphanIds)
        scheduler.Enqueue(id);
    if (orphanIds.Count > 0)
        app.Logger.LogInformation("Re-enqueued {Count} orphaned Processing submission(s) on startup", orphanIds.Count);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseCors("DevAllowFrontend");
    app.UseHangfireDashboard("/Dashboard");
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/", () => Results.Text("EducationAssistant InternalApi is running."));
app.MapGet("/health", () => Results.Ok(new { ok = true }));

app.Run();
