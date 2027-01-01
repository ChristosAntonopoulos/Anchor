using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;
using POS.Core.Entities;
using POS.Core.Entities.AIBrief;
using POS.Core.Entities.BetterToday;
using POS.Core.Entities.CBT;
using POS.Core.Entities.Deadlines;
using POS.Core.Entities.Diet;
using POS.Core.Entities.Notes;
using POS.Core.Entities.Discipline;
using POS.Core.Entities.Meals;
using POS.Core.Entities.Money;
using POS.Core.Entities.Schedule;
using POS.Core.Entities.WeeklyReview;
using TaskEntity = POS.Core.Entities.Tasks.Task;
using POS.Core.Repositories;
using POS.Infrastructure.Repositories;

namespace POS.Infrastructure.Data;

/// <summary>
/// MongoDB configuration and setup
/// </summary>
public static class MongoDbConfiguration
{
    private static bool _conventionsRegistered;

    static MongoDbConfiguration()
    {
        RegisterBsonConventions();
    }

    /// <summary>
    /// Botsystem data.save adds metadata (e.g. botRunId) not mapped on POS entities.
    /// </summary>
    private static void RegisterBsonConventions()
    {
        if (_conventionsRegistered)
            return;

        var pack = new ConventionPack { new IgnoreExtraElementsConvention(true) };
        ConventionRegistry.Register("PosIgnoreExtraElements", pack, _ => true);

        // Botsystem data.save adds botRunId/createdUtc — ensure intake collections ignore extras
        RegisterIgnoreExtraElements<BehavioralActivity>();
        RegisterIgnoreExtraElements<MoodEntry>();
        RegisterIgnoreExtraElements<CBTEntry>();
        RegisterIgnoreExtraElements<TaskEntity>();
        RegisterIgnoreExtraElements<ScheduleBlockInstance>();
        RegisterIgnoreExtraElements<Deadline>();

        _conventionsRegistered = true;
    }

    private static void RegisterIgnoreExtraElements<T>()
    {
        if (BsonClassMap.IsClassMapRegistered(typeof(T)))
            return;

        BsonClassMap.RegisterClassMap<T>(cm =>
        {
            cm.AutoMap();
            cm.SetIgnoreExtraElements(true);
        });
    }

    public static IServiceCollection AddMongoDb(
        this IServiceCollection services,
        IConfiguration configuration) =>
        AddMongoDbCore(services, configuration, contextAsSingleton: false);

    /// <summary>
    /// Same as <see cref="AddMongoDb"/> but registers <see cref="MongoDbContext"/> as a singleton
    /// for long-running worker hosts (no HTTP request scope).
    /// </summary>
    public static IServiceCollection AddMongoDbForWorker(
        this IServiceCollection services,
        IConfiguration configuration) =>
        AddMongoDbCore(services, configuration, contextAsSingleton: true);

    private static IServiceCollection AddMongoDbCore(
        IServiceCollection services,
        IConfiguration configuration,
        bool contextAsSingleton)
    {
        var connectionString = NormalizeConnectionString(
            configuration.GetConnectionString("MongoDb") ?? "mongodb://127.0.0.1:27017");
        var databaseName = configuration["MongoDb:DatabaseName"] ?? "pos";
        var startupMaxWaitSeconds = int.TryParse(configuration["MongoDb:StartupMaxWaitSeconds"], out var maxWait)
            ? maxWait
            : 0;

        if (startupMaxWaitSeconds > 0)
            WaitForMongo(connectionString, startupMaxWaitSeconds);

        var client = new MongoClient(connectionString);
        var database = client.GetDatabase(databaseName);

        services.AddSingleton<IMongoDatabase>(database);
        if (contextAsSingleton)
            services.AddSingleton<MongoDbContext>();
        else
            services.AddScoped<MongoDbContext>();

        RegisterRepositories(services, database);
        CreateIndexes(database);

        return services;
    }

