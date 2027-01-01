using AutoMapper;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using POS.Application.DTOs.Day;
using POS.Application.DTOs.Diet;
using POS.Application.DTOs.Discipline;
using POS.Application.DTOs.Schedule;
using POS.Application.DTOs.Today;
using POS.Application.Services.AIBrief;
using POS.Application.Services.Day;
using POS.Application.Services.Tasks;
using POS.Core.Entities;
using POS.Core.Entities.BetterToday;
using POS.Core.Entities.Deadlines;
using DayEntity = POS.Core.Entities.Day;
using POS.Core.Entities.Diet;
using POS.Core.Entities.Discipline;
using POS.Core.Entities.Schedule;
using POS.Core.Entities.Tasks;
using POS.Core.Schedule;
using POS.Infrastructure.Data;
using static POS.Core.Entities.Deadlines.DeadlineStatus;

namespace POS.Application.Services.Today;

/// <summary>
/// Service for aggregating today's data
/// </summary>
public class TodayService
{
    private readonly MongoDbContext _context;
    private readonly TaskService _taskService;
    private readonly DayBootstrapService _dayBootstrapService;
    private readonly DayStartPlanService _dayStartPlanService;
    private readonly UserDayClock _dayClock;
    private readonly IMapper _mapper;
    private readonly ILogger<TodayService> _logger;

    public TodayService(
        MongoDbContext context,
        TaskService taskService,
        DayBootstrapService dayBootstrapService,
        DayStartPlanService dayStartPlanService,
        UserDayClock dayClock,
        IMapper mapper,
        ILogger<TodayService> logger)
    {
        _context = context;
        _taskService = taskService;
        _dayBootstrapService = dayBootstrapService;
        _dayStartPlanService = dayStartPlanService;
        _dayClock = dayClock;
        _mapper = mapper;
        _logger = logger;
    }

