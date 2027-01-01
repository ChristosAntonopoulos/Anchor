using MongoDB.Bson;
using MongoDB.Driver;
using POS.Core.Entities;
using AiDayStartPlan = POS.Core.Entities.AIBrief.DayStartPlan;
using POS.Core.Entities.AIInput;
using POS.Core.Entities.BetterToday;
using POS.Core.Entities.CBT;
using POS.Core.Entities.Deadlines;
using POS.Core.Entities.Diet;
using POS.Core.Entities.Discipline;
using POS.Core.Entities.Execution;
using POS.Core.Entities.Meals;
using POS.Core.Entities.Morning;
using POS.Core.Entities.Gym;
using POS.Core.Entities.Motivation;
using POS.Core.Entities.Night;
using POS.Core.Entities.LockScreen;
using POS.Core.Entities.Notes;
using POS.Core.Entities.Steps;
using POS.Core.Entities.UrgeRescue;
using POS.Core.Entities.Money;
using POS.Core.Entities.Notifications;
using POS.Core.Entities.PhoneLock;
using POS.Core.Entities.Prep;
using POS.Core.Entities.Routine;
using POS.Core.Entities.Schedule;
using POS.Core.Entities.Tasks;
using POS.Core.Entities.WeeklyReview;

namespace POS.Infrastructure.Data;

/// <summary>
/// MongoDB database context providing access to all collections
/// </summary>
public class MongoDbContext
{
    private readonly IMongoDatabase _database;

    public MongoDbContext(IMongoDatabase database)
    {
        _database = database;
    }

    // Core collections
    public IMongoCollection<User> Users => _database.GetCollection<User>("users");
    public IMongoCollection<Day> Days => _database.GetCollection<Day>("days");
    public IMongoCollection<AiDayStartPlan> DayStartPlans =>
        _database.GetCollection<AiDayStartPlan>("dayStartPlans");
    public IMongoCollection<BsonDocument> DayStartPlansRaw =>
        _database.GetCollection<BsonDocument>("dayStartPlans");
    public IMongoCollection<AIJobRun> AIJobRuns => _database.GetCollection<AIJobRun>("aiJobRuns");

    // Schedule collections
    public IMongoCollection<ScheduleBlockDefinition> ScheduleBlockDefinitions =>
        _database.GetCollection<ScheduleBlockDefinition>("scheduleBlockDefinitions");
    public IMongoCollection<ScheduleBlockInstance> ScheduleBlockInstances =>
        _database.GetCollection<ScheduleBlockInstance>("scheduleBlockInstances");
    public IMongoCollection<ScheduleBlockHistory> ScheduleBlockHistories =>
        _database.GetCollection<ScheduleBlockHistory>("scheduleBlockHistories");
    public IMongoCollection<RoutineDefinition> RoutineDefinitions =>
        _database.GetCollection<RoutineDefinition>("routineDefinitions");

    // Better Today collections
    public IMongoCollection<BetterItem> BetterItems =>
        _database.GetCollection<BetterItem>("betterItems");
    public IMongoCollection<BetterItemEvent> BetterItemEvents =>
        _database.GetCollection<BetterItemEvent>("betterItemEvents");

    // Tasks collection
    public IMongoCollection<POS.Core.Entities.Tasks.Task> Tasks =>
        _database.GetCollection<POS.Core.Entities.Tasks.Task>("tasks");

    // Discipline collections
    public IMongoCollection<HabitDefinition> HabitDefinitions =>
        _database.GetCollection<HabitDefinition>("habitDefinitions");
    public IMongoCollection<DisciplineEntry> DisciplineEntries =>
        _database.GetCollection<DisciplineEntry>("disciplineEntries");
    public IMongoCollection<HabitInsight> HabitInsights =>
        _database.GetCollection<HabitInsight>("habitInsights");

    // Diet collections
    public IMongoCollection<DietRuleSet> DietRuleSets =>
        _database.GetCollection<DietRuleSet>("dietRuleSets");
    public IMongoCollection<DietEntry> DietEntries =>
        _database.GetCollection<DietEntry>("dietEntries");

