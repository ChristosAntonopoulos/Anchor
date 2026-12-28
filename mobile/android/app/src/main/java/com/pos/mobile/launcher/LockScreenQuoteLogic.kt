package com.pos.mobile.launcher

import org.json.JSONArray
import org.json.JSONObject
import kotlin.random.Random

/**
 * Pure lock-quote helpers: parse, format, timeout clamp, shuffled non-repeating cycle.
 * The 100-quote catalog lives on the API; this only formats and rotates whatever is cached.
 */
object LockScreenQuoteLogic {
    const val DEFAULT_TIMEOUT_SECONDS = 18
    const val MIN_TIMEOUT_SECONDS = 10
    const val MAX_TIMEOUT_SECONDS = 60

    /** Small offline fallback used only until the first successful sync. */
    val FALLBACK: List<LockScreenQuote> = listOf(
        LockScreenQuote(
            id = "fallback-epictetus-master",
            text = "No man is free who is not master of himself.",
            author = "Epictetus",
        ),
        LockScreenQuote(
            id = "fallback-marcus-be-one",
            text = "Waste no more time arguing about what a good man should be. Be one.",
            author = "Marcus Aurelius",
        ),
        LockScreenQuote(
            id = "fallback-seneca-present",
            text = "True happiness is to enjoy the present, without anxious dependence upon the future.",
            author = "Seneca",
        ),
    )

    data class CycleState(
        val orderIds: List<String>,
        val cursor: Int,
        val lastShownId: String?,
    )

    data class CatalogSnapshot(
        val quotes: List<LockScreenQuote>,
        val timeoutSeconds: Int,
    )

    fun clampTimeoutSeconds(raw: Int?): Int {
        val value = raw ?: DEFAULT_TIMEOUT_SECONDS
        return value.coerceIn(MIN_TIMEOUT_SECONDS, MAX_TIMEOUT_SECONDS)
    }

    fun formatQuote(text: String): String {
        val trimmed = text.trim()
            .removePrefix("\"").removeSuffix("\"")
            .removePrefix("\u201C").removeSuffix("\u201D")
            .removePrefix("\u2018").removeSuffix("\u2019")
            .trim()
        return "\u201C$trimmed\u201D"
    }

    fun formatAuthor(author: String): String = "\u2014 ${author.trim()}"

    fun parseCatalog(body: String): CatalogSnapshot? {
        return try {
            val root = JSONObject(body)
            val data = root.optJSONObject("data") ?: root
            val items = data.optJSONArray("items") ?: data.optJSONArray("quotes") ?: JSONArray()
            val quotes = mutableListOf<LockScreenQuote>()
            for (i in 0 until items.length()) {
                val obj = items.optJSONObject(i) ?: continue
                val text = obj.optString("text").trim()
                val author = obj.optString("author").trim()
                if (text.isEmpty() || author.isEmpty()) continue
                val id = obj.optString("id").ifBlank { "q$i" }
                quotes.add(LockScreenQuote(id = id, text = text, author = author))
            }
            if (quotes.isEmpty()) return null
            CatalogSnapshot(
                quotes = quotes,
                timeoutSeconds = clampTimeoutSeconds(
                    if (data.has("timeoutSeconds")) data.optInt("timeoutSeconds") else null,
                ),
            )
        } catch (_: Exception) {
            null
        }
    }

    fun reconcileCycle(
        quotes: List<LockScreenQuote>,
        previous: CycleState?,
        random: Random = Random.Default,
    ): CycleState {
        val ids = quotes.map { it.id }
        if (ids.isEmpty()) {
            return CycleState(emptyList(), 0, previous?.lastShownId)
        }
        val previousIds = previous?.orderIds.orEmpty()
        val sameSet = previousIds.size == ids.size && previousIds.toSet() == ids.toSet()
        if (sameSet && previous != null && previous.cursor in 0..ids.size) {
            return previous.copy(orderIds = previousIds.filter { it in ids.toSet() }.ifEmpty { shuffle(ids, previous.lastShownId, random) })
        }
        return CycleState(
            orderIds = shuffle(ids, previous?.lastShownId, random),
            cursor = 0,
            lastShownId = previous?.lastShownId,
        )
    }

    fun advance(
        quotes: List<LockScreenQuote>,
        state: CycleState,
        random: Random = Random.Default,
    ): Pair<LockScreenQuote, CycleState> {
        val byId = quotes.associateBy { it.id }
        val pool = quotes.ifEmpty { FALLBACK }
        var order = state.orderIds.filter { byId.containsKey(it) }
        var cursor = state.cursor
        if (order.isEmpty() || cursor >= order.size) {
            order = shuffle(pool.map { it.id }, state.lastShownId, random)
            cursor = 0
        }
        var nextId = order[cursor]
        if (nextId == state.lastShownId && pool.size > 1) {
            val swapWith = ((cursor + 1) until order.size).firstOrNull { order[it] != state.lastShownId }
            if (swapWith != null) {
                val mutable = order.toMutableList()
                val tmp = mutable[cursor]
                mutable[cursor] = mutable[swapWith]
                mutable[swapWith] = tmp
                order = mutable
                nextId = order[cursor]
            } else {
                order = shuffle(pool.map { it.id }, state.lastShownId, random)
                cursor = 0
                nextId = order[cursor]
            }
        }
        val quote = byId[nextId] ?: pool.first()
        val nextCursor = cursor + 1
        val nextState = if (nextCursor >= order.size) {
            CycleState(
                orderIds = shuffle(pool.map { it.id }, quote.id, random),
                cursor = 0,
                lastShownId = quote.id,
            )
        } else {
            CycleState(orderIds = order, cursor = nextCursor, lastShownId = quote.id)
        }
        return quote to nextState
    }

    fun currentOrFirst(quotes: List<LockScreenQuote>, state: CycleState): LockScreenQuote {
        val pool = quotes.ifEmpty { FALLBACK }
        val shown = state.lastShownId?.let { id -> pool.firstOrNull { it.id == id } }
        return shown ?: pool.first()
    }

    private fun shuffle(ids: List<String>, avoidFirst: String?, random: Random): List<String> {
        if (ids.size <= 1) return ids
        val mutable = ids.toMutableList()
        mutable.shuffle(random)
        if (avoidFirst != null && mutable.first() == avoidFirst) {
            val swap = mutable.indexOfFirst { it != avoidFirst }
            if (swap > 0) {
                val tmp = mutable[0]
                mutable[0] = mutable[swap]
                mutable[swap] = tmp
            }
        }
        return mutable
    }
}
