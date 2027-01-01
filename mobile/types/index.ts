// Type definitions matching the specification's JSON response formats exactly

// Category interface (database-driven)
export interface Category {
  id: string;
  name: string;
  displayName: string;
  color: string;
  icon?: string;
  description?: string;
  order: number;
  isActive: boolean;
}

// Legacy category type for backward compatibility (category name/id as string)
export type CategoryName = string;

// Re-export notification types
export type {
  NotificationData,
  Notification,
  NotificationAction,
  NotificationSettings,
  NotificationInsights,
  AppNotificationCount,
  TimeSlotCount,
  DayOfWeekCount,
} from './notifications';

export type {
  ExecutionProfile,
  WorkSession,
  NowRecommendation,
  StuckHelp,
  DayPlan,
  RecoveryCard,
  NextAction,
  TaskPlanSuggestion,
} from './execution';

export type {
  Note,
  NoteSource,
  CreateNoteRequest,
  UpdateNoteRequest,
  ListNotesParams,
} from './notes';

// CBT Types
export interface AutomaticThought {
  text: string;
  emotion?: string;
  intensity?: number; // 0-10
  distortions?: string[];
}

export interface FeelingRating {
  code?: string;
  customLabel?: string;
  intensity?: number;
  scaleMin?: number;
  scaleMax?: number;
  phase?: string;
  measuredAtUtc?: string;
}

export interface ProblemSolvingRecord {
  specificProblem?: string;
  controllablePart?: string;
  options?: string[];
  selectedOption?: string;
  smallestNextStep?: string;
  state?: string;
}

export interface CBTEntry {
  id: string;
  text: string;
  mood?: string;
  moodIntensity?: number; // 0-10
  situation?: string;
  automaticThoughts?: AutomaticThought[];
  cognitiveDistortions?: string[];
  evidenceFor?: string[];
  evidenceAgainst?: string[];
  alternativeThoughts?: string[];
  behaviors?: string[];
  outcome?: string;
  status: 'pending' | 'processing' | 'completed' | 'failed';
  processedAt?: string; // ISO datetime string
  aiInsights?: string;
  createdAt: string; // ISO datetime string
  updatedAt?: string; // ISO datetime string
  schemaVersion?: number;
  title?: string;
  recordState?: string;
  supportType?: string;
  occurredAtUtc?: string;
  timezone?: string;
  utcOffsetMinutes?: number;
  energy?: string;
  tiredness?: string;
  numbness?: string;
  feelings?: FeelingRating[];
  thoughtState?: string;
  beliefBefore?: number;
  beliefAfter?: number;
  problemSolving?: ProblemSolvingRecord;
  linkedUnlockEventId?: string;
}

export interface MoodEntry {
  id: string;
  date: string; // ISO date string
  mood: string;
  intensity: number; // 0-10
  notes?: string;
  triggers?: string[];
  activities?: string[];
  createdAt: string; // ISO datetime string
  updatedAt?: string; // ISO datetime string
}

export interface BehavioralActivity {
  id: string;
  title: string;
  description?: string;
  scheduledDate?: string; // ISO datetime string
  completedDate?: string; // ISO datetime string
  moodBefore?: number; // 0-10
  moodAfter?: number; // 0-10
  pleasureRating?: number; // 0-10
  masteryRating?: number; // 0-10
  notes?: string;
  isCompleted: boolean;
  createdAt: string; // ISO datetime string
  updatedAt?: string; // ISO datetime string
  schemaVersion?: number;
  checkInId?: string;
  templateId?: string;
  templateVersion?: string;
  lifecycle?: string;
  firstStep?: string;
  category?: string;
  effort?: string;
  durationMinutes?: number;
  completionExtent?: string;
  usefulness?: string;
  enjoyment?: string;
  accomplishment?: string;
  changeNextTime?: string;
  linkedTaskId?: string;
}

export interface CreateCBTEntryRequest {
  text?: string;
  title?: string;
  recordState?: string;
  supportType?: string;
  occurredAtUtc?: string;
  timezone?: string;
  utcOffsetMinutes?: number;
  energy?: string;
  feelings?: FeelingRating[];
  linkedUnlockEventId?: string;
}

