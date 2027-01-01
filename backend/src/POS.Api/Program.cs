using System.Reflection;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using POS.Api.Middleware;
using POS.Application.Mappings;
using POS.Application.Services.AIBrief;
using POS.Application.Services.BetterToday;
using POS.Application.Services.Meals;
using POS.Application.Services.Pipelines;
using POS.Application.Services.Day;
using POS.Application.Services.Deadlines;
using POS.Application.Services.Diet;
using POS.Application.Services.Discipline;
using POS.Application.Services.Money;
using POS.Application.Services.Schedule;
using POS.Application.Services.Tasks;
using POS.Application.Services.Today;
using POS.Application.Services.WeeklyReview;
using POS.Application.Configuration;
using POS.Application.Services.AIInput;
using POS.Application.Services.Category;
using POS.Application.Services.CBT;
using POS.Application.Services.Notifications;
using POS.Application.Services.Push;
using POS.Application.Services.Assistant;
using POS.Application.Services.Execution;
using POS.Application.Validators.BetterToday;
using POS.Application.Validators.Deadlines;
using POS.Application.Validators.Money;
using POS.Application.Validators.Schedule;
using POS.Application.Validators.Tasks;
using POS.Application.Validators.WeeklyReview;
using POS.Core.Configuration;
using POS.Infrastructure.Data;
using POS.Infrastructure.Services;
using POS.Infrastructure.Data.Seeders;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Gym workout MP4s are ~100–350 MB; keep APK/desktop endpoints at their own 250 MB caps.
const long maxUploadBytes = 400_000_000;
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = maxUploadBytes;
    options.Limits.MinRequestBodyDataRate = null;
    options.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(30);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(2);
});
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = maxUploadBytes;
    options.MemoryBufferThreshold = 64 * 1024;
    options.ValueLengthLimit = int.MaxValue;
});

// Configure Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .CreateLogger();

builder.Host.UseSerilog();

// Add services to the container
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.WriteIndented = false;
    });

// Configure MongoDB
builder.Services.AddMongoDb(builder.Configuration);

// Configure AutoMapper
builder.Services.AddAutoMapper(typeof(BaseMappingProfile).Assembly);

// Configure FluentValidation
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssembly(typeof(CreateScheduleBlockDefinitionValidator).Assembly);