    public async Task<TodayResponseDto> GetTodayAsync(string userId)
    {
        _logger.LogInformation("Getting today's data for user {UserId}", userId);

        var dayBootstrap = await _dayBootstrapService.EnsureDayBootstrapAsync(userId);
        var today = await _dayClock.GetTodayAsync(userId);
        var todayResponse = new TodayResponseDto
        {
            Day = new DayDto
            {
                Date = today.ToString("yyyy-MM-dd")
            },
            DayBootstrap = dayBootstrap
        };

        // Get or create Day entity
        var dayFilter = Builders<DayEntity>.Filter.And(
            Builders<DayEntity>.Filter.Eq(d => d.UserId, userId),
            Builders<DayEntity>.Filter.Eq(d => d.Date, today)
        );
        var day = await _context.Days.Find(dayFilter).FirstOrDefaultAsync();
        
        if (day == null)
        {
            day = new DayEntity
            {
                UserId = userId,
                Date = today
            };
            await _context.Days.InsertOneAsync(day);
        }
        todayResponse.Day.Date = day.Date.ToString("yyyy-MM-dd");

        // Get Better Items for today
        var betterItemsFilter = Builders<BetterItem>.Filter.And(
            Builders<BetterItem>.Filter.Eq(bi => bi.UserId, userId),
            Builders<BetterItem>.Filter.Eq(bi => bi.Date, today)
        );
        var betterItems = await _context.BetterItems.Find(betterItemsFilter).ToListAsync();
        todayResponse.BetterItems = betterItems.Select(bi => new BetterItemDto
        {
            Id = bi.Id,
            Title = bi.Title,
            Category = bi.Category,
            Completed = bi.Completed
        }).ToList();

        // Get today's focus tasks (full DTO)
        todayResponse.Tasks = await _taskService.GetTodayFocusTasksAsync(userId);

        // Get Discipline Entry for today
        DisciplineEntry? discipline = null;
        var disciplineFilter = Builders<DisciplineEntry>.Filter.And(
            Builders<DisciplineEntry>.Filter.Eq(d => d.UserId, userId),
            Builders<DisciplineEntry>.Filter.Eq(d => d.Date, today)
        );
        
        try
        {
            discipline = await _context.DisciplineEntries.Find(disciplineFilter).FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            // If deserialization fails (old structure data), delete the old entry
            _logger.LogWarning(ex, "Failed to deserialize discipline entry (likely old structure). Deleting and recreating.");
            try
            {
                await _context.DisciplineEntries.DeleteManyAsync(disciplineFilter);
            }
            catch
            {
                // Ignore delete errors
            }
            discipline = null;
        }
        
        if (discipline != null)
        {
            // Ensure blocks are initialized
            if (discipline.Blocks == null || discipline.Blocks.Count == 0)
            {
                // Initialize default blocks (same as in DisciplineService)
                discipline.Blocks = CreateDefaultBlocks();
                discipline.UpdatedAt = DateTime.UtcNow;
                try
                {
                    await _context.DisciplineEntries.ReplaceOneAsync(disciplineFilter, discipline);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to update discipline entry. Will create new one.");
                    discipline = null;
                }
            }
            else if (HydrationDefaults.Normalize(discipline))
            {
                discipline.UpdatedAt = DateTime.UtcNow;
                try
                {
                    await _context.DisciplineEntries.ReplaceOneAsync(disciplineFilter, discipline);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to normalize hydration item.");
                }
            }
            
            if (discipline != null)
            {
                try
                {
                    todayResponse.Discipline = _mapper.Map<DisciplineEntryDto>(discipline);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to map discipline entry. Creating new one.");
                    // Delete the problematic entry and create a new one
                    try
                    {
                        await _context.DisciplineEntries.DeleteManyAsync(disciplineFilter);
                    }
                    catch
                    {
                        // Ignore
                    }
                    discipline = null;
                }
            }
        }
        
        if (discipline == null)
        {
            // Create default discipline entry with blocks
            var newDiscipline = new DisciplineEntry
            {
                UserId = userId,
                Date = today,
                Blocks = CreateDefaultBlocks(),
                CreatedAt = DateTime.UtcNow
            };
            try
            {
                await _context.DisciplineEntries.InsertOneAsync(newDiscipline);
                todayResponse.Discipline = _mapper.Map<DisciplineEntryDto>(newDiscipline);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create new discipline entry. Creating empty DTO.");
                todayResponse.Discipline = new DisciplineEntryDto
                {
                    Blocks = new List<DisciplineBlockDto>(),
                    Date = today
                };
            }
        }

        // Get Diet Entry for today
        var dietFilter = Builders<DietEntry>.Filter.And(
            Builders<DietEntry>.Filter.Eq(d => d.UserId, userId),
            Builders<DietEntry>.Filter.Eq(d => d.Date, today)
        );
        var diet = await _context.DietEntries.Find(dietFilter).FirstOrDefaultAsync();
        
        if (diet != null)
        {
            todayResponse.Diet = new DietEntryDto
            {
                Compliant = diet.Compliant,
                PhotoUri = diet.PhotoUri,
                Note = diet.Note
            };
        }
        else
        {
            // Create default diet entry
            var newDiet = new DietEntry
            {
                UserId = userId,
                Date = today
            };
            await _context.DietEntries.InsertOneAsync(newDiet);
            todayResponse.Diet = new DietEntryDto();
        }

        // Current block uses the user's local clock. Schedule start/end are
        // wall-clock HH:mm; comparing them to UTC TimeOfDay leaves currentBlock
        // empty for most of the local day (Athens 10:02 is 08:02 UTC).
        var timeZone = await _dayClock.GetTimeZoneInfoAsync(userId);
        var localTime = ScheduleCurrentBlock.LocalTimeOfDay(DateTime.UtcNow, timeZone);
        var scheduleBlocksFilter = Builders<ScheduleBlockInstance>.Filter.And(
            Builders<ScheduleBlockInstance>.Filter.Eq(sb => sb.UserId, userId),
            Builders<ScheduleBlockInstance>.Filter.Eq(sb => sb.Date, today)
        );
        var scheduleBlocks = await _context.ScheduleBlockInstances.Find(scheduleBlocksFilter).ToListAsync();
        
        var currentBlock = scheduleBlocks
            .Where(sb => ScheduleCurrentBlock.ContainsLocalTime(sb.StartTime, sb.EndTime, localTime))
            .OrderBy(sb => sb.StartTime)
            .FirstOrDefault();
        
        if (currentBlock != null)
        {
            todayResponse.CurrentBlock = new ScheduleBlockDto
            {
                Id = currentBlock.Id,
                Title = currentBlock.Title,
                StartTime = currentBlock.StartTime,
                EndTime = currentBlock.EndTime,
                RoutineActivities = currentBlock.RoutineActivities,
                TaskId = currentBlock.TaskId,
                EntryAction = currentBlock.EntryAction,
                StartMinutes = currentBlock.StartMinutes,
                RoutineVersion = currentBlock.RoutineVersion,
                ChecklistItems = currentBlock.ChecklistItems?
                    .OrderBy(item => item.Order)
                    .Select(item => new ScheduleChecklistItemDto
                    {
                        Id = item.Id,
                        Title = item.Title,
                        DurationMinutes = item.DurationMinutes,
                        Completed = item.Completed,
                        Order = item.Order
                    })
                    .ToList()
            };
        }

        // Get deadline warning (deadlines due within 3 days)
        var threeDaysFromNow = today.AddDays(3);
        var deadlineFilter = Builders<Deadline>.Filter.And(
            Builders<Deadline>.Filter.Eq(d => d.UserId, userId),
            Builders<Deadline>.Filter.Gte(d => d.DueDate, today),
            Builders<Deadline>.Filter.Lte(d => d.DueDate, threeDaysFromNow),
            Builders<Deadline>.Filter.Ne(d => d.Status, Completed)
        );
        var urgentDeadlines = await _context.Deadlines.Find(deadlineFilter).ToListAsync();
        
        var urgentDeadline = urgentDeadlines
            .OrderBy(d => d.DueDate)
            .FirstOrDefault();
        
        if (urgentDeadline != null)
        {
            var daysLeft = (urgentDeadline.DueDate.Date - today).Days;
            todayResponse.DeadlineWarning = new DeadlineWarningDto
            {
                Id = urgentDeadline.Id,
                Title = urgentDeadline.Title,
                DaysLeft = daysLeft,
                Status = urgentDeadline.Status == DeadlineStatus.Behind ? "behind" : "on track"
            };
        }

        todayResponse.AiBrief = await _dayStartPlanService.GetTodayBriefAsync(userId);

        return todayResponse;
    }

