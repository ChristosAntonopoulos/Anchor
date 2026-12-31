package com.pos.mobile.steps

import android.content.Context
import android.graphics.Typeface
import android.util.TypedValue
import android.view.Gravity
import android.view.View
import android.widget.LinearLayout
import android.widget.TextView
import com.pos.mobile.launcher.LauncherPalette

/**
 * Compact Home row: today's steps versus the stored goal. Fits without adding a fourth widget card.
 */
class StepsHomeStrip(context: Context) : LinearLayout(context) {
    private val label: TextView
    private val fill: View
    private val track: LinearLayout

    var onOpenHistory: (() -> Unit)? = null
    var onRequestPermission: (() -> Unit)? = null

    init {
        orientation = VERTICAL
        val padH = LauncherPalette.dp(this, 0)
        setPadding(padH, LauncherPalette.dp(this, 2), padH, LauncherPalette.dp(this, 2))
        label = TextView(context).apply {
            setTextColor(LauncherPalette.muted)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 12f)
            typeface = Typeface.create("sans-serif-medium", Typeface.NORMAL)
            letterSpacing = 0.04f
            includeFontPadding = false
            gravity = Gravity.CENTER_VERTICAL
            minHeight = LauncherPalette.dp(this@StepsHomeStrip, 22)
        }
        track = LinearLayout(context).apply {
            orientation = HORIZONTAL
            background = LauncherPalette.pill(LauncherPalette.hairline)
            minimumHeight = LauncherPalette.dp(this@StepsHomeStrip, 3)
        }
        fill = View(context).apply {
            background = LauncherPalette.pill(LauncherPalette.accent)
        }
        track.addView(fill, LayoutParams(0, LauncherPalette.dp(this, 3), 0f))
        addView(label, LayoutParams(LayoutParams.MATCH_PARENT, LayoutParams.WRAP_CONTENT))
        addView(track, LayoutParams(LayoutParams.MATCH_PARENT, LauncherPalette.dp(this, 3)).apply {
            topMargin = LauncherPalette.dp(this@StepsHomeStrip, 4)
        })
        isClickable = true
        isFocusable = true
        setOnClickListener {
            if (StepsPermission.needsPrompt(context)) {
                onRequestPermission?.invoke()
            } else {
                onOpenHistory?.invoke()
            }
        }
        bind()
    }

    fun bind() {
        val needs = StepsPermission.needsPrompt(context)
        if (needs) {
            label.text = "Allow steps to count today"
            label.setTextColor(LauncherPalette.accent)
            contentDescription = StepsPermission.promptCopy(context)
            setFill(0f)
            track.visibility = GONE
            return
        }
        track.visibility = VISIBLE
        val today = StepsLogic.localDate()
        val steps = if (StepsStore.todayDate(context) == today) StepsStore.todaySteps(context) else 0
        val goal = StepsStore.dailyGoal(context)
        label.setTextColor(LauncherPalette.muted)
        label.text = "Steps  ${StepsLogic.formatTodayLine(steps, goal)}"
        contentDescription = "Today ${StepsLogic.formatSteps(steps)} of ${StepsLogic.formatSteps(goal)} steps. Open history."
        setFill(StepsLogic.progress(steps, goal))
    }

    private fun setFill(progress: Float) {
        val params = fill.layoutParams as LayoutParams
        params.weight = progress.coerceIn(0f, 1f)
        fill.layoutParams = params
        val rest = track.getChildAt(1)
        if (rest == null) {
            val spacer = View(context)
            track.addView(spacer, LayoutParams(0, LayoutParams.MATCH_PARENT, 1f - progress.coerceIn(0f, 1f)))
        } else {
            val restParams = rest.layoutParams as LayoutParams
            restParams.weight = 1f - progress.coerceIn(0f, 1f)
            rest.layoutParams = restParams
        }
    }
}