// Register services
builder.Services.AddScoped<DayBootstrapService>();
builder.Services.AddScoped<UserDayClock>();
builder.Services.AddScoped<ScheduleMaterializationService>();
builder.Services.AddHttpClient<BotSystemDayStartClient>();
builder.Services.AddScoped<TodayService>();
builder.Services.AddScoped<ScheduleService>();
builder.Services.AddScoped<POS.Application.Services.Schedule.RoutineDefinitionService>();
builder.Services.AddScoped<POS.Application.Services.Schedule.RoutineUnificationMigrator>();
builder.Services.AddScoped<BetterItemService>();
builder.Services.AddScoped<TaskService>();
builder.Services.AddScoped<POS.Application.Services.Discipline.HabitDefinitionService>();
builder.Services.AddScoped<DisciplineService>();
builder.Services.AddScoped<DietService>();
builder.Services.AddScoped<DayStartPlanService>();
builder.Services.AddScoped<MoneyService>();
builder.Services.AddScoped<MoneyLedgerService>();
builder.Services.AddScoped<DeadlineService>();
builder.Services.AddScoped<POS.Application.Services.Notes.NoteService>();
builder.Services.AddScoped<WeeklyReviewService>();
builder.Services.AddScoped<MealProfileService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<MealPlanService>();
builder.Services.AddScoped<RecipeGenerationService>();
builder.Services.AddScoped<RecipeService>();
builder.Services.AddScoped<ShoppingService>();
builder.Services.AddScoped<CookEventService>();
builder.Services.Configure<BotSystemOptions>(builder.Configuration.GetSection(BotSystemOptions.SectionName));
builder.Services.AddHttpClient<BotSystemIntakeClient>();
builder.Services.Configure<AzureDevOpsOptions>(options =>
{
    builder.Configuration.GetSection(AzureDevOpsOptions.SectionName).Bind(options);
    if (string.IsNullOrWhiteSpace(options.Organization))
    {
        options.Organization = Environment.GetEnvironmentVariable("AZURE_DEVOPS_ORG")
            ?? Environment.GetEnvironmentVariable("AzureDevOps__Organization")
            ?? string.Empty;
    }

    if (string.IsNullOrWhiteSpace(options.PersonalAccessToken))
    {
        options.PersonalAccessToken = Environment.GetEnvironmentVariable("AZURE_DEVOPS_PAT")
            ?? Environment.GetEnvironmentVariable("AzureDevOps__PersonalAccessToken");
    }
});
builder.Services.AddHttpClient<AzureDevOpsLatestPipelineService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddScoped<AIInputService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<CBTService>();
builder.Services.AddSingleton<ActivityCatalogService>();
builder.Services.AddScoped<CheckInService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<DevicePushTokenService>();
builder.Services.AddScoped<PushNotificationService>();
builder.Services.AddScoped<AssistantWriteService>();
builder.Services.AddHttpClient<ExpoPushSender>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
    client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
});
builder.Services.AddScoped<POS.Application.Services.PhoneUnlock.PhoneUnlockService>();
builder.Services.AddScoped<POS.Application.Services.PhoneLock.PhoneLockWave2Service>();
builder.Services.AddScoped<POS.Application.Services.PhoneLock.PhoneLockService>();
builder.Services.Configure<AnchorApiOptions>(options =>
{
    builder.Configuration.GetSection(AnchorApiOptions.SectionName).Bind(options);
    if (string.IsNullOrWhiteSpace(options.Key))
    {
        options.Key = Environment.GetEnvironmentVariable("ANCHOR_API_KEY")
            ?? Environment.GetEnvironmentVariable("AnchorApi__Key");
    }
});
builder.Services.Configure<OpenAiOptions>(options =>
{
    builder.Configuration.GetSection(OpenAiOptions.SectionName).Bind(options);
    if (string.IsNullOrWhiteSpace(options.ApiKey))
    {
        options.ApiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
            ?? Environment.GetEnvironmentVariable("OpenAI__ApiKey");
    }
});
builder.Services.AddHttpClient<ILanguageModelClient, OpenAiCompatibleClient>();
builder.Services.AddScoped<ExecutionService>();
builder.Services.AddScoped<POS.Application.Services.Morning.MorningModeService>();
builder.Services.AddScoped<POS.Application.Services.Night.NightModeService>();
builder.Services.AddScoped<POS.Application.Services.Motivation.MotivationClipService>();
builder.Services.AddScoped<POS.Application.Services.Motivation.MotivationClipDownloadService>();
builder.Services.AddScoped<POS.Application.Services.Gym.GymVideoService>();
builder.Services.AddScoped<POS.Application.Services.UrgeRescue.UrgeRescueService>();
builder.Services.AddScoped<POS.Application.Services.LockScreen.LockScreenQuoteService>();
builder.Services.AddScoped<POS.Application.Services.Steps.StepsService>();
builder.Services.AddScoped<POS.Application.Services.Prep.PrepItemService>();
builder.Services.AddScoped<POS.Application.Services.Routine.RoutineSettingsService>();
builder.Services.AddSingleton<POS.Api.Services.AppReleaseService>();
builder.Services.AddSingleton<POS.Api.Services.DesktopReleaseService>();
builder.Services.AddSingleton<POS.Api.Services.DesktopShellStore>();
builder.Services.AddSingleton<POS.Api.Services.DesktopPinsStore>();
builder.Services.Configure<POS.Application.Configuration.DesktopDeviceOptions>(options =>
{
    builder.Configuration.GetSection(POS.Application.Configuration.DesktopDeviceOptions.SectionName).Bind(options);
    if (string.IsNullOrWhiteSpace(options.Key))
    {
        options.Key = Environment.GetEnvironmentVariable("DESKTOP_DEVICE_KEY")
            ?? Environment.GetEnvironmentVariable("DesktopDevice__Key");
    }
});

