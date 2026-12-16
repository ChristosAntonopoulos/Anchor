package com.pos.mobile.phonelock

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject

/**
 * Local cache of phone-lock config/status for AccessibilityService (offline-tolerant).
 */
object HardcoreLockPrefs {
    private const val NAME = "hardcore_phone_lock"
    private const val KEY_ENABLED = "enabled"
    private const val KEY_STRICT = "strictMode"
    private const val KEY_LOCK_ACTIVE = "lockActive"
    private const val KEY_REASON = "reason"
    private const val KEY_SOURCE = "source"
    private const val KEY_ENDS_AT = "endsAtMs"
    private const val KEY_UNTIL_CHECKLIST = "untilChecklist"
    private const val KEY_CHECKLIST_REMAINING = "checklistRemaining"
    private const val KEY_CHECKLIST_JSON = "checklistJson"
    private const val KEY_ALLOWLIST = "allowlistJson"
    private const val KEY_CAP_LOCKED = "capLockedJson"
    private const val KEY_HOLD_SECONDS = "holdSeconds"
    private const val KEY_ESCAPE_CODE = "escapeCode"
    private const val KEY_ON_TRACK_JSON = "onTrackJson"
    private const val KEY_LAST_SYNC = "lastSyncMs"
    private const val KEY_MASTER_ARMED = "masterArmed"

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(NAME, Context.MODE_PRIVATE)

    fun isMasterArmed(context: Context): Boolean =
        prefs(context).getBoolean(KEY_MASTER_ARMED, false)

    fun setMasterArmed(context: Context, armed: Boolean) {
        prefs(context).edit().putBoolean(KEY_MASTER_ARMED, armed).apply()
    }

    fun isEnabled(context: Context): Boolean = prefs(context).getBoolean(KEY_ENABLED, false)

    fun isStrict(context: Context): Boolean = prefs(context).getBoolean(KEY_STRICT, false)

    fun isLockActive(context: Context): Boolean {
        if (!isEnabled(context) || !isMasterArmed(context)) return false
        if (!prefs(context).getBoolean(KEY_LOCK_ACTIVE, false)) return false
        val ends = prefs(context).getLong(KEY_ENDS_AT, 0L)
        if (ends > 0L && System.currentTimeMillis() >= ends) return false
        if (prefs(context).getBoolean(KEY_UNTIL_CHECKLIST, false)
            && prefs(context).getInt(KEY_CHECKLIST_REMAINING, 0) <= 0
        ) {
            return false
        }
        return true
    }

    fun reason(context: Context): String =
        prefs(context).getString(KEY_REASON, "Phone lock").orEmpty()

    fun source(context: Context): String =
        prefs(context).getString(KEY_SOURCE, "").orEmpty()

    fun endsAtMs(context: Context): Long = prefs(context).getLong(KEY_ENDS_AT, 0L)

    fun checklistRemaining(context: Context): Int =
        prefs(context).getInt(KEY_CHECKLIST_REMAINING, 0)

    fun checklistTitles(context: Context): List<String> {
        val raw = prefs(context).getString(KEY_CHECKLIST_JSON, "[]") ?: "[]"
        return try {
            val arr = JSONArray(raw)
            (0 until arr.length()).mapNotNull { arr.optString(it).takeIf { s -> s.isNotBlank() } }
        } catch (_: Exception) {
            emptyList()
        }
    }

    fun remainingSeconds(context: Context): Int? {
        val ends = endsAtMs(context)
        if (ends <= 0L) return null
        return ((ends - System.currentTimeMillis()) / 1000L).toInt().coerceAtLeast(0)
    }

    fun allowlist(context: Context): Set<String> {
        val raw = prefs(context).getString(KEY_ALLOWLIST, "[]") ?: "[]"
        return try {
            val arr = JSONArray(raw)
            buildSet {
                for (i in 0 until arr.length()) {
                    val p = arr.optString(i)
                    if (p.isNotBlank()) add(p.lowercase())
                }
                // Always protect calls + Anchor locally even if API cache is stale.
                addAll(HardcoreLockEngine.ALWAYS_ALLOW.map { it.lowercase() })
            }
        } catch (_: Exception) {
            HardcoreLockEngine.ALWAYS_ALLOW.map { it.lowercase() }.toSet()
        }
    }

    fun capLocked(context: Context): Set<String> {
        val raw = prefs(context).getString(KEY_CAP_LOCKED, "[]") ?: "[]"
        return try {
            val arr = JSONArray(raw)
            buildSet {
                for (i in 0 until arr.length()) {
                    val p = arr.optString(i)
                    if (p.isNotBlank()) add(p.lowercase())
                }
            }
        } catch (_: Exception) {
            emptySet()
        }
    }

