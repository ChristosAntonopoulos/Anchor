import { useEffect, useState } from 'react';
import { getRoutineSettings } from '../services/routineSettingsApi';

function formatReadyCountdown(seconds: number): string {
  const s = Math.max(0, Math.floor(seconds));
  const m = Math.floor(s / 60);
  const r = s % 60;
  return `${m}:${String(r).padStart(2, '0')}`;
}

/**
 * Disables Ready for N seconds at each step start. N from API routineReadyCooldownSec (default 30).
 */
export function useReadyCooldown(stepKey: string | null | undefined, active: boolean) {
  const [cooldownSec, setCooldownSec] = useState(30);
  const [remaining, setRemaining] = useState(0);

  useEffect(() => {
    let cancelled = false;
    void getRoutineSettings().then((s) => {
      if (!cancelled) setCooldownSec(s.routineReadyCooldownSec);
    });
    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    if (!active || !stepKey) {
      setRemaining(0);
      return;
    }
    setRemaining(cooldownSec);
    if (cooldownSec <= 0) return;
    const id = setInterval(() => {
      setRemaining((prev) => Math.max(0, prev - 1));
    }, 1000);
    return () => clearInterval(id);
  }, [active, stepKey, cooldownSec]);

  const ready = !active || remaining <= 0;
  const label = ready ? 'Ready' : `Ready in ${formatReadyCountdown(remaining)}`;
  return { ready, remaining, label, cooldownSec };
}
