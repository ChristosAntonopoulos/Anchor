package com.pos.mobile.phonelock

import android.app.AlarmManager
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.media.AudioAttributes
import android.media.RingtoneManager
import android.os.Build
import androidx.core.app.NotificationCompat
import com.pos.mobile.R
import java.util.Calendar
import java.util.TimeZone
import java.util.UUID

object OnTrackScheduler {
    private const val REQ = 7211
    private const val CHANNEL = "on_track_checkins"
    private const val NOTIF_ID = 7211

    fun ensureScheduled(context: Context) {
        val onTrack = HardcoreLockPrefs.onTrackJson(context)
        if (!HardcoreLockPrefs.isEnabled(context) || !onTrack.optBoolean("enabled", false)) {
            cancel(context)
            return
        }
        val next = nextFireAtMs(context, onTrack) ?: return
        val am = context.getSystemService(Context.ALARM_SERVICE) as AlarmManager
        val pi = pending(context)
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

    fun cancel(context: Context) {
        val am = context.getSystemService(Context.ALARM_SERVICE) as AlarmManager
        am.cancel(pending(context))
    }

    fun fireNow(context: Context) {
        val onTrack = HardcoreLockPrefs.onTrackJson(context)
        if (!HardcoreLockPrefs.isEnabled(context) || !onTrack.optBoolean("enabled", false)) {
            ensureScheduled(context)
            return
        }
        if (!inFocusWindow(context, onTrack)) {
            ensureScheduled(context)
            return
        }

        val promptId = UUID.randomUUID().toString().replace("-", "")
        val shownAt = System.currentTimeMillis()
        val intent = Intent(context, OnTrackPromptActivity::class.java).apply {
            addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP)
            putExtra(OnTrackPromptActivity.EXTRA_PROMPT_ID, promptId)
            putExtra(OnTrackPromptActivity.EXTRA_SHOWN_AT, shownAt)
        }
        var presented = false
        try {
            context.startActivity(intent)
            presented = true
        } catch (_: Exception) {
        }
        if (!presented) {
            showHeadsUp(context, promptId, shownAt)
        }
        ensureScheduled(context)
    }

    private fun showHeadsUp(context: Context, promptId: String, shownAt: Long) {
        ensureChannel(context)
        val full = Intent(context, OnTrackPromptActivity::class.java).apply {
            putExtra(OnTrackPromptActivity.EXTRA_PROMPT_ID, promptId)
            putExtra(OnTrackPromptActivity.EXTRA_SHOWN_AT, shownAt)
        }
        val fullPi = PendingIntent.getActivity(
            context,
            promptId.hashCode(),
            full,
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE
        )
        val notification = NotificationCompat.Builder(context, CHANNEL)
            .setSmallIcon(R.drawable.ic_stat_anchor)
            .setContentTitle(context.getString(R.string.on_track_title))
            .setContentText("Quick check — are you on track?")
            .setPriority(NotificationCompat.PRIORITY_MAX)
            .setCategory(NotificationCompat.CATEGORY_ALARM)
            .setAutoCancel(true)
            .setContentIntent(fullPi)
            .setFullScreenIntent(fullPi, true)
            .build()
        val nm = context.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        nm.notify(NOTIF_ID, notification)
    }