export interface UpdateCBTEntryRequest {
  text?: string;
  title?: string;
  recordState?: string;
  supportType?: string;
  energy?: string;
  feelings?: FeelingRating[];
  situation?: string;
  automaticThoughts?: AutomaticThought[];
  evidenceFor?: string[];
  evidenceAgainst?: string[];
  alternativeThoughts?: string[];
  outcome?: string;
  thoughtState?: string;
  beliefBefore?: number;
  beliefAfter?: number;
  problemSolving?: ProblemSolvingRecord;
  linkedUnlockEventId?: string;
}

export interface ActivityTemplate {
  id: string;
  title: string;
  firstStep: string;
  instructions: string;
  durationMinutes: number;
  effort: string;
  purpose: string;
  requirements: string;
  smallerVersion: string;
  category: string;
  source: string;
  contentVersion: string;
  isBreathing?: boolean;
}

export interface CheckInAssistQuestion {
  text: string;
  targetField: string;
}

export interface CheckInSuggestedAction {
  templateId: string;
  rationale: string;
  proposedFirstStep?: string;
}

export interface CheckInAssistResponse {
  reflection?: string;
  suggestedEmotionCodes?: string[];
  question?: CheckInAssistQuestion;
  suggestedActions?: CheckInSuggestedAction[];
  usedAi?: boolean;
}

export interface CheckInAssistRequest {
  supportType?: string;
  dismissedTemplateIds?: string[];
  excludedTemplateIds?: string[];
  usePreviousEntries?: boolean;
  requestedCategory?: string;
}

export interface CreateActivityAttemptRequest {
  completionExtent?: string;
  usefulness?: string;
  enjoyment?: string;
  accomplishment?: string;
  changeNextTime?: string;
  notes?: string;
  durationMinutes?: number;
  attemptedAtUtc?: string;
  feelingAfter?: FeelingRating[];
}

export interface LinkActivityTaskResponse {
  activity: BehavioralActivity;
  taskId: string;
  alreadyLinked: boolean;
}

export interface CreateMoodEntryRequest {
  date: string; // ISO date string
  mood: string;
  intensity: number; // 0-10
  notes?: string;
  triggers?: string[];
  activities?: string[];
}

export interface CreateBehavioralActivityRequest {
  title?: string;
  description?: string;
  scheduledDate?: string; // ISO datetime string
  notes?: string;
  checkInId?: string;
  templateId?: string;
  templateVersion?: string;
  lifecycle?: string;
  firstStep?: string;
  category?: string;
  effort?: string;
  durationMinutes?: number;
}

export interface UpdateBehavioralActivityRequest {
  title?: string;
  description?: string;
  scheduledDate?: string; // ISO datetime string
  notes?: string;
  lifecycle?: string;
  firstStep?: string;
  linkedTaskId?: string;
}

export interface CompleteBehavioralActivityRequest {
  moodBefore?: number; // 0-10
  moodAfter?: number; // 0-10
  pleasureRating?: number; // 0-10
  masteryRating?: number; // 0-10
  notes?: string;
  completionExtent?: string;
  usefulness?: string;
  enjoyment?: string;
  accomplishment?: string;
  changeNextTime?: string;
  lifecycle?: string;
}

export interface AIInput {
  id: string;
  text: string;
  status: 'pending' | 'processing' | 'completed' | 'failed';
  createdAt: string;
  updatedAt?: string;
  processedAt?: string;
  result?: string;
  error?: string;
}

export type DeadlineStatus = 'on track' | 'behind' | 'completed';

// Day
export interface Day {
  date: string; // ISO date string (YYYY-MM-DD)
}

// BetterItem
export interface BetterItem {
  id: string;
  title: string;
  category: CategoryName; // Category name/id as string
  completed: boolean;
}

// Subtask
export interface Subtask {
  id: string;
  title: string;
  completed: boolean;
  order?: number;
}

