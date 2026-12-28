package com.pos.mobile.launcher

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import kotlin.random.Random

class LockScreenQuoteLogicTest {
    private val quotes = (1..8).map {
        LockScreenQuote(id = "q$it", text = "Quote $it", author = "Author $it")
    }

    @Test
    fun formatUsesCurlyQuotesAndEmDashAuthor() {
        assertEquals("\u201CKnow thyself.\u201D", LockScreenQuoteLogic.formatQuote("Know thyself."))
        assertEquals("\u201CAlready quoted.\u201D", LockScreenQuoteLogic.formatQuote("\u201CAlready quoted.\u201D"))
        assertEquals("\u2014 Seneca", LockScreenQuoteLogic.formatAuthor("Seneca"))
    }

    @Test
    fun parseCatalogReadsApiEnvelope() {
        val body = """
            {"success":true,"data":{"items":[
              {"id":"a1","text":"Be one.","author":"Marcus Aurelius"}
            ],"count":1,"timeoutSeconds":20}}
        """.trimIndent()
        val snap = LockScreenQuoteLogic.parseCatalog(body)
        requireNotNull(snap)
        assertEquals(1, snap.quotes.size)
        assertEquals("Be one.", snap.quotes[0].text)
        assertEquals(20, snap.timeoutSeconds)
    }

    @Test
    fun timeoutClamps() {
        assertEquals(18, LockScreenQuoteLogic.clampTimeoutSeconds(null))
        assertEquals(10, LockScreenQuoteLogic.clampTimeoutSeconds(2))
        assertEquals(60, LockScreenQuoteLogic.clampTimeoutSeconds(90))
    }

    @Test
    fun cycleVisitsEveryQuoteWithoutImmediateRepeat() {
        var state = LockScreenQuoteLogic.CycleState(emptyList(), 0, null)
        val seen = mutableListOf<String>()
        repeat(quotes.size) {
            val (quote, next) = LockScreenQuoteLogic.advance(quotes, state, Random(7))
            if (seen.isNotEmpty()) {
                assertNotEquals(seen.last(), quote.id)
            }
            seen.add(quote.id)
            state = next
        }
        assertEquals(quotes.map { it.id }.toSet(), seen.toSet())
        val (wrap, _) = LockScreenQuoteLogic.advance(quotes, state, Random(11))
        assertNotEquals(seen.last(), wrap.id)
    }

    @Test
    fun fallbackIsSmallAndNotTheFullCatalog() {
        assertTrue(LockScreenQuoteLogic.FALLBACK.size in 1..5)
        assertFalse(LockScreenQuoteLogic.FALLBACK.any { it.text.length > 200 })
    }
}
