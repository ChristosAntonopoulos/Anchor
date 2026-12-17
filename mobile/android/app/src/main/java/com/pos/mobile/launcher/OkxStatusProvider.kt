package com.pos.mobile.launcher

import android.content.Context
import android.graphics.Color
import android.os.Handler
import android.os.Looper
import com.pos.mobile.OkxAccountClient
import com.pos.mobile.PosApiClient
import org.json.JSONObject
import java.text.NumberFormat
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.TimeZone

data class OkxAccountSnapshot(
    val balance: Double,
    val currency: String,
    val openTrades: Int,
    val dayPnl: Double,
    val dayPnlPct: Double,
    val updatedAtMs: Long?,
) {
    companion object {
        fun fromJson(json: JSONObject): OkxAccountSnapshot {
            return OkxAccountSnapshot(
                balance = json.optDouble("balance", Double.NaN).takeUnless { it.isNaN() } ?: 0.0,
                currency = json.optString("currency").ifBlank { "USD" },
                openTrades = json.optInt("openTrades", 0),
                dayPnl = json.optDouble("dayPnl", Double.NaN).takeUnless { it.isNaN() } ?: 0.0,
                dayPnlPct = json.optDouble("dayPnlPct", Double.NaN).takeUnless { it.isNaN() } ?: 0.0,
                updatedAtMs = PosApiClient.parseUtcMillis(json.optString("updatedAt").ifBlank { null }),
            )
        }
    }
}

/**
 * Compact Home card for live OKX account equity.
 * Polls every 5 minutes while the provider is alive; HomeActivity also refreshes on resume.
 * On failure keeps last-good and shows "stale" — never crashes the launcher.
 * Account URL stays data-driven (SharedPreferences + optional widget settings.accountUrl).
 */