// Location
export interface Location {
  latitude?: number;
  longitude?: number;
  address?: string;
  placeName?: string;
}

// RecurrencePattern
export interface RecurrencePattern {
  type: 'daily' | 'weekly' | 'monthly' | 'yearly';
  interval?: number;
  daysOfWeek?: number[]; // 0=Sunday, 1=Monday, etc.
  dayOfMonth?: number;
  endDate?: string; // ISO date string
  occurrenceCount?: number;
}

// Reminder
export interface Reminder {
  reminderTime: string; // ISO datetime string
  type: 'notification' | 'alarm';
  triggered: boolean;
}

// Task workflow status
export type TaskWorkflowStatus = 'inbox' | 'today' | 'done' | 'archived' | 'snoozed';

// Task
export interface Task {
  id: string;
  title: string;
  category: CategoryName; // Category name/id as string
  completed: boolean;
  status?: TaskWorkflowStatus;
  focusRank?: number;
  plannedDate?: string;
  snoozedUntil?: string;
  aiInputId?: string;
  source?: 'ai' | 'user' | 'notification';
  notes?: string;
  privateNotes?: string;
  subtasks?: Subtask[];
  location?: Location;
  dueDate?: string; // ISO datetime string
  priority?: 'low' | 'medium' | 'high' | 'urgent';
  recurrence?: RecurrencePattern;
  tags?: string[];
  estimatedMinutes?: number;
  reminders?: Reminder[];
  completedAt?: string; // ISO datetime string
  order?: number;
  nextAction?: import('./execution').NextAction | null;
  upcomingSteps?: import('./execution').UpcomingStep[] | null;
  definitionOfDone?: string | null;
  dependencies?: string[] | null;
  returnPoint?: string | null;
  pendingSuggestion?: import('./execution').TaskPlanSuggestion | null;
}

// DisciplineItemType
export type DisciplineItemType = 'toggle' | 'counter';

// DisciplineItem
export interface DisciplineItem {
  itemId: string;
  itemName: string;
  type: DisciplineItemType;
  toggleValue?: boolean;
  counterValue?: number;
}

// DisciplineBlock
export interface DisciplineBlock {
  blockId: string;
  blockName: string;
  items: DisciplineItem[];
  order?: number;
}

// DisciplineEntry
export interface DisciplineEntry {
  blocks: DisciplineBlock[];
  note?: string;
  date: string;
}

// DietEntry
export interface DietEntry {
  compliant: boolean;
  note?: string;
  photoUri?: string;
}

// Timed checklist step within a schedule block (saved per day)
export interface ScheduleChecklistItem {
  id: string;
  title: string;
  durationMinutes: number;
  completed: boolean;
  order: number;
}

// ScheduleBlock
export interface ScheduleBlock {
  id: string;
  title: string;
  startTime: string; // HH:mm format
  endTime: string; // HH:mm format
  routineActivities?: string[];
  checklistItems?: ScheduleChecklistItem[];
  taskId?: string | null;
  taskTitle?: string | null;
  entryAction?: string | null;
  startMinutes?: number | null;
  windowKind?: 'exact' | 'flexible' | 'cue';
  manualCue?: string | null;
  routineVersion?: 'regular' | 'shorter';
  skipped?: boolean;
  shorterRoutineActivities?: string[];
  isRoutine?: boolean;
}

// Deadline
export interface Deadline {
  id: string;
  title: string;
  dueDate: string; // ISO date string (YYYY-MM-DD)
  status: DeadlineStatus;
  importance?: number;
  daysLeft?: number; // Calculated field, may be present in some responses
}

export interface CreateDeadlineRequest {
  title: string;
  dueDate: string;
  importance?: number;
}

export interface UpdateDeadlineRequest {
  id?: string;
  title?: string;
  dueDate?: string;
  status?: DeadlineStatus;
  importance?: number;
}

// DeadlineWarning (subset of Deadline used in Today response)
export interface DeadlineWarning {
  id: string;
  title: string;
  daysLeft: number;
  status: DeadlineStatus;
}

