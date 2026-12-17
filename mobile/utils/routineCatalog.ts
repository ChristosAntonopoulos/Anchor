/**
 * Mobile mirror of backend POS.Core.Schedule.RoutineCatalog (SSOT).
 * Keep in sync with RoutineCatalog.cs — schedule blocks and immersive modes
 * must show the same windows and step titles.
 */
export const ROUTINE_CATALOG_VERSION = 'unify-v1';

export interface RoutineStepDef {
  id: string;
  title: string;
  seconds: number;
  command: string;
  /** Optional step kind, e.g. motivation_video. */
  type?: string;
  /** For motivation_video: number of clips to play. */
  count?: number;
}

export interface UnifiedRoutineDef {
  key: 'morning' | 'night';
  title: string;
  startTime: string;
  endTime: string;
  triggerHour: number;
  triggerMinute: number;
  totalSeconds: number;
  steps: RoutineStepDef[];
  shorterSteps: RoutineStepDef[];
}

export const MORNING_ROUTINE: UnifiedRoutineDef = {
  key: 'morning',
  title: 'Morning Routine',
  startTime: '07:15',
  endTime: '08:00',
  triggerHour: 7,
  triggerMinute: 15,
  totalSeconds: 1320,
  steps: [
    { id: 'water', title: 'Drink water', seconds: 120, command: "A glass of water. That's it." },
    { id: 'move', title: 'Go outside', seconds: 300, command: 'Step outside for a few minutes. Phone stays in.' },
    { id: 'brush', title: 'Freshen up', seconds: 240, command: 'Teeth and a splash of cold water.' },
    { id: 'settle', title: 'Short settle ~5 min', seconds: 300, command: 'Sit. A few slow breaths.' },
    { id: 'task', title: 'One tiny step', seconds: 360, command: 'Pick one small thing and start it.' },
  ],
  shorterSteps: [
    { id: 'water', title: 'Drink water', seconds: 120, command: "A glass of water. That's it." },
    { id: 'task', title: 'One tiny step', seconds: 360, command: 'Pick one small thing and start it.' },
  ],
};

export const NIGHT_ROUTINE: UnifiedRoutineDef = {
  key: 'night',
  title: 'Evening Routine',
  startTime: '21:30',
  endTime: '22:15',
  triggerHour: 21,
  triggerMinute: 30,
  totalSeconds: 1920,
  steps: [
    { id: 'screens', title: 'Screens down', seconds: 300, command: 'Dim lights. Close feeds and chats. Lower brightness. Phone face-down.' },
    { id: 'read', title: 'Short read', seconds: 480, command: 'Read a few calm pages. No feeds.' },
    { id: 'brush', title: 'Brush teeth', seconds: 180, command: 'Wash up / brush teeth gently.' },
    { id: 'breathe', title: 'Quiet breath', seconds: 180, command: 'Soft nose inhale count four, longer exhale count six. Two quiet rounds.' },
    {
      id: 'prep_checklist',
      title: 'Prep for tomorrow',
      seconds: 120,
      command: 'Tick every prep item. Ready unlocks when all are done.',
      type: 'prep_checklist',
    },
    { id: 'close', title: 'Tomorrow first step', seconds: 660, command: 'Write one small first step for tomorrow. Phone charging away from bed.' },
  ],
  shorterSteps: [
    { id: 'screens', title: 'Screens down', seconds: 300, command: 'Close screens. Phone face-down.' },
    { id: 'breathe', title: 'Quiet breath', seconds: 180, command: 'Two quiet breath rounds.' },
    {
      id: 'prep_checklist',
      title: 'Prep for tomorrow',
      seconds: 120,
      command: 'Tick every prep item. Ready unlocks when all are done.',
      type: 'prep_checklist',
    },
    { id: 'close', title: 'Tomorrow first step', seconds: 660, command: 'One tomorrow step. Phone away.' },
  ],
};

export function stepSecondsMap<T extends string>(
  steps: RoutineStepDef[]
): Record<T, number> {
  return Object.fromEntries(steps.map((s) => [s.id, s.seconds])) as Record<T, number>;
}

export function stepOrder<T extends string>(steps: RoutineStepDef[]): T[] {
  return steps.map((s) => s.id as T);
}