// Register database seeder
builder.Services.AddScoped<DataSeeder>();

// Configure database settings
builder.Services.Configure<DatabaseSettings>(
    builder.Configuration.GetSection("Database"));

// Configure API behavior
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errorDetails = context.ModelState
            .Where(x => x.Value?.Errors.Count > 0)
            .SelectMany(x => x.Value!.Errors.Select(error => new POS.Shared.Results.ErrorDetail
            {
                Field = x.Key,
                Message = error.ErrorMessage
            }))
            .ToList();

        var response = POS.Shared.Results.ApiResponse.ErrorResponse("Validation failed", errorDetails);
        return new BadRequestObjectResult(response);
    };
});

// Configure CORS for mobile app
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            // In development, allow all origins for mobile device testing
            policy.AllowAnyOrigin()
                  .AllowAnyMethod()
                  .AllowAnyHeader();
        }
        else
        {
            // In production, allow all origins for mobile app access
            // Production server: http://185.193.66.50:31247
            // Expo Go uses dynamic IPs and various origins depending on device and network
            // This is acceptable for mobile API access (no browser-based attacks)
            // Consider adding rate limiting and authentication for additional security
            policy.AllowAnyOrigin()
                  .AllowAnyMethod()
                  .AllowAnyHeader();
            
            // Alternative: Use specific origins (more secure but may break on some networks)
            // Uncomment and configure if you want to restrict origins:
            // policy.WithOrigins(
            //     "http://localhost:8081",
            //     "http://localhost:19006",
            //     "exp://localhost:8081",
            //     "exp://localhost:19006"
            //   )
            //   .AllowAnyMethod()
            //   .AllowAnyHeader()
            //   .SetIsOriginAllowed(origin => 
            //       origin.Contains("exp://") ||
            //       origin.Contains("192.168.") ||
            //       origin.Contains("10.0."));
        }
    });
});

// Configure Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Personal Operating System API",
        Version = "v1",
        Description = @"
RESTful API for Personal Operating System (POS) mobile app.

This API provides full CRUD operations for all data entities including:
- Better Items (daily focus items)
- Tasks (execution items)
- Schedule Blocks (time management)
- Discipline Entries (habit tracking)
- Diet Entries (diet compliance)
- Income Entries (money tracking)
- Deadlines (commitment tracking)
- Weekly Reviews (reflection)
- CBT Entries (cognitive behavioral therapy)
- Notifications (app notifications)
- Phone Unlock Entries (unlock tracking)

All endpoints return standardized ApiResponse<T> format.
Date parameters should be in YYYY-MM-DD format.

