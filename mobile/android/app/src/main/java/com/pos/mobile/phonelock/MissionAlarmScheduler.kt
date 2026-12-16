package com.pos.mobile.phonelock

import android.app.AlarmManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.os.Build
import java.util.Calendar
import java.util.TimeZone

object MissionAlarmScheduler {
    private const val REQ_DAILY = 7315
    private const val REQ_RERING = 7316
    const val ACTION_FIRE = "com.pos.mobile.phonelock.MISSION_ALARM_FIRE"
    const val ACTION_RERING = "com.pos.mobile.phonelock.MISSION_ALARM_RERING"

    fun ensureScheduled(context: Context) {
        if (!HardcoreLockPrefs.isMissionAlarmEnabled(context)) {
            cancel(context)
            return
        }
        if (HardcoreLockPrefs.isMissionAckedToday(context)) {
            // Still schedule tomorrow's daily alarm
            scheduleDaily(context)
            cancelReRing(context)
            return
        }
        scheduleDaily(context)
    }

    fun scheduleDaily(context: Context) {
        val alarmMinutes = HardcoreLockPrefs.missionAlarmMinutes(context)
        val next = nextAlarmAtMs(alarmMinutes)
        val am = context.getSystemService(Context.ALARM_SERVICE) as AlarmManager
        val pi = pending(context, REQ_DAILY, ACTION_FIRE)
        try {
            if (Build.VERSION.SDK_INT >= 23) {
                am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, next, pi)
            } else {
                am.setExact(AlarmManager.RTC_WAKEUP, next, pi)
            }
        } catch (_: Exception) {
            am.set(AlarmManager.RTC_WAKEUP, next, pi)
        }
    }

    fun scheduleReRing(context: Context) {
        if (!HardcoreLockPrefs.isMissionAlarmEnabled(context)) return
        if (HardcoreLockPrefs.isMissionAckedToday(context)) {
            cancelReRing(context)
            return
        }
        val minutes = HardcoreLockPrefs.missionReRingMinutes(context)
        val at = System.currentTimeMillis() + minutes * 60_000L
        val am = context.getSystemService(Context.ALARM_SERVICE) as AlarmManager
        val pi = pending(context, REQ_RERING, ACTION_RERING)
        try {
            if (Build.VERSION.SDK_INT >= 23) {
                am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, at, pi)
            } else {
                am.setExact(AlarmManager.RTC_WAKEUP, at, pi)
            }
        } catch (_: Exception) {
            am.set(AlarmManager.RTC_WAKEUP, at, pi)
        }
    }

    fun cancel(context: Context) {
        val am = context.getSystemService(Context.ALARM_SERVICE) as AlarmManager
        am.cancel(pending(context, REQ_DAILY, ACTION_FIRE))
        cancelReRing(context)
    }

    fun cancelReRing(context: Context) {
        val am = context.getSystemService(Context.ALARM_SERVICE) as AlarmManager
        am.cancel(pending(context, REQ_RERING, ACTION_RERING))
    }

    fun fireNow(context: Context) {
        if (!HardcoreLockPrefs.isMissionAlarmEnabled(context)) {
            ensureScheduled(context)
            return
        }
        if (HardcoreLockPrefs.isMissionAckedToday(context)) {
            scheduleDaily(context)
            return
        }
        val intent = Intent(context, MissionAlarmActivity::class.java).apply {
            addFlags(
                Intent.FLAG_ACTIVITY_NEW_TASK
                    or Intent.FLAG_ACTIVITY_CLEAR_TOP
                    or Intent.FLAG_ACTIVITY_SINGLE_TOP
            )
        }
        try {
            context.startActivity(intent)
        } catch (error: Exception) {
            android.util.Log.e("MissionAlarm", "Could not present mission alarm", error)
        }
        // Keep tomorrow's schedule
        scheduleDaily(context)
    }

    private fun nextAlarmAtMs(alarmMinutes: Int): Long {
        val tz = TimeZone.getTimeZone("Europe/Athens")
        val cal = Calendar.getInstance(tz)
        val nowMinutes = cal.get(Calendar.HOUR_OF_DAY) * 60 + cal.get(Calendar.MINUTE)
        val target = Calendar.getInstance(tz).apply {
            set(Calendar.HOUR_OF_DAY, alarmMinutes / 60)
            set(Calendar.MINUTE, alarmMinutes % 60)
            set(Calendar.SECOND, 0)
            set(Calendar.MILLISECOND, 0)
        }
        if (nowMinutes >= alarmMinutes) {
            target.add(Calendar.DAY_OF_YEAR, 1)
        }
        // If within the next few seconds of today's slot and not yet acked, fire soon
        val ts = target.timeInMillis
        return if (ts <= System.currentTimeMillis() + 2_000L) {
            System.currentTimeMillis() + 3_000L
        } else {
            ts
        }
    }

    private fun pending(context: Context, req: Int, action: String): PendingIntent {
        val intent = Intent(context, MissionAlarmReceiver::class.java).setAction(action)
        return PendingIntent.getBroadcast(
            context,
            req,
            intent,
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE
        )
    }
}

class MissionAlarmReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent?) {
        MissionAlarmScheduler.fireNow(context.applicationContext)
    }
}