    private static void RegisterRepositories(IServiceCollection services, IMongoDatabase database)
    {
        // Core repositories
        services.AddScoped<IRepository<User>>(sp =>
            new MongoRepository<User>(database.GetCollection<User>("users")));
        services.AddScoped<IRepository<Day>>(sp =>
            new MongoRepository<Day>(database.GetCollection<Day>("days")));
        services.AddScoped<IRepository<AIJobRun>>(sp =>
            new MongoRepository<AIJobRun>(database.GetCollection<AIJobRun>("aiJobRuns")));

        // BetterToday
        services.AddScoped<IRepository<BetterItem>>(sp =>
            new MongoRepository<BetterItem>(database.GetCollection<BetterItem>("betterItems")));

        // Tasks
        services.AddScoped<IRepository<POS.Core.Entities.Tasks.Task>>(sp =>
            new MongoRepository<POS.Core.Entities.Tasks.Task>(database.GetCollection<POS.Core.Entities.Tasks.Task>("tasks")));

        // Discipline
        services.AddScoped<IDayAnchoredRepository<DisciplineEntry>>(sp =>
            new DayAnchoredRepository<DisciplineEntry>(database.GetCollection<DisciplineEntry>("disciplineEntries")));

        // Diet
        services.AddScoped<IDayAnchoredRepository<DietEntry>>(sp =>
            new DayAnchoredRepository<DietEntry>(database.GetCollection<DietEntry>("dietEntries")));

        // Schedule
        services.AddScoped<IRepository<ScheduleBlockInstance>>(sp =>
            new MongoRepository<ScheduleBlockInstance>(database.GetCollection<ScheduleBlockInstance>("scheduleBlockInstances")));
        services.AddScoped<IRepository<ScheduleBlockDefinition>>(sp =>
            new MongoRepository<ScheduleBlockDefinition>(database.GetCollection<ScheduleBlockDefinition>("scheduleBlockDefinitions")));

        // Money
        services.AddScoped<IRepository<IncomeEntry>>(sp =>
            new MongoRepository<IncomeEntry>(database.GetCollection<IncomeEntry>("incomeEntries")));
        services.AddScoped<IRepository<WalletSpend>>(sp =>
            new MongoRepository<WalletSpend>(database.GetCollection<WalletSpend>("walletSpends")));

        // Deadlines
        services.AddScoped<IRepository<Deadline>>(sp =>
            new MongoRepository<Deadline>(database.GetCollection<Deadline>("deadlines")));

        // Notes
        services.AddScoped<IRepository<Note>>(sp =>
            new MongoRepository<Note>(database.GetCollection<Note>("notes")));

        // Weekly Review
        services.AddScoped<IRepository<WeeklyReview>>(sp =>
            new MongoRepository<WeeklyReview>(database.GetCollection<WeeklyReview>("weeklyReviews")));

        // AI Brief (written by BotSystem's day-start bot)
        services.AddScoped<IDayAnchoredRepository<POS.Core.Entities.AIBrief.DayStartPlan>>(sp =>
            new DayAnchoredRepository<POS.Core.Entities.AIBrief.DayStartPlan>(
                database.GetCollection<POS.Core.Entities.AIBrief.DayStartPlan>("dayStartPlans")));

        // Meals
        services.AddScoped<IRepository<FoodProfile>>(sp =>
            new MongoRepository<FoodProfile>(database.GetCollection<FoodProfile>("mealFoodProfiles")));
        services.AddScoped<IRepository<Ingredient>>(sp =>
            new MongoRepository<Ingredient>(database.GetCollection<Ingredient>("mealIngredients")));
        services.AddScoped<IRepository<InventoryBatch>>(sp =>
            new MongoRepository<InventoryBatch>(database.GetCollection<InventoryBatch>("mealInventoryBatches")));
        services.AddScoped<IRepository<InventoryMovement>>(sp =>
            new MongoRepository<InventoryMovement>(database.GetCollection<InventoryMovement>("mealInventoryMovements")));
        services.AddScoped<IRepository<RecipeVersion>>(sp =>
            new MongoRepository<RecipeVersion>(database.GetCollection<RecipeVersion>("mealRecipeVersions")));
        services.AddScoped<IRepository<MealPlan>>(sp =>
            new MongoRepository<MealPlan>(database.GetCollection<MealPlan>("mealPlans")));
        services.AddScoped<IRepository<ShoppingTrip>>(sp =>
            new MongoRepository<ShoppingTrip>(database.GetCollection<ShoppingTrip>("mealShoppingTrips")));
        services.AddScoped<IRepository<CookEvent>>(sp =>
            new MongoRepository<CookEvent>(database.GetCollection<CookEvent>("mealCookEvents")));
        services.AddScoped<IRepository<PreferenceMemory>>(sp =>
            new MongoRepository<PreferenceMemory>(database.GetCollection<PreferenceMemory>("mealPreferenceMemories")));
    }

