package com.pos.mobile.phonelock

import android.view.accessibility.AccessibilityEvent

/**
 * Foreground minutes from Accessibility window events. UsageStats remains the
 * reconciler; this fills gaps when Usage Access is late or incomplete.
 */
object AccessibilityUsageTracker {
    private val lock = Any()
    private var currentPkg: String? = null
    private var openedAtMs: Long = 0L
    private val totalsMs = mutableMapOf<String, Long>()
    private var windowStartMs: Long = 0L

    fun onEvent(event: AccessibilityEvent?) {
        if (event == null) return
        if (event.eventType != AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED) return
        val pkg = event.packageName?.toString()?.lowercase() ?: return
        onForeground(pkg)
    }

    fun onForeground(packageName: String) {
        val now = System.currentTimeMillis()
        synchronized(lock) {
            closeCurrentLocked(now)
            currentPkg = packageName
            openedAtMs = now
            if (windowStartMs == 0L) windowStartMs = now
        }
    }

    fun snapshotMinutes(packages: Set<String>, startMs: Long): Map<String, Double> {
        val now = System.currentTimeMillis()
        val targets = packages.map { it.lowercase() }.toSet()
        synchronized(lock) {
            if (windowStartMs > 0L && startMs > windowStartMs + 60_000L) {
                // Cap-day rolled; drop stale Accessibility totals.
                totalsMs.clear()
                windowStartMs = startMs
                openedAtMs = now
            }
            closeCurrentLocked(now)
            if (currentPkg != null) {
                openedAtMs = now
            }
            return totalsMs
                .filterKeys { it in targets }
                .mapValues { (_, ms) -> ms / 60_000.0 }
        }
    }

    private fun closeCurrentLocked(now: Long) {
        val pkg = currentPkg ?: return
        if (openedAtMs <= 0L) return
        val delta = (now - openedAtMs).coerceAtLeast(0L)
        totalsMs[pkg] = (totalsMs[pkg] ?: 0L) + delta
        openedAtMs = now
    }
}
