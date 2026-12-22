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

    // Wave 2
    private const val KEY_PHYSICAL_KEY = "physicalKeyJson"
    private const val KEY_COOLING_OFF = "coolingOffJson"
    private const val KEY_EMERGENCY_PASS = "emergencyPassJson"
    private const val KEY_MISSION_ALARM = "missionAlarmJson"
    private const val KEY_FOCUS_SESSION = "focusSessionJson"
    private const val KEY_FRICTION = "frictionJson"
    private const val KEY_HABIT_PRICE = "habitPriceJson"
    private const val KEY_WIND_DOWN = "windDownJson"
    private const val KEY_ACTIVE_FOCUS = "activeFocusJson"
    private const val KEY_MISSION_ALARM_STATUS = "missionAlarmStatusJson"
    private const val KEY_REQUIRE_PHYSICAL_KEY = "requirePhysicalKeyForUnlock"
    private const val KEY_MISSION_ACKED_DATE = "missionAlarmAckedLocalDate"
    private const val KEY_FRICTION_PASS_UNTIL = "frictionPassUntilMs"
    private const val KEY_FRICTION_PASS_PKG = "frictionPassPkg"

    // Mandatory morning/night routine lock-in (reuse phone-lock redirect path)
    private const val KEY_ROUTINE_LOCK = "routineLockActive"
    private const val KEY_ROUTINE_MODE = "routineLockMode"
    private const val KEY_OVERRIDE_PAUSE_UNTIL = "overridePauseUntilMs"

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(NAME, Context.MODE_PRIVATE)

    fun isMasterArmed(context: Context): Boolean = PhoneLockHealth.isAccessibilityEnabled(context)

    fun setMasterArmed(context: Context, armed: Boolean) {
        prefs(context).edit().putBoolean(KEY_MASTER_ARMED, armed).apply()
    }

    fun refreshMasterArmed(context: Context) {
        setMasterArmed(context, PhoneLockHealth.isAccessibilityEnabled(context))
    }

    fun isOverridePaused(context: Context): Boolean =
        prefs(context).getLong(KEY_OVERRIDE_PAUSE_UNTIL, 0L) > System.currentTimeMillis()

    fun setOverridePauseUntil(context: Context, untilMs: Long) {
        prefs(context).edit().putLong(KEY_OVERRIDE_PAUSE_UNTIL, untilMs).apply()
    }

    fun isEnabled(context: Context): Boolean = prefs(context).getBoolean(KEY_ENABLED, false)

    fun isStrict(context: Context): Boolean = prefs(context).getBoolean(KEY_STRICT, false)

    fun isLockActive(context: Context): Boolean {
        if (isOverridePaused(context)) return false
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

    // --- Wave 2 accessors ---

    private fun optObject(context: Context, key: String): JSONObject {
        val raw = prefs(context).getString(key, "{}") ?: "{}"
        return try {
            JSONObject(raw)
        } catch (_: Exception) {
            JSONObject()
        }
    }

    fun physicalKeyJson(context: Context): JSONObject = optObject(context, KEY_PHYSICAL_KEY)
    fun coolingOffJson(context: Context): JSONObject = optObject(context, KEY_COOLING_OFF)
    fun emergencyPassJson(context: Context): JSONObject = optObject(context, KEY_EMERGENCY_PASS)
    fun missionAlarmJson(context: Context): JSONObject = optObject(context, KEY_MISSION_ALARM)
    fun focusSessionJson(context: Context): JSONObject = optObject(context, KEY_FOCUS_SESSION)
    fun frictionJson(context: Context): JSONObject = optObject(context, KEY_FRICTION)
    fun habitPriceJson(context: Context): JSONObject = optObject(context, KEY_HABIT_PRICE)
    fun windDownJson(context: Context): JSONObject = optObject(context, KEY_WIND_DOWN)
    fun activeFocusJson(context: Context): JSONObject = optObject(context, KEY_ACTIVE_FOCUS)
    fun missionAlarmStatusJson(context: Context): JSONObject = optObject(context, KEY_MISSION_ALARM_STATUS)

    fun isPhysicalKeyEnabled(context: Context): Boolean =
        physicalKeyJson(context).optBoolean("enabled", false)

    fun requirePhysicalKeyForUnlock(context: Context): Boolean =
        prefs(context).getBoolean(KEY_REQUIRE_PHYSICAL_KEY, false)
            || (isPhysicalKeyEnabled(context) && physicalKeyJson(context).optBoolean("requireForUnlock", true))

    fun allowEmergencyEscape(context: Context): Boolean =
        physicalKeyJson(context).optBoolean("allowEmergencyEscape", true)

    fun isMissionAlarmEnabled(context: Context): Boolean =
        isEnabled(context) && missionAlarmJson(context).optBoolean("enabled", false)

    fun missionAlarmMinutes(context: Context): Int =
        missionAlarmJson(context).optInt("alarmMinutes", 7 * 60 + 15)

    fun missionReRingMinutes(context: Context): Int =
        missionAlarmJson(context).optInt("reRingMinutes", 5).coerceIn(1, 60)

    fun missionSoundSeconds(context: Context): Int =
        missionAlarmJson(context).optInt("soundSeconds", 8).coerceIn(2, 30)

    fun isMissionAckedToday(context: Context): Boolean {
        val status = missionAlarmStatusJson(context)
        if (status.optBoolean("ackedToday", false)) return true
        val localDate = status.optString("localDate", "")
        val stored = prefs(context).getString(KEY_MISSION_ACKED_DATE, "").orEmpty()
        return localDate.isNotBlank() && stored == localDate
    }

    fun setMissionAckedLocalDate(context: Context, localDate: String) {
        prefs(context).edit().putString(KEY_MISSION_ACKED_DATE, localDate).apply()
    }

    fun isFocusSessionEnabled(context: Context): Boolean =
        focusSessionJson(context).optBoolean("enabled", false)

    fun isFocusActive(context: Context): Boolean {
        val focus = activeFocusJson(context)
        if (!focus.optBoolean("active", false)) return false
        val rem = focus.optInt("remainingSeconds", -1)
        if (rem == 0) return false
        return true
    }

    fun setActiveFocus(context: Context, focus: JSONObject?) {
        prefs(context).edit()
            .putString(KEY_ACTIVE_FOCUS, (focus ?: JSONObject()).toString())
            .apply()
    }

    fun isFrictionEnabled(context: Context): Boolean =
        isEnabled(context) && frictionJson(context).optBoolean("enabled", false)

    fun frictionPackages(context: Context): Set<String> {
        val arr = frictionJson(context).optJSONArray("frictionPackages") ?: return emptySet()
        return buildSet {
            for (i in 0 until arr.length()) {
                val p = arr.optString(i)
                if (p.isNotBlank()) add(p.lowercase())
            }
        }
    }

    /** True when friction should gate this package while unlocked. */
    fun shouldApplyFriction(context: Context, packageName: String?): Boolean {
        if (!isFrictionEnabled(context)) return false
        if (packageName.isNullOrBlank()) return false
        val pkg = packageName.lowercase()
        if (HardcoreLockEngine.isAlwaysAllowed(context, pkg)) return false
        if (isLockActive(context)) return false
        val list = frictionPackages(context)
        return if (list.isEmpty()) true else list.contains(pkg)
    }

    fun grantFrictionPass(context: Context, packageName: String, seconds: Int = 8) {
        prefs(context).edit()
            .putString(KEY_FRICTION_PASS_PKG, packageName.lowercase())
            .putLong(KEY_FRICTION_PASS_UNTIL, System.currentTimeMillis() + seconds * 1000L)
            .apply()
    }

    fun hasFrictionPass(context: Context, packageName: String?): Boolean {
        if (packageName.isNullOrBlank()) return false
        val pkg = packageName.lowercase()
        val until = prefs(context).getLong(KEY_FRICTION_PASS_UNTIL, 0L)
        val passPkg = prefs(context).getString(KEY_FRICTION_PASS_PKG, "").orEmpty()
        return passPkg == pkg && System.currentTimeMillis() < until
    }

    fun isWindDownEnabled(context: Context): Boolean =
        isEnabled(context) && windDownJson(context).optBoolean("enabled", false)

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
        val editor = prefs(context).edit()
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

        putWave2From(editor, data)

        val missionStatus = data.optJSONObject("missionAlarmStatus")
        if (missionStatus != null && missionStatus.optBoolean("ackedToday", false)) {
            val ld = missionStatus.optString("localDate", "")
            if (ld.isNotBlank()) editor.putString(KEY_MISSION_ACKED_DATE, ld)
        }

        editor.apply()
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
        val editor = prefs(context).edit()
            .putBoolean(KEY_ENABLED, data.optBoolean("enabled", false))
            .putBoolean(KEY_STRICT, data.optBoolean("strictMode", false))
            .putString(KEY_ALLOWLIST, allowArr.toString())
            .putInt(KEY_HOLD_SECONDS, emergency.optInt("holdSeconds", 8))
            .putString(KEY_ESCAPE_CODE, emergency.optString("code", "7291"))
            .putString(KEY_ON_TRACK_JSON, onTrack.toString())

        putWave2From(editor, data)

        if (active != null) {
            editor.putBoolean(KEY_LOCK_ACTIVE, active.optBoolean("active", false))
            editor.putString(KEY_REASON, active.optString("reason", "Phone lock"))
            editor.putString(KEY_SOURCE, active.optString("source", ""))
            editor.putBoolean(KEY_UNTIL_CHECKLIST, active.optBoolean("untilChecklistDone", false))
            val rem = active.optInt("remainingSeconds", -1)
            editor.putLong(KEY_ENDS_AT, if (rem > 0) System.currentTimeMillis() + rem * 1000L else 0L)
        }
        editor.apply()
    }

    private fun putWave2From(editor: android.content.SharedPreferences.Editor, data: JSONObject) {
        fun putObj(key: String, field: String) {
            val obj = data.optJSONObject(field)
            if (obj != null) editor.putString(key, obj.toString())
        }
        putObj(KEY_PHYSICAL_KEY, "physicalKey")
        putObj(KEY_COOLING_OFF, "coolingOff")
        putObj(KEY_EMERGENCY_PASS, "emergencyPass")
        putObj(KEY_MISSION_ALARM, "missionAlarm")
        putObj(KEY_FOCUS_SESSION, "focusSession")
        putObj(KEY_FRICTION, "friction")
        putObj(KEY_HABIT_PRICE, "habitPrice")
        putObj(KEY_WIND_DOWN, "windDown")
        putObj(KEY_ACTIVE_FOCUS, "activeFocus")
        putObj(KEY_MISSION_ALARM_STATUS, "missionAlarmStatus")
        if (data.has("requirePhysicalKeyForUnlock")) {
            editor.putBoolean(
                KEY_REQUIRE_PHYSICAL_KEY,
                data.optBoolean("requirePhysicalKeyForUnlock", false)
            )
        } else {
            val pk = data.optJSONObject("physicalKey")
            if (pk != null) {
                editor.putBoolean(
                    KEY_REQUIRE_PHYSICAL_KEY,
                    pk.optBoolean("enabled", false) && pk.optBoolean("requireForUnlock", true)
                )
            }
        }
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

    fun isRoutineLockActive(context: Context): Boolean =
        prefs(context).getBoolean(KEY_ROUTINE_LOCK, false)

    /** morning | night */
    fun routineLockMode(context: Context): String =
        prefs(context).getString(KEY_ROUTINE_MODE, "").orEmpty()

    fun setRoutineLock(context: Context, active: Boolean, mode: String?) {
        val editor = prefs(context).edit().putBoolean(KEY_ROUTINE_LOCK, active)
        if (active && !mode.isNullOrBlank()) {
            editor.putString(KEY_ROUTINE_MODE, mode.trim().lowercase())
        } else if (!active) {
            editor.remove(KEY_ROUTINE_MODE)
        }
        editor.apply()
    }
}