Assistant / external callers: send header X-Anchor-Key when AnchorApi:RequireKey is true (default false). Endpoints under /api/assistant and POST /api/notifications/push require it when RequireKey is on and the key is configured. When AnchorApi:ProtectAllWrites is true (default), all mutating /api routes require it except health and app release.
        ",
        Contact = new OpenApiContact
        {
            Name = "POS API Support",
            Email = "support@pos-api.com"
        },
        License = new OpenApiLicense
        {
            Name = "Proprietary",
            Url = new Uri("https://example.com/license")
        }
    });
    
    // Add server definitions for different environments
    c.AddServer(new OpenApiServer
    {
        Url = "http://185.193.66.50:31247",
        Description = "Production server"
    });
    c.AddServer(new OpenApiServer
    {
        Url = "http://localhost:5000",
        Description = "Development server (local)"
    });

    c.AddSecurityDefinition("AnchorApiKey", new OpenApiSecurityScheme
    {
        Description = "Shared Anchor API key. Example: X-Anchor-Key: {key}",
        Name = AnchorApiOptions.HeaderName,
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "AnchorApiKey"
                }
            },
            Array.Empty<string>()
        }
    });
    
    // Include XML comments from API project
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        c.IncludeXmlComments(xmlPath);
    }
    
    // Include XML comments from Application layer (for DTOs)
    var applicationXmlFile = "POS.Application.xml";
    var applicationXmlPath = Path.Combine(AppContext.BaseDirectory, applicationXmlFile);
    if (File.Exists(applicationXmlPath))
    {
        c.IncludeXmlComments(applicationXmlPath);
    }
    
    // Enable annotations for better Swagger generation (allows [SwaggerOperation], [SwaggerResponse], etc.)
    c.EnableAnnotations();
    
    // Show required properties first in Swagger UI
    c.SupportNonNullableReferenceTypes();
    
    // Use fully qualified type names for schema IDs to avoid conflicts between types with same name in different namespaces
    c.CustomSchemaIds(type => type.FullName?.Replace("+", ".") ?? type.Name);
    
    // Group endpoints by controller name (tags)
    c.TagActionsBy(api => new[] { api.GroupName ?? api.ActionDescriptor.RouteValues["controller"] ?? "Default" });
    c.DocInclusionPredicate((name, api) => true);
});

var app = builder.Build();

// Configure the HTTP request pipeline
// Enable Swagger based on configuration (default: enabled in Development, can be enabled in Production via config)
var enableSwagger = builder.Configuration.GetValue<bool>("EnableSwagger", true);
if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "POS API v1");
        c.RoutePrefix = "swagger"; // Swagger UI at /swagger
        c.DocumentTitle = "POS API Documentation";
        c.DefaultModelsExpandDepth(-1); // Hide schemas by default
        c.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.List); // Expand endpoints list
        c.EnableDeepLinking();
        c.EnableFilter();
        c.ShowExtensions();
        c.EnableValidator();
        // Enable network access - use relative paths so it works with IP addresses
        c.ConfigObject.Urls = new[] { new Swashbuckle.AspNetCore.SwaggerUI.UrlDescriptor { Name = "POS API v1", Url = "/swagger/v1/swagger.json" } };
    });
}

// Use Serilog request logging
app.UseSerilogRequestLogging();

// Use exception handling middleware (must be early in pipeline)
app.UseMiddleware<ExceptionHandlingMiddleware>();

// HTTPS redirection disabled - service is HTTP-only (NodePort 31247)
// If HTTPS is needed in the future, configure it at the Kubernetes Ingress/LoadBalancer level
// if (!app.Environment.IsDevelopment())
// {
//     app.UseHttpsRedirection();
// }

// Use CORS
app.UseCors();

// Shared API key for assistant writes (+ optional all writes)
app.UseMiddleware<AnchorApiKeyMiddleware>();
app.UseMiddleware<POS.Api.Middleware.DesktopDeviceKeyMiddleware>();

// Map controllers
app.MapControllers();

// Migrate legacy task documents (idempotent)
try
{
    using var migrationScope = app.Services.CreateScope();
    var taskService = migrationScope.ServiceProvider.GetRequiredService<TaskService>();
    var migrationLogger = migrationScope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    await taskService.MigrateLegacyStatusesAsync();
    migrationLogger.LogInformation("Task status migration completed.");
}
catch (Exception ex)
{
    var migrationLogger = app.Services.GetRequiredService<ILogger<Program>>();
    migrationLogger.LogWarning(ex, "Task status migration failed. Application will continue.");
}

