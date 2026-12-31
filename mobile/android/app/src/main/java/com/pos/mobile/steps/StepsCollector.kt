package com.pos.mobile.steps

import android.content.Context

object StepsCollector {
    fun collectToday(context: Context): Pair<Int, String>? {
        val today = StepsLogic.localDate()
        val health = if (HealthConnectSteps.hasPermission(context)) {
            HealthConnectSteps.readDay(context, today)
        } else {
            null
        }
        val counter = readCounterToday(context, today)
        val chosen = StepsLogic.preferSource(health, counter) ?: return cachedToday(context, today)
        StepsStore.writeToday(context, today, chosen.first, chosen.second)
        return chosen
    }

    private fun readCounterToday(context: Context, today: String): Int? {
        if (!StepsPermission.activityRecognitionGranted(context)) return null
        if (!StepCounterReader.available(context)) return null
        val sample = StepCounterReader.readOnce(context) ?: return cachedCounter(context, today)
        val next = StepsLogic.applyCounter(
            previous = StepsStore.counterState(context),
            counter = sample,
            today = today,
            bootStamp = StepCounterReader.bootStamp(),
        )
        StepsStore.writeCounter(context, next)
        return next.todaySteps
    }

    private fun cachedCounter(context: Context, today: String): Int? {
        val state = StepsStore.counterState(context) ?: return null
        return if (state.localDate == today) state.todaySteps else 0
    }

    private fun cachedToday(context: Context, today: String): Pair<Int, String>? {
        if (StepsStore.todayDate(context) != today) return null
        val source = StepsStore.todaySource(context).ifBlank { return null }
        return StepsStore.todaySteps(context) to source
    }
}
