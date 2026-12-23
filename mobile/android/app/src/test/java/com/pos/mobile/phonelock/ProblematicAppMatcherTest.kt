package com.pos.mobile.phonelock

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class ProblematicAppMatcherTest {
    @Test
    fun defaultsIncludeChromeAndInstagram() {
        val rules = ProblematicAppMatcher.DEFAULT_RULES
        assertTrue(ProblematicAppMatcher.isProblematic("com.android.chrome", rules))
        assertTrue(ProblematicAppMatcher.isProblematic("com.chrome.beta", rules))
        assertTrue(ProblematicAppMatcher.isProblematic("com.instagram.android", rules))
        assertFalse(ProblematicAppMatcher.isProblematic("com.pos.mobile", rules))
        assertFalse(ProblematicAppMatcher.isProblematic("com.whatsapp", rules))
    }

    @Test
    fun disabledRuleDoesNotMatch() {
        val rules = listOf(
            ProblematicAppRule("com.instagram.android", "Instagram", enabled = false),
        )
        assertFalse(ProblematicAppMatcher.isProblematic("com.instagram.android", rules))
    }

    @Test
    fun keyboardAndSystemUiAreTransient() {
        assertTrue(ProblematicAppMatcher.isTransientSystemPackage("com.android.systemui"))
        assertTrue(ProblematicAppMatcher.isTransientSystemPackage("com.google.android.inputmethod.latin"))
        assertFalse(ProblematicAppMatcher.isTransientSystemPackage("com.android.chrome"))
    }
}
