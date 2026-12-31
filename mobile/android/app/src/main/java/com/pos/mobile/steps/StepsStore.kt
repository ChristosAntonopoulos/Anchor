package com.pos.mobile.steps

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject

object StepsStore {
    private const val PREFS = "anchor_steps"
    private const val KEY_ASKED = "askedPermission"
    private const val KEY_BACKFILLED = "backfilledAt"
    private const val KEY_TODAY = "todaySteps"
    private const val KEY_TODAY_DATE = "todayDate"
    private const val KEY_SOURCE = "todaySource"
    private const val KEY_GOAL = "dailyGoal"
    private const val KEY_HISTORY = "history"
    private const val KEY_COUNTER_DATE = "counterDate"
    private const val KEY_BASELINE = "dayBaseline"
    private const val KEY_LAST_COUNTER = "lastCounter"
    private const val KEY_BOOT = "bootStamp"
    private const val KEY_CARRIED = "carriedSteps"
    private const val KEY_LAST_REPORT = "lastReportAt"
    private const val KEY_LAST_REPORT_STEPS = "lastReportSteps"

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(PREFS, Context.MODE_PRIVATE)

    fun askedPermission(context: Context): Boolean = prefs(context).getBoolean(KEY_ASKED, false)

    fun markAskedPermission(context: Context) {
        prefs(context).edit().putBoolean(KEY_ASKED, true).apply()
    }

    fun backfilled(context: Context): Boolean = prefs(context).getLong(KEY_BACKFILLED, 0L) > 0L

    fun markBackfilled(context: Context) {
        prefs(context).edit().putLong(KEY_BACKFILLED, System.currentTimeMillis()).apply()
    }

    fun todaySteps(context: Context): Int = prefs(context).getInt(KEY_TODAY, 0)

    fun todayDate(context: Context): String = prefs(context).getString(KEY_TODAY_DATE, "") ?: ""

    fun todaySource(context: Context): String = prefs(context).getString(KEY_SOURCE, "") ?: ""

    fun dailyGoal(context: Context): Int = prefs(context).getInt(KEY_GOAL, StepsLogic.DEFAULT_GOAL)

    fun setGoal(context: Context, goal: Int) {
        prefs(context).edit().putInt(KEY_GOAL, goal.coerceAtLeast(1)).apply()
    }

    fun writeToday(context: Context, date: String, steps: Int, source: String) {
        prefs(context).edit()
            .putString(KEY_TODAY_DATE, date)
            .putInt(KEY_TODAY, steps.coerceAtLeast(0))
            .putString(KEY_SOURCE, source)
            .apply()
        upsertHistory(context, date, steps)
    }

    fun history(context: Context): Map<String, Int> {
        val raw = prefs(context).getString(KEY_HISTORY, "[]") ?: "[]"
        return try {
            val array = JSONArray(raw)
            buildMap {
                for (i in 0 until array.length()) {
                    val item = array.optJSONObject(i) ?: continue
                    val date = item.optString("date")
                    if (date.isNotBlank()) put(date, item.optInt("steps", 0))
                }
            }
        } catch (_: Exception) {
            emptyMap()
        }
    }

    fun upsertHistory(context: Context, date: String, steps: Int) {
        val map = history(context).toMutableMap()
        map[date] = steps.coerceAtLeast(0)
        val keep = StepsLogic.lastNDates(30).toSet()
        val array = JSONArray()
        map.filterKeys { it in keep }.toSortedMap().forEach { (day, value) ->
            array.put(JSONObject().put("date", day).put("steps", value))
        }
        prefs(context).edit().putString(KEY_HISTORY, array.toString()).apply()
    }

    fun counterState(context: Context): StepsLogic.CounterState? {
        val p = prefs(context)
        val date = p.getString(KEY_COUNTER_DATE, null) ?: return null
        return StepsLogic.CounterState(
            localDate = date,
            dayBaseline = p.getFloat(KEY_BASELINE, 0f),
            lastCounter = p.getFloat(KEY_LAST_COUNTER, 0f),
            todaySteps = p.getInt(KEY_TODAY, 0),
            bootStamp = p.getLong(KEY_BOOT, 0L),
            carriedSteps = p.getInt(KEY_CARRIED, 0),
        )
    }

    fun writeCounter(context: Context, state: StepsLogic.CounterState) {
        prefs(context).edit()
            .putString(KEY_COUNTER_DATE, state.localDate)
            .putFloat(KEY_BASELINE, state.dayBaseline)
            .putFloat(KEY_LAST_COUNTER, state.lastCounter)
            .putLong(KEY_BOOT, state.bootStamp)
            .putInt(KEY_CARRIED, state.carriedSteps)
            .apply()
    }

    fun lastReportAt(context: Context): Long = prefs(context).getLong(KEY_LAST_REPORT, 0L)

    fun lastReportSteps(context: Context): Int = prefs(context).getInt(KEY_LAST_REPORT_STEPS, -1)

    fun markReported(context: Context, steps: Int) {
        prefs(context).edit()
            .putLong(KEY_LAST_REPORT, System.currentTimeMillis())
            .putInt(KEY_LAST_REPORT_STEPS, steps)
            .apply()
    }
}
