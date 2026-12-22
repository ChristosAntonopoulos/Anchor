package com.pos.mobile.phonelock

import android.app.NotificationManager
import android.content.Context
import android.os.Build

/**
 * Single writer for NotificationManager interruption filter.
 * Wind-down and lock-face mute share saved/restore state so one cannot
 * clobber the other.
 */
object DndOwner {
    private const val PREFS = "hardcore_phone_lock"
    private const val KEY_WIND = "dndWindDown"
    private const val KEY_MUTE = "dndLockMute"
    private const val KEY_SAVED = "dndSavedFilter"

    fun applyWindDown(context: Context, wantDnd: Boolean) {
        prefs(context).edit().putBoolean(KEY_WIND, wantDnd).apply()
        reconcile(context)
    }

    fun setLockFaceMuted(context: Context, muted: Boolean) {
        prefs(context).edit().putBoolean(KEY_MUTE, muted).apply()
        reconcile(context)
    }

    fun isLockFaceMuted(context: Context): Boolean =
        prefs(context).getBoolean(KEY_MUTE, false)

    fun toggleLockFaceMute(context: Context): Boolean {
        if (!hasPolicy(context)) return false
        setLockFaceMuted(context, !isLockFaceMuted(context))
        return true
    }

    fun reconcile(context: Context) {
        if (!hasPolicy(context) || Build.VERSION.SDK_INT < Build.VERSION_CODES.M) return
        val nm = context.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        val wind = prefs(context).getBoolean(KEY_WIND, false)
        val mute = prefs(context).getBoolean(KEY_MUTE, false)
        try {
            if (wind || mute) {
                if (!prefs(context).contains(KEY_SAVED)) {
                    prefs(context).edit().putInt(KEY_SAVED, nm.currentInterruptionFilter).apply()
                }
                nm.setInterruptionFilter(NotificationManager.INTERRUPTION_FILTER_PRIORITY)
            } else {
                val restore = prefs(context).getInt(KEY_SAVED, NotificationManager.INTERRUPTION_FILTER_ALL)
                nm.setInterruptionFilter(restore)
                prefs(context).edit().remove(KEY_SAVED).apply()
            }
        } catch (error: Exception) {
            android.util.Log.w("DndOwner", "DND reconcile failed", error)
        }
    }

    private fun hasPolicy(context: Context): Boolean {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.M) return true
        return try {
            val nm = context.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
            nm.isNotificationPolicyAccessGranted
        } catch (_: Exception) {
            false
        }
    }

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
}
