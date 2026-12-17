import { startMorningPin } from '../services/morningModeNative';
import { startNightPin } from '../services/nightModeNative';
import { setRoutineLock } from '../services/phoneLockNative';
import { useEmergencyPass } from '../services/phoneLockApi';

export async function armMandatoryRoutineLock(mode: 'morning' | 'night'): Promise<void> {
  await setRoutineLock(true, mode);
  if (mode === 'morning') await startMorningPin();
  else await startNightPin();
}

export async function clearMandatoryRoutineLock(): Promise<void> {
  await setRoutineLock(false);
}

/**
 * Weekly emergency pass only — never prompts for or displays the secret escape code.
 * Returns true when the pass unlocked / was accepted.
 */
export async function tryRoutineEmergencyPass(): Promise<boolean> {
  try {
    await useEmergencyPass({ source: 'routine_mandatory', note: 'routine escape' });
    await clearMandatoryRoutineLock();
    return true;
  } catch {
    return false;
  }
}