    private static void CreateIndexes(IMongoDatabase database)
    {
        // User indexes
        var usersCollection = database.GetCollection<User>("users");
        usersCollection.Indexes.CreateOne(
            new CreateIndexModel<User>(Builders<User>.IndexKeys.Ascending(x => x.UserId)));

        // Day indexes - compound index on UserId and Date
        var daysCollection = database.GetCollection<Day>("days");
        daysCollection.Indexes.CreateOne(
            new CreateIndexModel<Day>(
                Builders<Day>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.Date),
                new CreateIndexOptions { Unique = true }));

        // AIJobRun indexes
        var aiJobRunsCollection = database.GetCollection<AIJobRun>("aiJobRuns");
        aiJobRunsCollection.Indexes.CreateOne(
            new CreateIndexModel<AIJobRun>(
                Builders<AIJobRun>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.JobType).Descending(x => x.StartedAt)));

        // AIInput indexes - for worker polling
        var aiInputsCollection = database.GetCollection<POS.Core.Entities.AIInput.AIInput>("aiInputs");
        aiInputsCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.AIInput.AIInput>(
                Builders<POS.Core.Entities.AIInput.AIInput>.IndexKeys.Ascending(x => x.Status).Ascending(x => x.CreatedAt)));

        // BetterItems indexes - compound index on UserId and Date
        var betterItemsCollection = database.GetCollection<POS.Core.Entities.BetterToday.BetterItem>("betterItems");
        betterItemsCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.BetterToday.BetterItem>(
                Builders<POS.Core.Entities.BetterToday.BetterItem>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.Date)));

        // Tasks indexes - focus + inbox queries
        var tasksCollection = database.GetCollection<POS.Core.Entities.Tasks.Task>("tasks");
        tasksCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Tasks.Task>(
                Builders<POS.Core.Entities.Tasks.Task>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.Date)));
        tasksCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Tasks.Task>(
                Builders<POS.Core.Entities.Tasks.Task>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.Status)
                    .Ascending(x => x.PlannedDate)));

        // DisciplineEntries indexes - compound unique index on UserId and Date
        var disciplineEntriesCollection = database.GetCollection<POS.Core.Entities.Discipline.DisciplineEntry>("disciplineEntries");
        disciplineEntriesCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Discipline.DisciplineEntry>(
                Builders<POS.Core.Entities.Discipline.DisciplineEntry>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.Date),
                new CreateIndexOptions { Unique = true }));

        // DietEntries indexes - compound unique index on UserId and Date
        var dietEntriesCollection = database.GetCollection<POS.Core.Entities.Diet.DietEntry>("dietEntries");
        dietEntriesCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Diet.DietEntry>(
                Builders<POS.Core.Entities.Diet.DietEntry>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.Date),
                new CreateIndexOptions { Unique = true }));

        // ScheduleBlockInstances indexes - compound index on UserId and Date
        var scheduleBlockInstancesCollection = database.GetCollection<POS.Core.Entities.Schedule.ScheduleBlockInstance>("scheduleBlockInstances");
        scheduleBlockInstancesCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Schedule.ScheduleBlockInstance>(
                Builders<POS.Core.Entities.Schedule.ScheduleBlockInstance>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.Date)));

        var morningSessions = database.GetCollection<POS.Core.Entities.Morning.MorningModeSession>("morningModeSessions");
        morningSessions.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Morning.MorningModeSession>(
                Builders<POS.Core.Entities.Morning.MorningModeSession>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.LocalDate),
                new CreateIndexOptions { Unique = true }));

        var nightSessions = database.GetCollection<POS.Core.Entities.Night.NightModeSession>("nightModeSessions");
        nightSessions.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Night.NightModeSession>(
                Builders<POS.Core.Entities.Night.NightModeSession>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.LocalDate),
                new CreateIndexOptions { Unique = true }));

        // WeeklyReviews indexes - compound unique index on UserId and WeekId
        var weeklyReviewsCollection = database.GetCollection<POS.Core.Entities.WeeklyReview.WeeklyReview>("weeklyReviews");
        weeklyReviewsCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.WeeklyReview.WeeklyReview>(
                Builders<POS.Core.Entities.WeeklyReview.WeeklyReview>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.WeekId),
                new CreateIndexOptions { Unique = true }));

        // Deadlines indexes - compound index on UserId and DueDate
        var deadlinesCollection = database.GetCollection<POS.Core.Entities.Deadlines.Deadline>("deadlines");
        deadlinesCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Deadlines.Deadline>(
                Builders<POS.Core.Entities.Deadlines.Deadline>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.DueDate)));

        // Notes indexes — list by date / source / linked task
        var notesCollection = database.GetCollection<Note>("notes");
        notesCollection.Indexes.CreateOne(
            new CreateIndexModel<Note>(
                Builders<Note>.IndexKeys.Ascending(x => x.UserId).Descending(x => x.LocalDate)));
        notesCollection.Indexes.CreateOne(
            new CreateIndexModel<Note>(
                Builders<Note>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.Source).Descending(x => x.LocalDate)));
        notesCollection.Indexes.CreateOne(
            new CreateIndexModel<Note>(
                Builders<Note>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.LinkedTaskId)));

        // IncomeEntries indexes - compound index on UserId and Date (descending for recent first)
        var incomeEntriesCollection = database.GetCollection<POS.Core.Entities.Money.IncomeEntry>("incomeEntries");
        incomeEntriesCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Money.IncomeEntry>(
                Builders<POS.Core.Entities.Money.IncomeEntry>.IndexKeys.Ascending(x => x.UserId).Descending(x => x.Date)));

        var walletSpendsCollection = database.GetCollection<POS.Core.Entities.Money.WalletSpend>("walletSpends");
        walletSpendsCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Money.WalletSpend>(
                Builders<POS.Core.Entities.Money.WalletSpend>.IndexKeys.Ascending(x => x.UserId).Descending(x => x.Date)));
        walletSpendsCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Money.WalletSpend>(
                Builders<POS.Core.Entities.Money.WalletSpend>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.SourceNotificationId),
                new CreateIndexOptions { Unique = true }));
        walletSpendsCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Money.WalletSpend>(
                Builders<POS.Core.Entities.Money.WalletSpend>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.CategoryId)));

        var moneyCategoriesCollection = database.GetCollection<POS.Core.Entities.Money.MoneyCategory>("moneyCategories");
        moneyCategoriesCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Money.MoneyCategory>(
                Builders<POS.Core.Entities.Money.MoneyCategory>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.SortOrder)));

        var merchantRulesCollection = database.GetCollection<POS.Core.Entities.Money.MerchantRule>("merchantRules");
        merchantRulesCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Money.MerchantRule>(
                Builders<POS.Core.Entities.Money.MerchantRule>.IndexKeys.Ascending(x => x.UserId).Ascending(x => x.Pattern),
                new CreateIndexOptions { Unique = true }));

        var envelopeAssignmentsCollection = database.GetCollection<POS.Core.Entities.Money.EnvelopeAssignment>("envelopeAssignments");
        envelopeAssignmentsCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Money.EnvelopeAssignment>(
                Builders<POS.Core.Entities.Money.EnvelopeAssignment>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.Month)
                    .Ascending(x => x.CategoryId),
                new CreateIndexOptions { Unique = true }));

        // DayStartPlans indexes - compound unique index on UserId and Date
        var dayStartPlansCollection = database.GetCollection<POS.Core.Entities.AIBrief.DayStartPlan>("dayStartPlans");
        dayStartPlansCollection.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.AIBrief.DayStartPlan>(
                Builders<POS.Core.Entities.AIBrief.DayStartPlan>.IndexKeys.Ascending(x => x.UserId).Descending(x => x.Date),
                new CreateIndexOptions { Unique = true }));

        var phoneLockConfigs = database.GetCollection<POS.Core.Entities.PhoneLock.PhoneLockConfig>("phoneLockConfigs");
        phoneLockConfigs.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.PhoneLockConfig>(
                Builders<POS.Core.Entities.PhoneLock.PhoneLockConfig>.IndexKeys.Ascending(x => x.UserId),
                new CreateIndexOptions { Unique = true }));

        var onTrackCheckIns = database.GetCollection<POS.Core.Entities.PhoneLock.OnTrackCheckIn>("onTrackCheckIns");
        onTrackCheckIns.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.OnTrackCheckIn>(
                Builders<POS.Core.Entities.PhoneLock.OnTrackCheckIn>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.LocalDate)
                    .Descending(x => x.AnsweredAtUtc)));
        onTrackCheckIns.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.OnTrackCheckIn>(
                Builders<POS.Core.Entities.PhoneLock.OnTrackCheckIn>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.PromptId),
                new CreateIndexOptions { Unique = true }));

        var appUsageDays = database.GetCollection<POS.Core.Entities.PhoneLock.AppUsageDay>("appUsageDays");
        // Drop legacy unique (userId, localDate) so per-device rows can coexist. Ignore if absent.
        try
        {
            appUsageDays.Indexes.DropOne("UserId_1_LocalDate_1");
        }
        catch
        {
            // Index may already be the per-device shape or named differently.
        }

        appUsageDays.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.AppUsageDay>(
                Builders<POS.Core.Entities.PhoneLock.AppUsageDay>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.LocalDate)
                    .Ascending(x => x.DeviceId),
                new CreateIndexOptions { Unique = true, Name = "UserId_1_LocalDate_1_DeviceId_1" }));

        var phoneLockKeys = database.GetCollection<POS.Core.Entities.PhoneLock.PhoneLockKey>("phoneLockKeys");
        phoneLockKeys.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.PhoneLockKey>(
                Builders<POS.Core.Entities.PhoneLock.PhoneLockKey>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.Token),
                new CreateIndexOptions { Unique = true }));

        var phoneLockPending = database.GetCollection<POS.Core.Entities.PhoneLock.PhoneLockPendingChange>("phoneLockPendingChanges");
        phoneLockPending.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.PhoneLockPendingChange>(
                Builders<POS.Core.Entities.PhoneLock.PhoneLockPendingChange>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.Status)
                    .Ascending(x => x.AppliesAtUtc)));

        var phoneLockPassLogs = database.GetCollection<POS.Core.Entities.PhoneLock.PhoneLockEmergencyPassLog>("phoneLockEmergencyPassLogs");
        phoneLockPassLogs.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.PhoneLockEmergencyPassLog>(
                Builders<POS.Core.Entities.PhoneLock.PhoneLockEmergencyPassLog>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.WeekKey)));

        var phoneLockFocus = database.GetCollection<POS.Core.Entities.PhoneLock.PhoneLockFocusSession>("phoneLockFocusSessions");
        phoneLockFocus.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.PhoneLockFocusSession>(
                Builders<POS.Core.Entities.PhoneLock.PhoneLockFocusSession>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Descending(x => x.StartedAtUtc)));

        var phoneLockCounters = database.GetCollection<POS.Core.Entities.PhoneLock.PhoneLockDailyCounters>("phoneLockDailyCounters");
        phoneLockCounters.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.PhoneLockDailyCounters>(
                Builders<POS.Core.Entities.PhoneLock.PhoneLockDailyCounters>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.LocalDate),
                new CreateIndexOptions { Unique = true }));

        var phoneLockConsequences = database.GetCollection<POS.Core.Entities.PhoneLock.PhoneLockConsequenceDay>("phoneLockConsequenceDays");
        phoneLockConsequences.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.PhoneLockConsequenceDay>(
                Builders<POS.Core.Entities.PhoneLock.PhoneLockConsequenceDay>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.LocalDate),
                new CreateIndexOptions { Unique = true }));

        var phoneLockEvents = database.GetCollection<POS.Core.Entities.PhoneLock.PhoneLockEventLog>("phoneLockEventLogs");
        phoneLockEvents.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.PhoneLockEventLog>(
                Builders<POS.Core.Entities.PhoneLock.PhoneLockEventLog>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Descending(x => x.AtUtc)));

        var phoneLockOverrides = database.GetCollection<POS.Core.Entities.PhoneLock.PhoneLockOverrideLog>("phoneLockOverrideLogs");
        phoneLockOverrides.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.PhoneLock.PhoneLockOverrideLog>(
                Builders<POS.Core.Entities.PhoneLock.PhoneLockOverrideLog>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Descending(x => x.AtUtc)));

        var motivationClips = database.GetCollection<POS.Core.Entities.Motivation.MotivationClip>("motivationClips");
        motivationClips.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Motivation.MotivationClip>(
                Builders<POS.Core.Entities.Motivation.MotivationClip>.IndexKeys.Ascending(x => x.SourceUrl)));
        motivationClips.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Motivation.MotivationClip>(
                Builders<POS.Core.Entities.Motivation.MotivationClip>.IndexKeys.Ascending(x => x.Order)));

        var motivationSettings = database.GetCollection<POS.Core.Entities.Motivation.MotivationSettings>("motivationSettings");
        motivationSettings.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Motivation.MotivationSettings>(
                Builders<POS.Core.Entities.Motivation.MotivationSettings>.IndexKeys.Ascending(x => x.UserId),
                new CreateIndexOptions { Unique = true }));

        var gymVideos = database.GetCollection<POS.Core.Entities.Gym.GymVideo>("gymVideos");
        gymVideos.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Gym.GymVideo>(
                Builders<POS.Core.Entities.Gym.GymVideo>.IndexKeys.Descending(x => x.CreatedAt)));
        gymVideos.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Gym.GymVideo>(
                Builders<POS.Core.Entities.Gym.GymVideo>.IndexKeys.Ascending(x => x.Category)));

        var routineSettings = database.GetCollection<POS.Core.Entities.Routine.RoutineSettings>("routineSettings");
        routineSettings.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Routine.RoutineSettings>(
                Builders<POS.Core.Entities.Routine.RoutineSettings>.IndexKeys.Ascending(x => x.UserId),
                new CreateIndexOptions { Unique = true }));

        var prepItems = database.GetCollection<POS.Core.Entities.Prep.PrepItem>("prepItems");
        prepItems.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Prep.PrepItem>(
                Builders<POS.Core.Entities.Prep.PrepItem>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.Order)));

        var prepDays = database.GetCollection<POS.Core.Entities.Prep.PrepDayState>("prepDayStates");
        prepDays.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Prep.PrepDayState>(
                Builders<POS.Core.Entities.Prep.PrepDayState>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.LocalDate),
                new CreateIndexOptions { Unique = true }));

        var urgeRescueSettings = database.GetCollection<POS.Core.Entities.UrgeRescue.UrgeRescueSettings>("urgeRescueSettings");
        urgeRescueSettings.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.UrgeRescue.UrgeRescueSettings>(
                Builders<POS.Core.Entities.UrgeRescue.UrgeRescueSettings>.IndexKeys.Ascending(x => x.UserId),
                new CreateIndexOptions { Unique = true }));

        var lockScreenQuotes = database.GetCollection<POS.Core.Entities.LockScreen.LockScreenQuote>("lockScreenQuotes");
        lockScreenQuotes.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.LockScreen.LockScreenQuote>(
                Builders<POS.Core.Entities.LockScreen.LockScreenQuote>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.Order)));

        var lockScreenSettings = database.GetCollection<POS.Core.Entities.LockScreen.LockScreenSettings>("lockScreenSettings");
        lockScreenSettings.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.LockScreen.LockScreenSettings>(
                Builders<POS.Core.Entities.LockScreen.LockScreenSettings>.IndexKeys.Ascending(x => x.UserId),
                new CreateIndexOptions { Unique = true }));

        var dailySteps = database.GetCollection<POS.Core.Entities.Steps.DailyStep>("dailySteps");
        dailySteps.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Steps.DailyStep>(
                Builders<POS.Core.Entities.Steps.DailyStep>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.LocalDate),
                new CreateIndexOptions { Unique = true }));

        var stepsSettings = database.GetCollection<POS.Core.Entities.Steps.StepsSettings>("stepsSettings");
        stepsSettings.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.Steps.StepsSettings>(
                Builders<POS.Core.Entities.Steps.StepsSettings>.IndexKeys.Ascending(x => x.UserId),
                new CreateIndexOptions { Unique = true }));

        var urgeRescueWins = database.GetCollection<POS.Core.Entities.UrgeRescue.UrgeRescueWin>("urgeRescueWins");
        urgeRescueWins.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.UrgeRescue.UrgeRescueWin>(
                Builders<POS.Core.Entities.UrgeRescue.UrgeRescueWin>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Descending(x => x.CreatedAt)));
        urgeRescueWins.Indexes.CreateOne(
            new CreateIndexModel<POS.Core.Entities.UrgeRescue.UrgeRescueWin>(
                Builders<POS.Core.Entities.UrgeRescue.UrgeRescueWin>.IndexKeys
                    .Ascending(x => x.UserId)
                    .Ascending(x => x.LocalDate)));
    }

    /// <summary>
    /// Prefer IPv4 on Windows where localhost may resolve to ::1 while Mongo listens on 127.0.0.1 only.
    /// </summary>
    internal static string NormalizeConnectionString(string connectionString) =>
        connectionString.Replace("localhost", "127.0.0.1", StringComparison.OrdinalIgnoreCase);

    private static string MaskConnectionString(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return "(empty)";
        var at = connectionString.IndexOf('@');
        if (at > 0 && connectionString.StartsWith("mongodb://", StringComparison.OrdinalIgnoreCase))
            return "mongodb://***@" + connectionString[(at + 1)..];
        return connectionString;
    }

    internal static void WaitForMongo(string connectionString, int maxWaitSeconds)
    {
        var deadline = DateTime.UtcNow.AddSeconds(maxWaitSeconds);
        Exception? lastError = null;

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var client = new MongoClient(connectionString);
                client.GetDatabase("admin").RunCommand<BsonDocument>(new BsonDocument("ping", 1));
                return;
            }
            catch (Exception ex)
            {
                lastError = ex;
                Thread.Sleep(TimeSpan.FromSeconds(2));
            }
        }

        throw new InvalidOperationException(
            $"MongoDB is not reachable at '{MaskConnectionString(connectionString)}' after waiting {maxWaitSeconds}s. " +
            "Verify the server is up, firewall allows port 27017, and ConnectionStrings__MongoDb matches POS.Api.",
            lastError);
    }
}
