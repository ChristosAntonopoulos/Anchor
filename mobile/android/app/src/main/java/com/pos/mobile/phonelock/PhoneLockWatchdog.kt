package com.pos.mobile.phonelock

import android.content.Context

object PhoneLockWatchdog {
    private const val PREFS = "hardcore_phone_lock"
    private const val KEY_HEARTBEAT = "fgsHeartbeatMs"
    private const val KEY_TAMPER = "tamperActive"
    private const val KEY_LAST_A11Y = "lastAccessibilityOk"
    private const val STALE_MS = 120_000L

    fun heartbeat(context: Context) {
        val app = context.applicationContext
        prefs(app).edit().putLong(KEY_HEARTBEAT, System.currentTimeMillis()).apply()
        HardcoreLockPrefs.refreshMasterArmed(app)
        val health = PhoneLockHealth.snapshot(app)
        val a11y = health["accessibility"] == true
        val usage = health["usageAccess"] == true
        val dns = health["privateDns"] == true
        val previously = prefs(app).getBoolean(KEY_LAST_A11Y, a11y)
        val guardsOn = DeviceGuardPrefs.bannedEnabled(app) || DeviceGuardPrefs.adultEnabled(app)
            || DeviceGuardPrefs.privateDnsEnabled(app) || HardcoreLockPrefs.isEnabled(app)
        val tamper = guardsOn && (!a11y || !usage || !dns)
        prefs(app).edit()
            .putBoolean(KEY_TAMPER, tamper)
            .putBoolean(KEY_LAST_A11Y, a11y)
            .apply()
        if (previously && !a11y && guardsOn) {
            android.util.Log.w("PhoneLockWatchdog", "Accessibility dropped while policy armed")
        }
        PrivateDnsHelper.apply(app)
        DeviceOwnerPolicy.apply(app)
        UsageCapMonitor.reconcileAndReport(app)
        DndOwner.reconcile(app)
        stopLegacyDistractionGuard(app)
    }

    fun isTamperActive(context: Context): Boolean =
        prefs(context).getBoolean(KEY_TAMPER, false)

    fun heartbeatAgeMs(context: Context): Long {
        val at = prefs(context).getLong(KEY_HEARTBEAT, 0L)
        if (at <= 0L) return Long.MAX_VALUE
        return System.currentTimeMillis() - at
    }

    fun isHeartbeatFresh(context: Context): Boolean = heartbeatAgeMs(context) < STALE_MS

    private fun stopLegacyDistractionGuard(context: Context) {
        try {
            context.stopService(
                android.content.Intent().setClassName(
                    context.packageName,
                    "expo.modules.distractionguard.GuardMonitorService",
                )
            )
        } catch (_: Exception) {
        }
    }

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
}