    private fun ensureChannel(context: Context) {
        if (Build.VERSION.SDK_INT < 26) return
        val nm = context.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        val channel = NotificationChannel(
            CHANNEL,
            context.getString(R.string.on_track_channel_name),
            NotificationManager.IMPORTANCE_HIGH
        ).apply {
            description = context.getString(R.string.on_track_channel_description)
            setSound(
                RingtoneManager.getDefaultUri(RingtoneManager.TYPE_NOTIFICATION),
                AudioAttributes.Builder()
                    .setUsage(AudioAttributes.USAGE_NOTIFICATION_EVENT)
                    .setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION)
                    .build()
            )
        }
        nm.createNotificationChannel(channel)
    }

    fun inFocusWindow(context: Context, onTrack: org.json.JSONObject = HardcoreLockPrefs.onTrackJson(context)): Boolean {
        val tz = TimeZone.getTimeZone("Europe/Athens")
        val cal = Calendar.getInstance(tz)
        val minutes = cal.get(Calendar.HOUR_OF_DAY) * 60 + cal.get(Calendar.MINUTE)
        val day = cal.get(Calendar.DAY_OF_WEEK) // 1=Sun
        val javaDay = day - 1 // 0=Sun … 6=Sat
        val activeDays = onTrack.optJSONArray("activeDays")
        val days = mutableListOf<Int>()
        if (activeDays != null) {
            for (i in 0 until activeDays.length()) days.add(activeDays.optInt(i))
        } else {
            days.addAll(listOf(1, 2, 3, 4, 5, 6))
        }
        if (days.isNotEmpty() && !days.contains(javaDay)) return false
        val start = onTrack.optInt("startMinutes", 9 * 60)
        val end = onTrack.optInt("endMinutes", 19 * 60)
        return PhoneLockTime.inWindow(minutes, start, end)
    }

    private fun nextFireAtMs(context: Context, onTrack: org.json.JSONObject): Long? {
        val interval = onTrack.optInt("intervalMinutes", 30).coerceIn(1, 240)
        val tz = TimeZone.getTimeZone("Europe/Athens")
        val cal = Calendar.getInstance(tz)
        // Align to interval grid within the day
        val minutes = cal.get(Calendar.HOUR_OF_DAY) * 60 + cal.get(Calendar.MINUTE)
        val start = onTrack.optInt("startMinutes", 9 * 60)
        val end = onTrack.optInt("endMinutes", 19 * 60)

        fun atMinutes(dayOffset: Int, minuteOfDay: Int): Long {
            val c = Calendar.getInstance(tz)
            c.add(Calendar.DAY_OF_YEAR, dayOffset)
            c.set(Calendar.HOUR_OF_DAY, minuteOfDay / 60)
            c.set(Calendar.MINUTE, minuteOfDay % 60)
            c.set(Calendar.SECOND, 0)
            c.set(Calendar.MILLISECOND, 0)
            return c.timeInMillis
        }

        // Search next 8 days for next slot
        for (dayOffset in 0..7) {
            val probe = Calendar.getInstance(tz).apply { add(Calendar.DAY_OF_YEAR, dayOffset) }
            val javaDay = probe.get(Calendar.DAY_OF_WEEK) - 1
            val activeDays = onTrack.optJSONArray("activeDays")
            val days = mutableListOf<Int>()
            if (activeDays != null) {
                for (i in 0 until activeDays.length()) days.add(activeDays.optInt(i))
            } else {
                days.addAll(listOf(1, 2, 3, 4, 5, 6))
            }
            if (days.isNotEmpty() && !days.contains(javaDay)) continue

            var slot = start
            while (slot < end) {
                if (dayOffset == 0 && slot <= minutes) {
                    slot += interval
                    continue
                }
                val ts = atMinutes(dayOffset, slot)
                if (ts > System.currentTimeMillis() + 5_000L) return ts
                slot += interval
            }
        }
        return System.currentTimeMillis() + interval * 60_000L
    }

    private fun pending(context: Context): PendingIntent {
        val intent = Intent(context, OnTrackAlarmReceiver::class.java)
        return PendingIntent.getBroadcast(
            context,
            REQ,
            intent,
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE
        )
    }
}

object PhoneLockTime {
    fun inWindow(nowMinutes: Int, start: Int, end: Int): Boolean {
        if (start == end) return true
        return if (start < end) nowMinutes >= start && nowMinutes < end
        else nowMinutes >= start || nowMinutes < end
    }
}

class OnTrackAlarmReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent?) {
        OnTrackScheduler.fireNow(context.applicationContext)
    }
}