// IncomeEntry
export interface IncomeEntry {
  id: string;
  date: string; // ISO date string (YYYY-MM-DD)
  source: string;
  amount: number;
}

export interface WalletSpend {
  id: string;
  date: string;
  merchant: string;
  amount: number;
  currency: string;
  sourceNotificationId: string;
  packageName: string;
  categoryId?: string | null;
  source?: 'wallet' | 'manual' | string;
  note?: string | null;
}

export interface CreateWalletSpendRequest {
  date: string;
  merchant: string;
  amount: number;
  currency: string;
  sourceNotificationId: string;
  packageName: string;
  rawText?: string;
}

// MoneySummary
export interface MoneySummary {
  monthlyTotal: number;
  daysSinceLastIncome: number;
  income: IncomeEntry[];
  monthlyWalletSpend?: number;
  walletSpend?: WalletSpend[];
}

export interface MoneyCategory {
  id: string;
  name: string;
  icon: string;
  color: string;
  group: 'need' | 'want' | 'savings' | string;
  sortOrder: number;
  archived: boolean;
}

export interface MerchantRule {
  id: string;
  pattern: string;
  categoryId: string;
  categoryName?: string | null;
}

export interface EnvelopeCategory {
  categoryId: string;
  name: string;
  icon: string;
  color: string;
  group: string;
  sortOrder: number;
  archived: boolean;
  assigned: number;
  spent: number;
  available: number;
  leftoverIn: number;
}

export interface EnvelopeMonth {
  month: string;
  toAssign: number;
  totalSpent: number;
  totalIncome: number;
  envelopes: EnvelopeCategory[];
  uncategorised: WalletSpend[];
  spends: WalletSpend[];
  categories: MoneyCategory[];
  recentCategoryIds: string[];
  mostUsedCategoryIds: string[];
}

export interface CreateManualExpenseRequest {
  date?: string;
  merchant: string;
  amount: number;
  currency?: string;
  categoryId?: string;
  note?: string;
}

export interface UpdateSpendRequest {
  date?: string;
  merchant?: string;
  amount?: number;
  currency?: string;
  categoryId?: string;
  note?: string;
  applyToMerchant?: boolean;
}

// WeeklyReview
export interface WeeklyReview {
  aiSummary: string;
  completed: boolean;
}

// Day bootstrap / yesterday assessment
export type DayBootstrapStatus = 'pending' | 'processing' | 'ready' | 'failed';

export interface YesterdayAssessment {
  summary?: string;
  wins: string[];
  misses: string[];
  carryForward: string[];
  moodNote?: string;
  dietNote?: string;
  generatedAt?: string;
}

export interface AiBrief {
  id: string;
  date: string;
  focusCategory?: string;
  applied: boolean;
  yesterdayAssessment?: YesterdayAssessment;
  todayFocusTasks: string[];
  generatedAt?: string;
}

export interface DayBootstrap {
  status: DayBootstrapStatus;
  assessmentSeen: boolean;
  error?: string;
  yesterdayAssessment?: YesterdayAssessment;
}

// TodayResponse - matches GET /api/today
export interface TodayResponse {
  day: Day;
  dayBootstrap?: DayBootstrap;
  betterItems: BetterItem[];
  tasks: Task[];
  discipline: DisciplineEntry;
  diet: DietEntry;
  currentBlock: ScheduleBlock;
  deadlineWarning?: DeadlineWarning;
  /** AI-generated daily brief from BotSystem. Null until bot has run today. */
  aiBrief?: AiBrief;
}

// API Request/Response types for mutations
export interface CompleteBetterItemRequest {
  id: string;
}

export interface AcceptBetterItemRequest {
  id: string;
}

export interface EditBetterItemRequest {
  id: string;
  title: string;
}

export interface RejectBetterItemRequest {
  id: string;
}

export interface UpdateScheduleBlockRequest {
  id: string;
  title?: string;
  startTime?: string;
  endTime?: string;
}