    /// <summary>
    /// Create default blocks (75 Hard and Habit Tracking)
    /// Same as in DisciplineService
    /// </summary>
    private List<DisciplineBlock> CreateDefaultBlocks()
    {
        return new List<DisciplineBlock>
        {
            // 75 Hard Block
            new DisciplineBlock
            {
                BlockId = "75Hard",
                BlockName = "75 Hard",
                Order = 0,
                Items = new List<DisciplineItem>
                {
                    new DisciplineItem { ItemId = "DietFollowed", ItemName = "Diet followed (no cheat meals, no alcohol)", Type = DisciplineItemType.Toggle, ToggleValue = false },
                    new DisciplineItem { ItemId = "Workout1", ItemName = "Workout #1 (45 min)", Type = DisciplineItemType.Toggle, ToggleValue = false },
                    new DisciplineItem { ItemId = "Workout2", ItemName = "Workout #2 (45 min – outdoor)", Type = DisciplineItemType.Toggle, ToggleValue = false },
                    HydrationDefaults.CreateItem(),
                    new DisciplineItem { ItemId = "Read10Pages", ItemName = "Read 10 pages nonfiction", Type = DisciplineItemType.Toggle, ToggleValue = false },
                    new DisciplineItem { ItemId = "ProgressPhoto", ItemName = "Progress photo", Type = DisciplineItemType.Toggle, ToggleValue = false }
                }
            },
            // Habit Tracking Block
            new DisciplineBlock
            {
                BlockId = "HabitTracking",
                BlockName = "Habit Tracking",
                Order = 1,
                Items = new List<DisciplineItem>
                {
                    new DisciplineItem { ItemId = "PrivateActivity", ItemName = "Private Activity", Type = DisciplineItemType.Counter, CounterValue = 0 },
                    new DisciplineItem { ItemId = "Cigarettes", ItemName = "Cigarettes", Type = DisciplineItemType.Counter, CounterValue = 0 },
                    new DisciplineItem { ItemId = "Coffee", ItemName = "Coffee", Type = DisciplineItemType.Counter, CounterValue = 0 }
                }
            }
        };
    }
}
