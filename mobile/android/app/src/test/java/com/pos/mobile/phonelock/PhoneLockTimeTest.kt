package com.pos.mobile.phonelock

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class PhoneLockTimeTest {
    @Test
    fun inWindow_sameDay() {
        assertTrue(PhoneLockTime.inWindow(9 * 60, 9 * 60, 19 * 60))
        assertTrue(PhoneLockTime.inWindow(12 * 60, 9 * 60, 19 * 60))
        assertFalse(PhoneLockTime.inWindow(19 * 60, 9 * 60, 19 * 60))
        assertFalse(PhoneLockTime.inWindow(8 * 60, 9 * 60, 19 * 60))
    }

    @Test
    fun inWindow_overnightBedtime() {
        // 00:00–07:15 as start=0 end=435 is same-day; overnight would be 22:00–07:15
        assertTrue(PhoneLockTime.inWindow(23 * 60, 22 * 60, 7 * 60 + 15))
        assertTrue(PhoneLockTime.inWindow(3 * 60, 22 * 60, 7 * 60 + 15))
        assertFalse(PhoneLockTime.inWindow(10 * 60, 22 * 60, 7 * 60 + 15))
    }

    @Test
    fun shouldBlock_alwaysAllowsDialer() {
        // Engine constants only — no Android Context
        assertTrue(HardcoreLockEngine.ALWAYS_ALLOW.contains("com.google.android.dialer"))
        assertTrue(HardcoreLockEngine.ALWAYS_ALLOW.contains("com.pos.mobile"))
        assertTrue(HardcoreLockEngine.isStrictBlocked("com.android.settings"))
        assertTrue(HardcoreLockEngine.isStrictBlocked("com.google.android.packageinstaller"))
    }
}
