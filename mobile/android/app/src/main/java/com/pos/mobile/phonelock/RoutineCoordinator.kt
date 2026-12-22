package com.pos.mobile.phonelock

import android.content.Context

/**
 * One morning/night state machine: takeover consume, mandatory routine lock,
 * and pickup-cap lock stay ordered so they do not fight on the same unlock.
 */
object RoutineCoordinator {
    enum class Phase { IDLE, MORNING, NIGHT }

    fun phase(context: Context): Phase {
        if (!HardcoreLockPrefs.isRoutineLockActive(context)) return Phase.IDLE
        return if (HardcoreLockPrefs.routineLockMode(context) == "night") Phase.NIGHT else Phase.MORNING
    }

    fun ownsUnlock(context: Context): Boolean = phase(context) != Phase.IDLE

    fun shouldDeferPickupLock(context: Context): Boolean = ownsUnlock(context)

    fun enter(context: Context, mode: String) {
        HardcoreLockPrefs.setRoutineLock(context, true, mode)
        HardcoreLockPrefs.refreshMasterArmed(context)
    }

    fun exit(context: Context) {
        HardcoreLockPrefs.setRoutineLock(context, false, null)
    }
}