    fun holdSeconds(context: Context): Int = prefs(context).getInt(KEY_HOLD_SECONDS, 8)

    fun escapeCode(context: Context): String =
        prefs(context).getString(KEY_ESCAPE_CODE, "7291").orEmpty()

    fun onTrackJson(context: Context): JSONObject {
        val raw = prefs(context).getString(KEY_ON_TRACK_JSON, "{}") ?: "{}"
        return try {
            JSONObject(raw)
        } catch (_: Exception) {
            JSONObject()
        }
    }

    fun applyStatus(context: Context, data: JSONObject) {
        val allow = data.optJSONArray("allowlistPackages") ?: JSONArray()
        val caps = data.optJSONArray("capLockedPackages") ?: JSONArray()
        val titles = data.optJSONArray("checklistTitles") ?: JSONArray()
        val emergency = data.optJSONObject("emergency") ?: JSONObject()
        val onTrack = data.optJSONObject("onTrack") ?: JSONObject()
        val endsAtUtc = data.opt("remainingSeconds")
        val endsAtMs = when (endsAtUtc) {
            is Number -> {
                val secs = endsAtUtc.toInt()
                if (secs > 0) System.currentTimeMillis() + secs * 1000L else 0L
            }
            else -> 0L
        }
        prefs(context).edit()
            .putBoolean(KEY_ENABLED, data.optBoolean("enabled", false))
            .putBoolean(KEY_STRICT, data.optBoolean("strictMode", false))
            .putBoolean(KEY_LOCK_ACTIVE, data.optBoolean("lockActive", false))
            .putString(KEY_REASON, data.optString("reason", "Phone lock"))
            .putString(KEY_SOURCE, data.optString("source", ""))
            .putLong(KEY_ENDS_AT, endsAtMs)
            .putBoolean(KEY_UNTIL_CHECKLIST, data.optBoolean("untilChecklistDone", false))
            .putInt(KEY_CHECKLIST_REMAINING, data.optInt("checklistRemaining", 0))
            .putString(KEY_CHECKLIST_JSON, titles.toString())
            .putString(KEY_ALLOWLIST, allow.toString())
            .putString(KEY_CAP_LOCKED, caps.toString())
            .putInt(KEY_HOLD_SECONDS, emergency.optInt("holdSeconds", 8))
            .putString(KEY_ESCAPE_CODE, emergency.optString("code", "7291"))
            .putString(KEY_ON_TRACK_JSON, onTrack.toString())
            .putLong(KEY_LAST_SYNC, System.currentTimeMillis())
            .apply()
    }

    fun applyConfig(context: Context, data: JSONObject) {
        val allowArr = JSONArray()
        val allowlist = data.optJSONArray("allowlist")
        if (allowlist != null) {
            for (i in 0 until allowlist.length()) {
                val pkg = allowlist.optJSONObject(i)?.optString("packageName").orEmpty()
                if (pkg.isNotBlank()) allowArr.put(pkg)
            }
        }
        val emergency = data.optJSONObject("emergency") ?: JSONObject()
        val onTrack = data.optJSONObject("onTrack") ?: JSONObject()
        val active = data.optJSONObject("activeLock")
        prefs(context).edit()
            .putBoolean(KEY_ENABLED, data.optBoolean("enabled", false))
            .putBoolean(KEY_STRICT, data.optBoolean("strictMode", false))
            .putString(KEY_ALLOWLIST, allowArr.toString())
            .putInt(KEY_HOLD_SECONDS, emergency.optInt("holdSeconds", 8))
            .putString(KEY_ESCAPE_CODE, emergency.optString("code", "7291"))
            .putString(KEY_ON_TRACK_JSON, onTrack.toString())
            .apply {
                if (active != null) {
                    putBoolean(KEY_LOCK_ACTIVE, active.optBoolean("active", false))
                    putString(KEY_REASON, active.optString("reason", "Phone lock"))
                    putString(KEY_SOURCE, active.optString("source", ""))
                    putBoolean(KEY_UNTIL_CHECKLIST, active.optBoolean("untilChecklistDone", false))
                    val rem = active.optInt("remainingSeconds", -1)
                    putLong(KEY_ENDS_AT, if (rem > 0) System.currentTimeMillis() + rem * 1000L else 0L)
                }
            }
            .apply()
    }

    fun setLocalLock(
        context: Context,
        active: Boolean,
        reason: String,
        source: String,
        endsAtMs: Long = 0L,
    ) {
        prefs(context).edit()
            .putBoolean(KEY_LOCK_ACTIVE, active)
            .putString(KEY_REASON, reason)
            .putString(KEY_SOURCE, source)
            .putLong(KEY_ENDS_AT, endsAtMs)
            .putBoolean(KEY_UNTIL_CHECKLIST, false)
            .apply()
    }
}
