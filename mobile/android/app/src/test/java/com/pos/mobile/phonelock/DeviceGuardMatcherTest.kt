package com.pos.mobile.phonelock

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class DeviceGuardMatcherTest {
    @Test
    fun booPackageIsVerifiedPlayId() {
        assertEquals("enterprises.dating.boo", BannedInstallMatcher.DEFAULT_RULES[0].packageName)
        assertTrue(BannedInstallMatcher.isBannedPackage("enterprises.dating.boo", BannedInstallMatcher.DEFAULT_RULES))
        assertTrue(BannedInstallMatcher.isBannedPackage("com.whatsapp", BannedInstallMatcher.DEFAULT_RULES))
        assertTrue(BannedInstallMatcher.isBannedPackage("com.whatsapp.w4b", BannedInstallMatcher.DEFAULT_RULES))
        assertFalse(BannedInstallMatcher.isBannedPackage("com.android.chrome", BannedInstallMatcher.DEFAULT_RULES))
    }

    @Test
    fun playHaystackMatchesPackageAndSearch() {
        val rules = BannedInstallMatcher.DEFAULT_RULES
        assertNotNull(BannedInstallMatcher.haystackHits("Install enterprises.dating.boo", rules))
        assertNotNull(BannedInstallMatcher.haystackHits("WhatsApp Messenger Install", rules))
        assertNotNull(BannedInstallMatcher.haystackHits("search boo dating app", rules))
        assertNull(BannedInstallMatcher.haystackHits("Play Store home recommended for you", rules))
        assertNull(BannedInstallMatcher.haystackHits("Halloween boo stickers", rules))
        assertNull(
            BannedInstallMatcher.haystackHits(
                "For you Top charts Categories WhatsApp Messenger Instagram",
                rules,
            )
        )
        assertTrue(BannedInstallMatcher.isPlayHome("For you Top charts Categories"))
        assertFalse(BannedInstallMatcher.isPlayHome("WhatsApp Messenger Install About this app"))
        assertNull(
            BannedInstallMatcher.haystackHits(
                "For you Top charts Categories recommended for you",
                rules,
            )
        )
    }

    @Test
    fun adultDomainAndKeywordMatching() {
        val domains = AdultBlocklistFallback.DOMAINS
        val keywords = AdultBlocklistFallback.KEYWORDS
        assertTrue(AdultSiteMatcher.isBlocked("https://www.pornhub.com/view", domains, keywords))
        assertTrue(AdultSiteMatcher.isBlocked("xvideos.com", domains, keywords))
        assertTrue(AdultSiteMatcher.isBlocked("free porn videos", domains, keywords))
        assertTrue(AdultSiteMatcher.isBlocked("https://example.xxx", domains, keywords))
        assertFalse(AdultSiteMatcher.isBlocked("https://en.wikipedia.org/wiki/Sussex", domains, keywords))
        assertFalse(AdultSiteMatcher.isBlocked("data analysis tutorial", domains, keywords))
        assertFalse(AdultSiteMatcher.isBlocked("chrome://newtab", domains, keywords))
    }
}
