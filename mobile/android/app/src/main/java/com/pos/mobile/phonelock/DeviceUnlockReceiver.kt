package com.pos.mobile.phonelock

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import com.pos.mobile.PosApiClient

/**
 * Tracks device unlocks (USER_PRESENT) for pickup caps via counters/unlock.
 */
class DeviceUnlockReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent?) {
        if (intent?.action != Intent.ACTION_USER_PRESENT) return
        if (!HardcoreLockPrefs.isEnabled(context)) return
        if (RoutineCoordinator.shouldDeferPickupLock(context)) return
        PosApiClient.enqueue {
            val data = HardcoreLockApi.recordDeviceUnlock(context.applicationContext, "user_present")
            if (RoutineCoordinator.shouldDeferPickupLock(context.applicationContext)) return@enqueue
            if (data?.optBoolean("lockTriggered", false) == true
                || HardcoreLockPrefs.isLockActive(context.applicationContext)
            ) {
                HardcoreLockEngine.presentLockScreen(context.applicationContext, null)
            }
        }
    }
}