// Unify morning/evening schedule definitions with immersive routines (idempotent)
try
{
    using var routineScope = app.Services.CreateScope();
    var routineMigrator = routineScope.ServiceProvider
        .GetRequiredService<POS.Application.Services.Schedule.RoutineUnificationMigrator>();
    var routineLogger = routineScope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    await routineMigrator.MigrateAsync();
    routineLogger.LogInformation("Routine unification migration completed.");
}
catch (Exception ex)
{
    var routineLogger = app.Services.GetRequiredService<ILogger<Program>>();
    routineLogger.LogWarning(ex, "Routine unification migration failed. Application will continue.");
}

// Seed lock-screen quotes when the store is empty. Independent of AutoSeedOnStartup (no wipe).
try
{
    using var quoteScope = app.Services.CreateScope();
    var quoteService = quoteScope.ServiceProvider
        .GetRequiredService<POS.Application.Services.LockScreen.LockScreenQuoteService>();
    var quoteLogger = quoteScope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    await quoteService.EnsureSeedAsync(POS.Core.Constants.AppConstants.DefaultUserId);
    quoteLogger.LogInformation("Lock-screen quote seed check completed.");
}
catch (Exception ex)
{
    var quoteLogger = app.Services.GetRequiredService<ILogger<Program>>();
    quoteLogger.LogWarning(ex, "Lock-screen quote seed failed. Application will continue.");
}

// Auto-seed database on startup if enabled and database doesn't exist
try
{
    using var scope = app.Services.CreateScope();
    var seeder = scope.ServiceProvider.GetRequiredService<DataSeeder>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    
    // Read auto-seed configuration
    var databaseSettings = configuration.GetSection("Database").Get<DatabaseSettings>();
    var autoSeedEnabled = databaseSettings?.AutoSeedOnStartup ?? false;
    
    if (!autoSeedEnabled)
    {
        logger.LogInformation("Auto-seeding is disabled in configuration. Skipping auto-seed.");
    }
        else
        {
            // Check if database is already seeded
            var isSeeded = await seeder.IsSeededAsync();
            
            if (isSeeded)
            {
                logger.LogInformation("Database is already seeded with valid data. Skipping auto-seed.");
            }
            else
            {
                // Check if collections exist but are empty, or have old data
                var hasEmptyCollections = await seeder.HasEmptyCollectionsAsync();
                var hasOldData = await seeder.HasOldDataAsync();
                
                if (hasEmptyCollections)
                {
                    logger.LogInformation("Database exists but collections are empty. Seeding with initial data...");
                    // Seed without deleting (collections are already empty)
                    await seeder.SeedAsync(deleteExisting: false);
                }
                else if (hasOldData)
                {
                    logger.LogInformation("Database has old/invalid data. Cleaning and reseeding...");
                    // Delete old data and seed fresh
                    if (app.Environment.IsDevelopment())
                    {
                        // In development, clean all collections
                        await seeder.DeleteAllCollectionsAsync();
                        await seeder.SeedAsync();
                    }
                    else
                    {
                        // In production, delete user data and reseed
                        await seeder.SeedAsync(deleteExisting: true);
                    }
                }
                else
                {
                    logger.LogInformation("Database is not seeded. Starting auto-seeding...");
                    
                    // In development, clean all collections first to remove old structure data
                    // In production, just seed without deleting (safer)
                    if (app.Environment.IsDevelopment())
                    {
                        logger.LogInformation("Development mode: Cleaning all collections before seeding...");
                        await seeder.DeleteAllCollectionsAsync();
                        // Seed with deleteExisting=true (default) since we already deleted
                        await seeder.SeedAsync();
                    }
                    else
                    {
                        logger.LogInformation("Production mode: Seeding without deleting existing data...");
                        // Seed without deleting existing data in production
                        await seeder.SeedAsync(deleteExisting: false);
                    }
                }
                
                logger.LogInformation("Database auto-seeding completed successfully. Set 'Database:AutoSeedOnStartup' to false to disable.");
            }
        }
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "Error during auto-seeding on startup. Application will continue without seeded data.");
    // Don't throw - allow app to start even if seeding fails
}

app.Run();
