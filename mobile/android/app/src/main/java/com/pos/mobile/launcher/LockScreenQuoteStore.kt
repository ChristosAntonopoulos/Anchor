package com.pos.mobile.launcher

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject

/**
 * Offline cache + persisted shuffle cycle for lock-screen quotes.
 */
object LockScreenQuoteStore {
    private const val PREFS = "pos_lock_quotes"
    private const val KEY_QUOTES = "quotesJson"
    private const val KEY_TIMEOUT = "timeoutSeconds"
    private const val KEY_SYNCED_AT = "syncedAt"
    private const val KEY_ORDER = "orderIds"
    private const val KEY_CURSOR = "cursor"
    private const val KEY_LAST = "lastShownId"
    private const val KEY_ADVANCED_AT = "advancedAt"
    private const val ADVANCE_DEBOUNCE_MS = 400L

    fun quotes(context: Context): List<LockScreenQuote> {
        val raw = prefs(context).getString(KEY_QUOTES, null) ?: return LockScreenQuoteLogic.FALLBACK
        return parseStored(raw).ifEmpty { LockScreenQuoteLogic.FALLBACK }
    }

    fun timeoutMs(context: Context): Long {
        val seconds = LockScreenQuoteLogic.clampTimeoutSeconds(
            prefs(context).getInt(KEY_TIMEOUT, LockScreenQuoteLogic.DEFAULT_TIMEOUT_SECONDS),
        )
        return seconds * 1000L
    }

    fun syncedAt(context: Context): Long = prefs(context).getLong(KEY_SYNCED_AT, 0L)

    fun hasSyncedCatalog(context: Context): Boolean {
        val raw = prefs(context).getString(KEY_QUOTES, null)
        return !raw.isNullOrBlank() && parseStored(raw).isNotEmpty()
    }

    fun writeCatalog(context: Context, snapshot: LockScreenQuoteLogic.CatalogSnapshot) {
        val array = JSONArray()
        snapshot.quotes.forEach { quote ->
            array.put(
                JSONObject()
                    .put("id", quote.id)
                    .put("text", quote.text)
                    .put("author", quote.author),
            )
        }
        val previous = readCycle(context)
        val nextCycle = LockScreenQuoteLogic.reconcileCycle(snapshot.quotes, previous)
        prefs(context).edit()
            .putString(KEY_QUOTES, array.toString())
            .putInt(KEY_TIMEOUT, snapshot.timeoutSeconds)
            .putLong(KEY_SYNCED_AT, System.currentTimeMillis())
            .putString(KEY_ORDER, JSONArray(nextCycle.orderIds).toString())
            .putInt(KEY_CURSOR, nextCycle.cursor)
            .putString(KEY_LAST, nextCycle.lastShownId)
            .apply()
    }

    fun current(context: Context): LockScreenQuote {
        val pool = quotes(context)
        return LockScreenQuoteLogic.currentOrFirst(pool, readCycle(context))
    }

    /** Advance the shuffled cycle once per lock. Debounced so duplicate SCREEN_OFF is a no-op. */
    @Synchronized
    fun advanceOnLock(context: Context): LockScreenQuote {
        val now = System.currentTimeMillis()
        val lastAdvance = prefs(context).getLong(KEY_ADVANCED_AT, 0L)
        if (now - lastAdvance < ADVANCE_DEBOUNCE_MS) {
            return current(context)
        }
        val pool = quotes(context)
        val (quote, next) = LockScreenQuoteLogic.advance(pool, readCycle(context))
        writeCycle(context, next, now)
        return quote
    }

    private fun readCycle(context: Context): LockScreenQuoteLogic.CycleState {
        val prefs = prefs(context)
        val order = mutableListOf<String>()
        val raw = prefs.getString(KEY_ORDER, null)
        if (!raw.isNullOrBlank()) {
            try {
                val array = JSONArray(raw)
                for (i in 0 until array.length()) {
                    val id = array.optString(i)
                    if (id.isNotBlank()) order.add(id)
                }
            } catch (_: Exception) {
            }
        }
        return LockScreenQuoteLogic.CycleState(
            orderIds = order,
            cursor = prefs.getInt(KEY_CURSOR, 0),
            lastShownId = prefs.getString(KEY_LAST, null),
        )
    }

    private fun writeCycle(context: Context, state: LockScreenQuoteLogic.CycleState, advancedAt: Long) {
        prefs(context).edit()
            .putString(KEY_ORDER, JSONArray(state.orderIds).toString())
            .putInt(KEY_CURSOR, state.cursor)
            .putString(KEY_LAST, state.lastShownId)
            .putLong(KEY_ADVANCED_AT, advancedAt)
            .apply()
    }

    private fun parseStored(raw: String): List<LockScreenQuote> {
        return try {
            val array = JSONArray(raw)
            val quotes = mutableListOf<LockScreenQuote>()
            for (i in 0 until array.length()) {
                val obj = array.optJSONObject(i) ?: continue
                val text = obj.optString("text").trim()
                val author = obj.optString("author").trim()
                if (text.isEmpty() || author.isEmpty()) continue
                quotes.add(
                    LockScreenQuote(
                        id = obj.optString("id").ifBlank { "q$i" },
                        text = text,
                        author = author,
                    ),
                )
            }
            quotes
        } catch (_: Exception) {
            emptyList()
        }
    }

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
}
