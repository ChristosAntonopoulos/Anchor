package com.pos.mobile.steps

import android.content.Context
import android.graphics.Color
import android.graphics.Typeface
import android.util.TypedValue
import android.view.Gravity
import android.view.View
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.TextView
import com.pos.mobile.PosApiClient
import com.pos.mobile.launcher.LauncherPalette

/**
 * Small Home overlay: last 7 or 30 local days as a bar chart.
 */
class StepsHistoryOverlay(context: Context) : FrameLayout(context) {
    private val chart = LinearLayout(context)
    private val caption = TextView(context)
    private var days = 7
    private var onClose: (() -> Unit)? = null

    init {
        setBackgroundColor(Color.parseColor("#E6151D1B"))
        isClickable = true
        setOnClickListener { onClose?.invoke() }
        val card = LinearLayout(context).apply {
            orientation = LinearLayout.VERTICAL
            background = LauncherPalette.card()
            setPadding(
                LauncherPalette.dp(this, 16),
                LauncherPalette.dp(this, 14),
                LauncherPalette.dp(this, 16),
                LauncherPalette.dp(this, 14),
            )
            setOnClickListener { /* keep taps inside the card */ }
        }
        val title = TextView(context).apply {
            text = "Daily steps"
            setTextColor(LauncherPalette.text)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 16f)
            typeface = Typeface.create("sans-serif-medium", Typeface.NORMAL)
        }
        val ranges = LinearLayout(context).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
        }
        ranges.addView(rangeChip("7 days", 7))
        ranges.addView(rangeChip("30 days", 30), LinearLayout.LayoutParams(LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT).apply {
            marginStart = LauncherPalette.dp(this@StepsHistoryOverlay, 8)
        })
        caption.setTextColor(LauncherPalette.muted)
        caption.setTextSize(TypedValue.COMPLEX_UNIT_SP, 12f)
        chart.orientation = LinearLayout.HORIZONTAL
        chart.gravity = Gravity.BOTTOM
        chart.minimumHeight = LauncherPalette.dp(this, 120)
        val close = TextView(context).apply {
            text = "Close"
            gravity = Gravity.CENTER
            setTextColor(LauncherPalette.accent)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 13f)
            minHeight = LauncherPalette.dp(this@StepsHistoryOverlay, 36)
            setOnClickListener { onClose?.invoke() }
        }
        card.addView(title)
        card.addView(ranges, LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT).apply {
            topMargin = LauncherPalette.dp(this@StepsHistoryOverlay, 10)
        })
        card.addView(caption, LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT).apply {
            topMargin = LauncherPalette.dp(this@StepsHistoryOverlay, 8)
        })
        card.addView(chart, LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LauncherPalette.dp(this@StepsHistoryOverlay, 132)).apply {
            topMargin = LauncherPalette.dp(this@StepsHistoryOverlay, 8)
        })
        card.addView(close)
        addView(card, LayoutParams(LayoutParams.MATCH_PARENT, LayoutParams.WRAP_CONTENT, Gravity.CENTER).apply {
            marginStart = LauncherPalette.dp(this@StepsHistoryOverlay, 20)
            marginEnd = LauncherPalette.dp(this@StepsHistoryOverlay, 20)
        })
        renderLocal()
        PosApiClient.enqueue {
            val series = StepsApi.pullHistory(context.applicationContext, days)
            post { render(series) }
        }
    }

    fun setOnClose(listener: () -> Unit) {
        onClose = listener
    }

    private fun rangeChip(label: String, value: Int): TextView {
        return TextView(context).apply {
            text = label
            gravity = Gravity.CENTER
            setPadding(
                LauncherPalette.dp(this, 10),
                LauncherPalette.dp(this, 6),
                LauncherPalette.dp(this, 10),
                LauncherPalette.dp(this, 6),
            )
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 12f)
            setOnClickListener {
                days = value
                renderLocal()
                PosApiClient.enqueue {
                    val series = StepsApi.pullHistory(context.applicationContext, days)
                    post { render(series) }
                }
            }
            tag = value
        }
    }

    private fun renderLocal() {
        val local = StepsStore.history(context)
        val series = StepsLogic.lastNDates(days).map { it to (local[it] ?: 0) }
        render(series)
    }

    private fun render(series: List<Pair<String, Int>>) {
        val goal = StepsStore.dailyGoal(context)
        val today = series.lastOrNull()?.second ?: 0
        caption.text = "Today ${StepsLogic.formatTodayLine(today, goal)}"
        chart.removeAllViews()
        val heights = StepsLogic.barHeights(series.map { it.second }, LauncherPalette.dp(this, 112))
        series.forEachIndexed { index, (_, steps) ->
            val col = LinearLayout(context).apply {
                orientation = LinearLayout.VERTICAL
                gravity = Gravity.BOTTOM or Gravity.CENTER_HORIZONTAL
            }
            val bar = View(context).apply {
                background = LauncherPalette.pill(if (steps >= goal) LauncherPalette.accent else LauncherPalette.muted)
            }
            col.addView(bar, LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, heights[index]).apply {
                marginStart = LauncherPalette.dp(this@StepsHistoryOverlay, 1)
                marginEnd = LauncherPalette.dp(this@StepsHistoryOverlay, 1)
            })
            chart.addView(col, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.MATCH_PARENT, 1f))
        }
        highlightRangeChips()
    }

    private fun highlightRangeChips() {
        val card = getChildAt(0) as? LinearLayout ?: return
        val ranges = card.getChildAt(1) as? LinearLayout ?: return
        for (i in 0 until ranges.childCount) {
            val chip = ranges.getChildAt(i) as? TextView ?: continue
            val selected = chip.tag == days
            chip.setTextColor(if (selected) LauncherPalette.onAccent else LauncherPalette.muted)
            chip.background = if (selected) LauncherPalette.pill() else LauncherPalette.pill(LauncherPalette.raised)
        }
    }
}
