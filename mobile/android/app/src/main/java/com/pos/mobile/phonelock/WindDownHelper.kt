package com.pos.mobile.phonelock

import android.app.NotificationManager
import android.content.Context
import android.content.Intent
import android.os.Build
import android.provider.Settings
import java.util.Calendar
import java.util.TimeZone

/**
 * Applies wind-down posture (DND / dim / greyscale) when inside the configured window.
 * Degrades gracefully when permissions are missing and reports capability to the API.
 */
object WindDownHelper {
    private const val TAG = "WindDownHelper"
    private var lastReportAtMs = 0L
    private var savedBrightness: Int? = null
    private var dimApplied = false
    private var dndApplied = false

    fun tick(context: Context) {
        if (!HardcoreLockPrefs.isWindDownEnabled(context)) {
            revert(context)
            maybeReport(context, force = false)
            return
        }
        val settings = HardcoreLockPrefs.windDownJson(context)
        val start = settings.optInt("startMinutes", 23 * 60 + 30)
        val end = settings.optInt("endMinutes", 7 * 60 + 15)
        val inWindow = PhoneLockTime.inWindow(nowAthensMinutes(), start, end)
        if (!inWindow) {
            revert(context)
            maybeReport(context, force = false)
            return
        }

        val wantDnd = settings.optBoolean("dnd", true)
        val wantDim = settings.optBoolean("dim", true)
        val wantGrey = settings.optBoolean("greyscale", true)
        val dimLevel = settings.optDouble("dimBrightness", 0.15).toFloat().coerceIn(0.01f, 1f)

        if (wantDnd) applyDnd(context)
        if (wantDim) applyDim(context, dimLevel)
        if (wantGrey) applyGreyscale(context)

        maybeReport(context, force = true)
    }

    fun capability(context: Context): Triple<Boolean, Boolean, Boolean> {
        val dnd = hasNotificationPolicyAccess(context)
        val dim = canWriteSettings(context)
        val grey = canWriteSecureSettings(context)
        return Triple(dnd, dim, grey)
    }

    fun missingList(context: Context): List<String> {
        val settings = HardcoreLockPrefs.windDownJson(context)
        val (dnd, dim, grey) = capability(context)
        val missing = mutableListOf<String>()
        if (settings.optBoolean("dnd", true) && !dnd) missing.add("DND / notification policy access")
        if (settings.optBoolean("dim", true) && !dim) missing.add("Write settings (screen dim)")
        if (settings.optBoolean("greyscale", true) && !grey) {
            missing.add("WRITE_SECURE_SETTINGS (greyscale)")
        }
        return missing
    }

    fun openNotificationPolicySettings(context: Context) {
        try {
            context.startActivity(
                Intent(Settings.ACTION_NOTIFICATION_POLICY_ACCESS_SETTINGS)
                    .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            )
        } catch (_: Exception) {
        }
    }

    fun openWriteSettings(context: Context) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.M) return
        try {
            context.startActivity(
                Intent(
                    Settings.ACTION_MANAGE_WRITE_SETTINGS,
                    android.net.Uri.parse("package:${context.packageName}")
                ).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            )
        } catch (_: Exception) {
        }
    }

    private fun maybeReport(context: Context, force: Boolean) {
        val now = System.currentTimeMillis()
        if (!force && now - lastReportAtMs < 5 * 60_000L) return
        if (force && now - lastReportAtMs < 60_000L) return
        lastReportAtMs = now
        val (dnd, dim, grey) = capability(context)
        val missing = missingList(context)
        HardcoreLockApi.reportWindDownCapability(context, dnd, dim, grey, missing)
    }

    private fun applyDnd(context: Context) {
        if (!hasNotificationPolicyAccess(context)) return
        try {
            val nm = context.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
                nm.setInterruptionFilter(NotificationManager.INTERRUPTION_FILTER_PRIORITY)
                dndApplied = true
            }
        } catch (error: Exception) {
            android.util.Log.w(TAG, "DND apply failed", error)
        }
    }

    private fun applyDim(context: Context, fraction: Float) {
        if (!canWriteSettings(context)) return
        try {
            if (savedBrightness == null) {
                savedBrightness = Settings.System.getInt(
                    context.contentResolver,
                    Settings.System.SCREEN_BRIGHTNESS,
                    128
                )
            }
            val value = (fraction * 255f).toInt().coerceIn(1, 255)
            Settings.System.putInt(
                context.contentResolver,
                Settings.System.SCREEN_BRIGHTNESS,
                value
            )
            dimApplied = true
        } catch (error: Exception) {
            android.util.Log.w(TAG, "Dim apply failed", error)
        }
    }

    private fun applyGreyscale(context: Context) {
        // Usually requires WRITE_SECURE_SETTINGS (adb / device owner). Fail quietly.
        try {
            Settings.Secure.putInt(context.contentResolver, "accessibility_display_daltonizer_enabled", 1)
            Settings.Secure.putInt(context.contentResolver, "accessibility_display_daltonizer", 0)
        } catch (error: Exception) {
            android.util.Log.d(TAG, "Greyscale unavailable: ${error.message}")
        }
    }

    private fun revert(context: Context) {
        if (dndApplied && hasNotificationPolicyAccess(context)) {
            try {
                val nm = context.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
                    nm.setInterruptionFilter(NotificationManager.INTERRUPTION_FILTER_ALL)
                }
            } catch (_: Exception) {
            }
            dndApplied = false
        }
        if (dimApplied && canWriteSettings(context)) {
            try {
                val restore = savedBrightness ?: 128
                Settings.System.putInt(
                    context.contentResolver,
                    Settings.System.SCREEN_BRIGHTNESS,
                    restore
                )
            } catch (_: Exception) {
            }
            dimApplied = false
            savedBrightness = null
        }
        try {
            Settings.Secure.putInt(context.contentResolver, "accessibility_display_daltonizer_enabled", 0)
        } catch (_: Exception) {
        }
    }

    private fun hasNotificationPolicyAccess(context: Context): Boolean {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.M) return true
        return try {
            val nm = context.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
            nm.isNotificationPolicyAccessGranted
        } catch (_: Exception) {
            false
        }
    }

    private fun canWriteSettings(context: Context): Boolean {
        return if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
            Settings.System.canWrite(context)
        } else {
            true
        }
    }

    private fun canWriteSecureSettings(context: Context): Boolean {
        return try {
            val cur = Settings.Secure.getInt(
                context.contentResolver,
                "accessibility_display_daltonizer_enabled",
                0
            )
            Settings.Secure.putInt(
                context.contentResolver,
                "accessibility_display_daltonizer_enabled",
                cur
            )
            true
        } catch (_: Exception) {
            false
        }
    }

    private fun nowAthensMinutes(): Int {
        val cal = Calendar.getInstance(TimeZone.getTimeZone("Europe/Athens"))
        return cal.get(Calendar.HOUR_OF_DAY) * 60 + cal.get(Calendar.MINUTE)
    }
}
