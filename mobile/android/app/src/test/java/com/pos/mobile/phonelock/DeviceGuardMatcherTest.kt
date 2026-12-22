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
        assertNotNull(
            BannedInstallMatcher.haystackHits(
                "WhatsApp Messenger Install About this app In-app purchases",
                rules,
            )
        )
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
        assertTrue(BannedInstallMatcher.isPlayHome("For you Top charts WhatsApp Messenger Install"))
        assertFalse(BannedInstallMatcher.isPlayHome("WhatsApp Messenger Install About this app"))
        assertNull(
            BannedInstallMatcher.haystackHits(
                "For you Top charts Categories recommended for you",
                rules,
            )
        )
    }

    @Test
    fun playHomeCardsAdsAndReviewsDoNotBlockOnWhatsAppMention() {
        val rules = BannedInstallMatcher.DEFAULT_RULES
        assertNull(
            BannedInstallMatcher.haystackHits(
                "For you Top charts Categories WhatsApp Messenger Install Instagram",
                rules,
            )
        )
        assertNull(
            BannedInstallMatcher.haystackHits(
                "Sponsored ad WhatsApp Messenger Install Chat with friends",
                rules,
            )
        )
        assertNull(
            BannedInstallMatcher.haystackHits(
                "Instagram Install About this app Ratings and reviews I switched from WhatsApp",
                rules,
            )
        )
        assertNull(
            BannedInstallMatcher.haystackHits(
                "Search results for messaging WhatsApp Messenger Telegram Install",
                rules,
            )
        )
        assertNotNull(
            BannedInstallMatcher.haystackHits(
                "WhatsApp Messenger Uninstall About this app com.whatsapp",
                rules,
            )
        )
        assertNotNull(
            BannedInstallMatcher.haystackHits(
                "Do you want to install WhatsApp? com.whatsapp",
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
        assertNull(AdultSiteMatcher.keywordHit("https://en.wikipedia.org/wiki/Sussex", keywords))
        assertNull(AdultSiteMatcher.keywordHit("essexporn.example", listOf("porn")))
        assertNull(AdultSiteMatcher.keywordHit("notpornhub.example", listOf("pornhub")))
        assertEquals("porn", AdultSiteMatcher.keywordHit("free-porn.example", listOf("porn")))
        assertEquals("pornhub", AdultSiteMatcher.keywordHit("pornhub.com", listOf("pornhub")))
    }

    @Test
    fun adultKeywordsUseChromeUrlBarOnly() {
        val domains = AdultBlocklistFallback.DOMAINS
        val keywords = AdultBlocklistFallback.KEYWORDS
        assertTrue(
            AdultSiteGuard.shouldBlockUrlBar(
                "https://www.pornhub.com/view",
                "Wikipedia",
                "harmless article",
                domains,
                keywords,
            )
        )
        assertTrue(
            AdultSiteGuard.shouldBlockUrlBar(
                "free porn videos",
                "New tab",
                "",
                domains,
                keywords,
            )
        )
        assertFalse(
            AdultSiteGuard.shouldBlockUrlBar(
                "https://en.wikipedia.org/wiki/Sussex",
                "Watch free porn videos",
                "This page mentions porn and pornhub in the article body",
                domains,
                keywords,
            )
        )
        assertFalse(
            AdultSiteGuard.shouldBlockUrlBar(
                "",
                "pornhub.com",
                "free porn videos",
                domains,
                keywords,
            )
        )
    }
}
