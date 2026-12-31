package com.pos.mobile.steps

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.LocalDate
import java.time.LocalTime
import java.time.ZonedDateTime

class StepsLogicTest {
    @Test
    fun athensCalendarDayRollsAtLocalMidnight() {
        val justBefore = ZonedDateTime.of(LocalDate.of(2026, 12, 31), LocalTime.of(23, 59), StepsLogic.ATHENS)
            .toInstant().toEpochMilli()
        val justAfter = ZonedDateTime.of(LocalDate.of(2027, 1, 1), LocalTime.of(0, 1), StepsLogic.ATHENS)
            .toInstant().toEpochMilli()
        assertEquals("2026-12-31", StepsLogic.localDate(justBefore))
        assertEquals("2027-01-01", StepsLogic.localDate(justAfter))
    }

    @Test
    fun lastSevenDatesEndsToday() {
        val dates = StepsLogic.lastNDates(7, "2026-12-31")
        assertEquals(7, dates.size)
        assertEquals("2026-12-25", dates.first())
        assertEquals("2026-12-31", dates.last())
    }

    @Test
    fun counterStartsAtZeroThenAccumulates() {
        val first = StepsLogic.applyCounter(null, 1000f, "2026-12-31", 50L)
        assertEquals(0, first.todaySteps)
        val later = StepsLogic.applyCounter(first, 1450f, "2026-12-31", 50L)
        assertEquals(450, later.todaySteps)
    }

    @Test
    fun counterResetsOnNewLocalDay() {
        val first = StepsLogic.applyCounter(null, 1000f, "2026-12-31", 50L)
        val walked = StepsLogic.applyCounter(first, 1800f, "2026-12-31", 50L)
        val nextDay = StepsLogic.applyCounter(walked, 1900f, "2027-01-01", 50L)
        assertEquals(0, nextDay.todaySteps)
        assertEquals("2027-01-01", nextDay.localDate)
    }

    @Test
    fun rebootKeepsTodayAndStartsNewBaseline() {
        val first = StepsLogic.applyCounter(null, 5000f, "2026-12-31", 50L)
        val walked = StepsLogic.applyCounter(first, 5600f, "2026-12-31", 50L)
        assertEquals(600, walked.todaySteps)
        val afterReboot = StepsLogic.applyCounter(walked, 12f, "2026-12-31", 99L)
        assertEquals(600, afterReboot.todaySteps)
        val more = StepsLogic.applyCounter(afterReboot, 40f, "2026-12-31", 99L)
        assertEquals(628, more.todaySteps)
    }

    @Test
    fun healthConnectBeatsCounter() {
        assertEquals(1200 to StepsLogic.SOURCE_HEALTH_CONNECT, StepsLogic.preferSource(1200, 800))
        assertEquals(800 to StepsLogic.SOURCE_STEP_COUNTER, StepsLogic.preferSource(null, 800))
        assertEquals(null, StepsLogic.preferSource(null, null))
    }

    @Test
    fun formatsTodayAgainstGoal() {
        assertEquals("4,231 / 8,000", StepsLogic.formatTodayLine(4231, 8000))
        assertEquals(0.5f, StepsLogic.progress(4000, 8000), 0.001f)
        assertTrue(StepsLogic.barHeights(listOf(0, 100, 50), 100)[1] >= StepsLogic.barHeights(listOf(0, 100, 50), 100)[2])
    }
}
