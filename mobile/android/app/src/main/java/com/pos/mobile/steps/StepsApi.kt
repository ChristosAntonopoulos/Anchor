package com.pos.mobile.steps

import android.content.Context
import com.pos.mobile.PosApiClient
import org.json.JSONObject

object StepsApi {
    private const val TAG = "StepsApi"
    private const val MIN_REPORT_MS = 4 * 60_000L
    private const val MIN_STEP_DELTA = 40

    fun enqueueSync(context: Context, force: Boolean = false) {
        val app = context.applicationContext
        PosApiClient.enqueue { sync(app, force) }
    }

    fun sync(context: Context, force: Boolean = false) {
        val app = context.applicationContext
        try {
            StepsCollector.collectToday(app)
            maybeBackfill(app)
            reportToday(app, force)
            pullToday(app)
        } catch (error: Exception) {
            android.util.Log.w(TAG, "Steps sync failed; Home keeps local cache", error)
        }
    }

    fun pullHistory(context: Context, days: Int): List<Pair<String, Int>> {
        val dates = StepsLogic.lastNDates(days)
        return try {
            val envelope = PosApiClient.getJson(context, "steps?from=${dates.first()}&to=${dates.last()}")
            val data = envelope.optJSONObject("data") ?: envelope
            val goal = data.optInt("dailyGoal", 0)
            if (goal > 0) StepsStore.setGoal(context, goal)
            val items = data.optJSONArray("items")
            val remote = mutableMapOf<String, Int>()
            if (items != null) {
                for (i in 0 until items.length()) {
                    val item = items.optJSONObject(i) ?: continue
                    val date = item.optString("date")
                    if (date.isNotBlank()) {
                        remote[date] = item.optInt("steps", 0)
                        StepsStore.upsertHistory(context, date, item.optInt("steps", 0))
                    }
                }
            }
            dates.map { date -> date to (remote[date] ?: StepsStore.history(context)[date] ?: 0) }
        } catch (_: Exception) {
            val local = StepsStore.history(context)
            dates.map { date -> date to (local[date] ?: 0) }
        }
    }

    private fun maybeBackfill(context: Context) {
        if (StepsStore.backfilled(context)) return
        if (!HealthConnectSteps.hasPermission(context)) return
        val dates = StepsLogic.lastNDates(30)
        val values = HealthConnectSteps.readRange(context, dates)
        if (values.isEmpty()) return
        values.forEach { (date, steps) ->
            StepsStore.upsertHistory(context, date, steps)
            report(context, date, steps, StepsLogic.SOURCE_HEALTH_CONNECT)
        }
        StepsStore.markBackfilled(context)
    }

    private fun reportToday(context: Context, force: Boolean) {
        val date = StepsLogic.localDate()
        if (StepsStore.todayDate(context) != date) return
        val steps = StepsStore.todaySteps(context)
        val source = StepsStore.todaySource(context).ifBlank { StepsLogic.SOURCE_STEP_COUNTER }
        val age = System.currentTimeMillis() - StepsStore.lastReportAt(context)
        val delta = kotlin.math.abs(steps - StepsStore.lastReportSteps(context))
        if (!force && age in 0 until MIN_REPORT_MS && delta < MIN_STEP_DELTA) return
        if (report(context, date, steps, source)) {
            StepsStore.markReported(context, steps)
        }
    }

    private fun report(context: Context, date: String, steps: Int, source: String): Boolean {
        return try {
            PosApiClient.postJson(
                context,
                "steps/report",
                JSONObject().put("date", date).put("steps", steps).put("source", source),
            )
            true
        } catch (error: Exception) {
            android.util.Log.w(TAG, "Report $date failed", error)
            false
        }
    }

    private fun pullToday(context: Context) {
        try {
            val envelope = PosApiClient.getJson(context, "steps/today")
            val data = envelope.optJSONObject("data") ?: return
            val goal = data.optInt("dailyGoal", 0)
            if (goal > 0) StepsStore.setGoal(context, goal)
        } catch (_: Exception) {
        }
        try {
            val envelope = PosApiClient.getJson(context, "steps/settings")
            val data = envelope.optJSONObject("data") ?: return
            val goal = data.optInt("dailyGoal", 0)
            if (goal > 0) StepsStore.setGoal(context, goal)
        } catch (_: Exception) {
        }
    }
}