class OkxStatusProvider(
    private val appContext: Context,
    instance: WidgetInstance,
) : BaseProvider(instance) {
    private val main = Handler(Looper.getMainLooper())
    @Volatile private var state: WidgetUiState<OkxAccountSnapshot> = WidgetUiState.Loading
    @Volatile private var inFlight = false
    @Volatile private var lastGood: OkxAccountSnapshot? = null
    private val poll = object : Runnable {
        override fun run() {
            refresh()
            main.postDelayed(this, POLL_MS)
        }
    }

    init {
        // Optional per-instance override stored as widget settings data.
        val override = instance.settings.optString("accountUrl").trim()
        if (override.isNotBlank()) {
            OkxAccountClient.setAccountUrl(appContext, override)
        }
        refresh()
        main.postDelayed(poll, POLL_MS)
    }

    override fun current(): WidgetUiState<*> = state

    override fun doRefresh() {
        if (inFlight) return
        inFlight = true
        val previous = (state as? WidgetUiState.Content)?.value ?: lastGood
        if (previous != null) {
            state = WidgetUiState.Content(
                value = previous,
                sourceAtMs = previous.updatedAtMs,
                refreshing = true,
                refreshError = null,
                sample = false,
                hideTimestamp = true,
            )
            notifyChanged()
        } else {
            state = WidgetUiState.Loading
            notifyChanged()
        }

        OkxAccountClient.enqueue {
            val fetch = runCatching { OkxAccountClient.fetchAccount(appContext) }
                .getOrElse { OkxAccountClient.AccountFetch.Failed(it.message ?: "Network error") }
            main.post {
                inFlight = false
                when (fetch) {
                    is OkxAccountClient.AccountFetch.Ok -> {
                        val snap = fetch.snapshot
                        lastGood = snap
                        state = WidgetUiState.Content(
                            value = snap,
                            sourceAtMs = snap.updatedAtMs,
                            refreshing = false,
                            refreshError = null,
                            sample = false,
                            hideTimestamp = true,
                        )
                    }
                    is OkxAccountClient.AccountFetch.Failed -> {
                        val keep = lastGood ?: previous
                        if (keep != null) {
                            state = WidgetUiState.Content(
                                value = keep,
                                sourceAtMs = keep.updatedAtMs,
                                refreshing = false,
                                refreshError = "stale",
                                sample = false,
                                hideTimestamp = true,
                            )
                        } else {
                            state = WidgetUiState.Content(
                                value = OkxAccountSnapshot(
                                    balance = 0.0,
                                    currency = "USD",
                                    openTrades = 0,
                                    dayPnl = 0.0,
                                    dayPnlPct = 0.0,
                                    updatedAtMs = null,
                                ),
                                sourceAtMs = null,
                                refreshing = false,
                                refreshError = "stale",
                                sample = false,
                                hideTimestamp = true,
                            )
                        }
                    }
                }
                notifyChanged()
            }
        }
    }

    override fun primaryLabel() = "OKX"

    override fun body(): String {
        val content = state as? WidgetUiState.Content ?: return "Loading OKX…"
        if (lastGood == null && content.refreshError != null) {
            return "Unavailable"
        }
        return formatMoney(content.value.balance, content.value.currency)
    }

    override fun status(): String? {
        val content = state as? WidgetUiState.Content ?: return null
        val snap = content.value
        if (lastGood == null && content.refreshError != null) {
            return "stale"
        }
        val trades = when (snap.openTrades) {
            1 -> "1 open"
            else -> "${snap.openTrades} open"
        }
        val day = formatDayPnl(snap.dayPnl, snap.dayPnlPct, snap.currency)
        val updated = formatUpdatedAthens(snap.updatedAtMs)
        val stale = "stale".takeIf { content.refreshError != null }
        return listOfNotNull(trades, day, updated, stale)
            .joinToString(" · ")
            .ifBlank { null }
    }

    // Tap refreshes; hide the header action to keep the card quiet.
    override fun actionLabel() = null
    override fun primaryAction() = WidgetAction.Refresh(instance.instanceId)

    override fun tapAction(): WidgetAction = WidgetAction.Refresh(instance.instanceId)

    override fun accentColor(): Int? {
        val snap = (state as? WidgetUiState.Content)?.value ?: return null
        return when {
            snap.dayPnl > 0 -> Color.parseColor("#A4CDBB")
            snap.dayPnl < 0 -> Color.parseColor("#E08A8A")
            else -> Color.parseColor("#9AAEA2")
        }
    }

    fun stopPolling() {
        main.removeCallbacks(poll)
    }

    companion object {
        const val POLL_MS = 5 * 60_000L
        private val ATHENS = TimeZone.getTimeZone("Europe/Athens")

        fun formatMoney(amount: Double, currency: String): String {
            val symbol = when (currency.uppercase(Locale.US)) {
                "USD" -> "$"
                "EUR" -> "€"
                else -> "$currency "
            }
            val abs = kotlin.math.abs(amount)
            val formatted = NumberFormat.getNumberInstance(Locale.US).apply {
                minimumFractionDigits = 2
                maximumFractionDigits = 2
            }.format(abs)
            val sign = if (amount < 0) "-" else ""
            return "$sign$symbol$formatted"
        }

        fun formatDayPnl(dayPnl: Double, dayPnlPct: Double, currency: String): String {
            val money = formatMoney(dayPnl, currency)
            val signedMoney = when {
                dayPnl > 0 && !money.startsWith("+") && !money.startsWith("-") -> "+$money"
                else -> money
            }
            val pctPoints = dayPnlPct * 100.0
            val pct = NumberFormat.getNumberInstance(Locale.US).apply {
                minimumFractionDigits = 2
                maximumFractionDigits = 2
            }.format(kotlin.math.abs(pctPoints))
            val pctSigned = when {
                pctPoints > 0 -> "+$pct%"
                pctPoints < 0 -> "-$pct%"
                else -> "$pct%"
            }
            return "$signedMoney ($pctSigned)"
        }

        fun formatUpdatedAthens(updatedAtMs: Long?): String? {
            if (updatedAtMs == null) return null
            val format = SimpleDateFormat("HH:mm", Locale.US)
            format.timeZone = ATHENS
            return "updated ${format.format(Date(updatedAtMs))}"
        }
    }
}