    // Money collections
    public IMongoCollection<IncomeEntry> IncomeEntries =>
        _database.GetCollection<IncomeEntry>("incomeEntries");
    public IMongoCollection<WalletSpend> WalletSpends =>
        _database.GetCollection<WalletSpend>("walletSpends");
    public IMongoCollection<MoneyCategory> MoneyCategories =>
        _database.GetCollection<MoneyCategory>("moneyCategories");
    public IMongoCollection<MerchantRule> MerchantRules =>
        _database.GetCollection<MerchantRule>("merchantRules");
    public IMongoCollection<EnvelopeAssignment> EnvelopeAssignments =>
        _database.GetCollection<EnvelopeAssignment>("envelopeAssignments");
    public IMongoCollection<MoneyInsight> MoneyInsights =>
        _database.GetCollection<MoneyInsight>("moneyInsights");

    // Deadlines collections
    public IMongoCollection<Deadline> Deadlines =>
        _database.GetCollection<Deadline>("deadlines");
    public IMongoCollection<DeadlineStatusSnapshot> DeadlineStatusSnapshots =>
        _database.GetCollection<DeadlineStatusSnapshot>("deadlineStatusSnapshots");

    // Weekly Review collection
    public IMongoCollection<WeeklyReview> WeeklyReviews =>
        _database.GetCollection<WeeklyReview>("weeklyReviews");

    // AI Input collection
    public IMongoCollection<AIInput> AIInputs =>
        _database.GetCollection<AIInput>("aiInputs");

    // Categories collection (global, not user-specific)
    public IMongoCollection<Category> Categories =>
        _database.GetCollection<Category>("categories");

    // CBT collections
    public IMongoCollection<CBTEntry> CBTEntries =>
        _database.GetCollection<CBTEntry>("cbtEntries");
    public IMongoCollection<MoodEntry> MoodEntries =>
        _database.GetCollection<MoodEntry>("moodEntries");
    public IMongoCollection<BehavioralActivity> BehavioralActivities =>
        _database.GetCollection<BehavioralActivity>("behavioralActivities");

    // Notification collections
    public IMongoCollection<Notification> Notifications =>
        _database.GetCollection<Notification>("notifications");
    public IMongoCollection<NotificationSettings> NotificationSettings =>
        _database.GetCollection<NotificationSettings>("notificationSettings");
    public IMongoCollection<POS.Core.Entities.Devices.DevicePushToken> DevicePushTokens =>
        _database.GetCollection<POS.Core.Entities.Devices.DevicePushToken>("devicePushTokens");

    // Phone Unlock collection
    public IMongoCollection<PhoneUnlockEntry> PhoneUnlockEntries =>
        _database.GetCollection<PhoneUnlockEntry>("phoneUnlockEntries");

    // Hardcore phone lock
    public IMongoCollection<PhoneLockConfig> PhoneLockConfigs =>
        _database.GetCollection<PhoneLockConfig>("phoneLockConfigs");
    public IMongoCollection<OnTrackCheckIn> OnTrackCheckIns =>
        _database.GetCollection<OnTrackCheckIn>("onTrackCheckIns");
    public IMongoCollection<AppUsageDay> AppUsageDays =>
        _database.GetCollection<AppUsageDay>("appUsageDays");
    public IMongoCollection<PhoneLockKey> PhoneLockKeys =>
        _database.GetCollection<PhoneLockKey>("phoneLockKeys");
    public IMongoCollection<PhoneLockPendingChange> PhoneLockPendingChanges =>
        _database.GetCollection<PhoneLockPendingChange>("phoneLockPendingChanges");
    public IMongoCollection<PhoneLockEmergencyPassLog> PhoneLockEmergencyPassLogs =>
        _database.GetCollection<PhoneLockEmergencyPassLog>("phoneLockEmergencyPassLogs");
    public IMongoCollection<PhoneLockFocusSession> PhoneLockFocusSessions =>
        _database.GetCollection<PhoneLockFocusSession>("phoneLockFocusSessions");
    public IMongoCollection<PhoneLockDailyCounters> PhoneLockDailyCounters =>
        _database.GetCollection<PhoneLockDailyCounters>("phoneLockDailyCounters");
    public IMongoCollection<PhoneLockConsequenceDay> PhoneLockConsequenceDays =>
        _database.GetCollection<PhoneLockConsequenceDay>("phoneLockConsequenceDays");
    public IMongoCollection<PhoneLockEventLog> PhoneLockEventLogs =>
        _database.GetCollection<PhoneLockEventLog>("phoneLockEventLogs");
    public IMongoCollection<PhoneLockOverrideLog> PhoneLockOverrideLogs =>
        _database.GetCollection<PhoneLockOverrideLog>("phoneLockOverrideLogs");