export interface CreateTaskRequest {
  title: string;
  category: CategoryName;
  /** inbox (default) or today (focus list, max 5) */
  status?: 'inbox' | 'today';
  notes?: string;
  privateNotes?: string;
  subtasks?: Subtask[];
  location?: Location;
  dueDate?: string; // ISO datetime string
  priority?: 'low' | 'medium' | 'high' | 'urgent';
  recurrence?: RecurrencePattern;
  tags?: string[];
  estimatedMinutes?: number;
  reminders?: Reminder[];
  order?: number;
}

export interface UpdateTaskRequest {
  title?: string;
  category?: CategoryName;
  completed?: boolean;
  status?: TaskWorkflowStatus;
  focusRank?: number;
  plannedDate?: string;
  snoozedUntil?: string;
  notes?: string;
  privateNotes?: string;
  subtasks?: Subtask[];
  location?: Location;
  dueDate?: string; // ISO datetime string
  priority?: 'low' | 'medium' | 'high' | 'urgent';
  recurrence?: RecurrencePattern;
  tags?: string[];
  estimatedMinutes?: number;
  reminders?: Reminder[];
  order?: number;
  nextActionText?: string;
  returnPoint?: string;
  definitionOfDone?: string;
  acceptPendingSuggestion?: boolean;
}

export interface CompleteTaskRequest {
  id: string;
}

export interface TaskInboxResponse {
  items: Task[];
  totalCount: number;
}

export const MAX_TODAY_FOCUS = 5;

export interface UpdateDisciplineRequest {
  discipline: Partial<DisciplineEntry>;
}

export interface UpdateDietRequest {
  diet: Partial<DietEntry>;
}

export interface CreateIncomeRequest {
  date: string;
  source: string;
  amount: number;
}

export interface SubmitWeeklyReviewRequest {
  shipped: string;
  improved: string;
  avoided: string;
  nextFocus: string;
}

// Phone Unlock Types
export interface PhoneUnlockEntry {
  id: string;
  reason: string;
  unlockedAt: string; // ISO datetime string
  unlockMethod?: string;
  createdAt: string; // ISO datetime string
  updatedAt?: string; // ISO datetime string
  promptId?: string;
  schemaVersion?: number;
  unlockEventId?: string;
  shownAtUtc?: string;
  utcOffsetMinutesAtShown?: number;
  resolvedAtUtc?: string;
  status?: string;
  action?: string;
  intentionCode?: string | null;
  triggerCode?: string | null;
  feelingCode?: string | null;
  note?: string | null;
  contextExpanded?: boolean;
  submissionPath?: string | null;
  putDownExecution?: string | null;
  unlockedDurationMs?: number | null;
  lockedAtUtc?: string | null;
}

export interface CreatePhoneUnlockEntryRequest {
  unlockedAt?: string;
  unlockMethod?: string;
  promptId?: string;
  schemaVersion?: number;
  unlockEventId?: string;
  shownAtUtc?: string;
  utcOffsetMinutesAtShown?: number;
  resolvedAtUtc?: string;
  status?: string;
  action?: string | null;
  intentionCode?: string | null;
  triggerCode?: string | null;
  feelingCode?: string | null;
  note?: string | null;
  contextExpanded?: boolean;
  submissionPath?: string | null;
  putDownExecution?: string | null;
  unlockedDurationMs?: number | null;
  lockedAtUtc?: string | null;
}

/** Org-wide latest Azure DevOps pipeline run for the home launcher widget. */
export interface LatestPipelineRun {
  available: boolean;
  message?: string | null;
  status: 'running' | 'succeeded' | 'failed' | 'partial' | 'canceled' | 'queued' | 'unknown' | string;
  name?: string | null;
  project?: string | null;
  branch?: string | null;
  buildNumber?: string | null;
  occurredAtUtc?: string | null;
  localTime?: string | null;
  timezone: string;
  webUrl?: string | null;
  title: string;
  subtitle: string;
  /** Currently active (running/queued) org-wide runs; empty when none. */
  active?: LatestPipelineRun[];
}