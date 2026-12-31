package com.pos.mobile.steps

import java.text.NumberFormat
import java.time.LocalDate
import java.time.ZoneId
import java.util.Locale

/**
 * Pure step math: Athens calendar days, counter rollover, display, and history bars.
 */
object StepsLogic {
    val ATHENS: ZoneId = ZoneId.of("Europe/Athens")
    const val DEFAULT_GOAL = 8000
    const val SOURCE_HEALTH_CONNECT = "health_connect"
    const val SOURCE_STEP_COUNTER = "step_counter"

    data class CounterState(
        val localDate: String,
        val dayBaseline: Float,
        val lastCounter: Float,
        val todaySteps: Int,
        val bootStamp: Long,
        val carriedSteps: Int = 0,
    )

    fun localDate(nowMs: Long = System.currentTimeMillis(), zone: ZoneId = ATHENS): String =
        LocalDate.ofInstant(java.time.Instant.ofEpochMilli(nowMs), zone).toString()

    fun lastNDates(days: Int, today: String = localDate()): List<String> {
        val end = LocalDate.parse(today)
        return (days - 1 downTo 0).map { end.minusDays(it.toLong()).toString() }
    }

    /**
     * TYPE_STEP_COUNTER is cumulative since boot. Convert to a local-day total.
     * Reboot (counter drops or boot stamp changes) starts a new baseline without losing today's stored steps.
     */
    fun applyCounter(
        previous: CounterState?,
        counter: Float,
        today: String,
        bootStamp: Long,
    ): CounterState {
        if (previous == null) {
            return CounterState(today, counter, counter, 0, bootStamp, 0)
        }
        val rebooted = bootStamp != previous.bootStamp || counter + 0.5f < previous.lastCounter
        if (today != previous.localDate) {
            return CounterState(today, counter, counter, 0, bootStamp, 0)
        }
        if (rebooted) {
            val carried = previous.todaySteps
            return CounterState(today, counter, counter, carried, bootStamp, carried)
        }
        val delta = (counter - previous.dayBaseline).toInt().coerceAtLeast(0)
        return CounterState(
            today,
            previous.dayBaseline,
            counter,
            previous.carriedSteps + delta,
            previous.bootStamp,
            previous.carriedSteps,
        )
    }

    fun formatSteps(steps: Int): String =
        NumberFormat.getIntegerInstance(Locale.US).format(steps.coerceAtLeast(0))

    fun formatTodayLine(steps: Int, goal: Int): String =
        "${formatSteps(steps)} / ${formatSteps(goal.coerceAtLeast(1))}"

    fun progress(steps: Int, goal: Int): Float {
        if (goal <= 0) return 0f
        return (steps.toFloat() / goal.toFloat()).coerceIn(0f, 1f)
    }

    fun barHeights(values: List<Int>, maxPx: Int): List<Int> {
        val peak = (values.maxOrNull() ?: 0).coerceAtLeast(1)
        return values.map { value ->
            if (value <= 0) 2 else ((value.toFloat() / peak) * maxPx).toInt().coerceAtLeast(3)
        }
    }

    fun preferSource(healthConnect: Int?, counter: Int?): Pair<Int, String>? {
        if (healthConnect != null) return healthConnect to SOURCE_HEALTH_CONNECT
        if (counter != null) return counter to SOURCE_STEP_COUNTER
        return null
    }
}
