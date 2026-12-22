package com.pos.mobile.phonelock

import android.app.AppOpsManager
import android.app.usage.UsageEvents
import android.app.usage.UsageStatsManager
import android.content.Context
import android.os.Process
import org.json.JSONArray
import org.json.JSONObject
import java.util.Calendar
import java.util.TimeZone

object UsageCapMonitor {
    fun hasUsageAccess(context: Context): Boolean {
        return try {
            val appOps = context.getSystemService(Context.APP_OPS_SERVICE) as AppOpsManager
            val mode = appOps.checkOpNoThrow(
                AppOpsManager.OPSTR_GET_USAGE_STATS,
                Process.myUid(),
                context.packageName
            )
            mode == AppOpsManager.MODE_ALLOWED
        } catch (_: Exception) {
            false
        }
    }

    fun reconcileAndReport(context: Context) {
        val prefs = context.getSharedPreferences("hardcore_phone_lock", Context.MODE_PRIVATE)
        val capsRaw = prefs.getString("dailyCapsJson", "[]") ?: "[]"
        val caps = try {
            JSONArray(capsRaw)
        } catch (_: Exception) {
            JSONArray()
        }
        if (caps.length() == 0) {
            return
        }

        val packageNames = mutableSetOf<String>()
        for (i in 0 until caps.length()) {
            val pkg = caps.optJSONObject(i)?.optString("packageName").orEmpty()
            if (pkg.isNotBlank()) packageNames.add(pkg)
        }
        if (packageNames.isEmpty()) return

        val resetTime = prefs.getString("dailyCapResetTime", "04:00") ?: "04:00"
        val (startMs, endMs, localDate) = dayWindow(resetTime)
        val stats = if (hasUsageAccess(context)) {
            queryForegroundMinutes(context, packageNames, startMs, endMs)
        } else {
            emptyMap()
        }
        val live = AccessibilityUsageTracker.snapshotMinutes(packageNames, startMs)
        val used = packageNames.associateWith { pkg ->
            val key = pkg.lowercase()
            maxOf(stats[pkg] ?: stats[key] ?: 0.0, live[key] ?: live[pkg] ?: 0.0)
        }.filterValues { it > 0.0 }
        val report = used.entries.map { it.key to it.value }
        val result = HardcoreLockApi.reportUsage(context, report, localDate) ?: return
        val locked = JSONArray()
        val apps = result.optJSONArray("apps") ?: JSONArray()
        for (i in 0 until apps.length()) {
            val row = apps.optJSONObject(i) ?: continue
            if (row.optBoolean("capHit", false)) {
                locked.put(row.optString("packageName"))
            }
        }
        prefs.edit().putString("capLockedJson", locked.toString()).apply()
    }

    fun cacheCapsFromConfig(context: Context, config: JSONObject) {
        val caps = config.optJSONArray("dailyCaps") ?: JSONArray()
        context.getSharedPreferences("hardcore_phone_lock", Context.MODE_PRIVATE)
            .edit()
            .putString("dailyCapsJson", caps.toString())
            .putString("dailyCapResetTime", config.optString("dailyCapResetTime", "04:00"))
            .apply()
    }

    private fun dayWindow(resetHhMm: String): Triple<Long, Long, String> {
        val tz = TimeZone.getTimeZone("Europe/Athens")
        val now = Calendar.getInstance(tz)
        val resetParts = resetHhMm.split(":")
        val resetH = resetParts.getOrNull(0)?.toIntOrNull() ?: 4
        val resetM = resetParts.getOrNull(1)?.toIntOrNull() ?: 0
        val resetMinutes = resetH * 60 + resetM
        val nowMinutes = now.get(Calendar.HOUR_OF_DAY) * 60 + now.get(Calendar.MINUTE)

        val start = now.clone() as Calendar
        start.set(Calendar.SECOND, 0)
        start.set(Calendar.MILLISECOND, 0)
        start.set(Calendar.HOUR_OF_DAY, resetH)
        start.set(Calendar.MINUTE, resetM)
        if (nowMinutes < resetMinutes) {
            start.add(Calendar.DAY_OF_YEAR, -1)
        }
        val end = start.clone() as Calendar
        end.add(Calendar.DAY_OF_YEAR, 1)
        val localDate = String.format(
            "%04d-%02d-%02d",
            start.get(Calendar.YEAR),
            start.get(Calendar.MONTH) + 1,
            start.get(Calendar.DAY_OF_MONTH)
        )
        return Triple(start.timeInMillis, end.timeInMillis.coerceAtMost(System.currentTimeMillis()), localDate)
    }

    private fun queryForegroundMinutes(
        context: Context,
        packages: Set<String>,
        startMs: Long,
        endMs: Long,
    ): Map<String, Double> {
        val usm = context.getSystemService(Context.USAGE_STATS_SERVICE) as? UsageStatsManager
            ?: return emptyMap()
        val events = usm.queryEvents(startMs, endMs)
        val event = UsageEvents.Event()
        val openAt = mutableMapOf<String, Long>()
        val totalMs = mutableMapOf<String, Long>()
        val targets = packages.map { it.lowercase() }.toSet()

        while (events.hasNextEvent()) {
            events.getNextEvent(event)
            val pkg = event.packageName?.lowercase() ?: continue
            if (pkg !in targets) continue
            when (event.eventType) {
                UsageEvents.Event.ACTIVITY_RESUMED,
                UsageEvents.Event.MOVE_TO_FOREGROUND -> {
                    openAt.putIfAbsent(pkg, event.timeStamp)
                }
                UsageEvents.Event.ACTIVITY_PAUSED,
                UsageEvents.Event.ACTIVITY_STOPPED,
                UsageEvents.Event.MOVE_TO_BACKGROUND -> {
                    val started = openAt.remove(pkg) ?: continue
                    totalMs[pkg] = (totalMs[pkg] ?: 0L) + (event.timeStamp - started).coerceAtLeast(0L)
                }
            }
        }
        val now = endMs
        for ((pkg, started) in openAt) {
            totalMs[pkg] = (totalMs[pkg] ?: 0L) + (now - started).coerceAtLeast(0L)
        }
        return totalMs.mapValues { (_, ms) -> ms / 60_000.0 }
    }
}