    public IMongoCollection<ExecutionProfile> ExecutionProfiles =>
        _database.GetCollection<ExecutionProfile>("executionProfiles");

    public IMongoCollection<WorkSession> WorkSessions =>
        _database.GetCollection<WorkSession>("workSessions");

    public IMongoCollection<DayPlanDraft> DayPlanDrafts =>
        _database.GetCollection<DayPlanDraft>("dayPlanDrafts");

    public IMongoCollection<MorningModeSession> MorningModeSessions =>
        _database.GetCollection<MorningModeSession>("morningModeSessions");

    public IMongoCollection<NightModeSession> NightModeSessions =>
        _database.GetCollection<NightModeSession>("nightModeSessions");

    public IMongoCollection<MotivationClip> MotivationClips =>
        _database.GetCollection<MotivationClip>("motivationClips");

    public IMongoCollection<MotivationSettings> MotivationSettings =>
        _database.GetCollection<MotivationSettings>("motivationSettings");

    public IMongoCollection<GymVideo> GymVideos =>
        _database.GetCollection<GymVideo>("gymVideos");

    public IMongoCollection<RoutineSettings> RoutineSettings =>
        _database.GetCollection<RoutineSettings>("routineSettings");

    public IMongoCollection<PrepItem> PrepItems =>
        _database.GetCollection<PrepItem>("prepItems");

    public IMongoCollection<PrepDayState> PrepDayStates =>
        _database.GetCollection<PrepDayState>("prepDayStates");

    public IMongoCollection<Note> Notes =>
        _database.GetCollection<Note>("notes");

    public IMongoCollection<LockScreenQuote> LockScreenQuotes =>
        _database.GetCollection<LockScreenQuote>("lockScreenQuotes");

    public IMongoCollection<LockScreenSettings> LockScreenSettings =>
        _database.GetCollection<LockScreenSettings>("lockScreenSettings");

    public IMongoCollection<DailyStep> DailySteps =>
        _database.GetCollection<DailyStep>("dailySteps");

    public IMongoCollection<StepsSettings> StepsSettings =>
        _database.GetCollection<StepsSettings>("stepsSettings");

    public IMongoCollection<UrgeRescueSettings> UrgeRescueSettings =>
        _database.GetCollection<UrgeRescueSettings>("urgeRescueSettings");

    public IMongoCollection<UrgeRescueWin> UrgeRescueWins =>
        _database.GetCollection<UrgeRescueWin>("urgeRescueWins");

    // Meals collections
    public IMongoCollection<FoodProfile> FoodProfiles =>
        _database.GetCollection<FoodProfile>("mealFoodProfiles");
    public IMongoCollection<Ingredient> Ingredients =>
        _database.GetCollection<Ingredient>("mealIngredients");
    public IMongoCollection<InventoryBatch> InventoryBatches =>
        _database.GetCollection<InventoryBatch>("mealInventoryBatches");
    public IMongoCollection<InventoryMovement> InventoryMovements =>
        _database.GetCollection<InventoryMovement>("mealInventoryMovements");
    public IMongoCollection<RecipeVersion> RecipeVersions =>
        _database.GetCollection<RecipeVersion>("mealRecipeVersions");
    public IMongoCollection<MealPlan> MealPlans =>
        _database.GetCollection<MealPlan>("mealPlans");
    public IMongoCollection<ShoppingTrip> ShoppingTrips =>
        _database.GetCollection<ShoppingTrip>("mealShoppingTrips");
    public IMongoCollection<CookEvent> CookEvents =>
        _database.GetCollection<CookEvent>("mealCookEvents");
    public IMongoCollection<PreferenceMemory> PreferenceMemories =>
        _database.GetCollection<PreferenceMemory>("mealPreferenceMemories");
}
