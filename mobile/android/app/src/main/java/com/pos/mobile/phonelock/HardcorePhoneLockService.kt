package com.pos.mobile.phonelock

import android.accessibilityservice.AccessibilityService
import android.accessibilityservice.AccessibilityServiceInfo
import android.content.Intent
import android.os.Handler
import android.os.Looper
import android.view.accessibility.AccessibilityEvent
import com.pos.mobile.PosApiClient

/**
 * Watches foreground window package changes and redirects blocked apps to [HardcoreLockActivity].
 */
class HardcorePhoneLockService : AccessibilityService() {
    private val mainHandler = Handler(Looper.getMainLooper())
    private var lastBlockedPkg: String? = null
    private var lastBlockAtMs = 0L
    private var lastSyncAtMs = 0L

    private val syncTick = object : Runnable {
        override fun run() {
            PosApiClient.enqueue {
                HardcoreLockApi.syncStatus(applicationContext)
                UsageCapMonitor.reconcileAndReport(applicationContext)
                OnTrackScheduler.ensureScheduled(applicationContext)
            }
            mainHandler.postDelayed(this, 45_000L)
        }
    }

    override fun onServiceConnected() {
        super.onServiceConnected()
        serviceInfo = serviceInfo?.apply {
            eventTypes = AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED or
                AccessibilityEvent.TYPE_WINDOW_CONTENT_CHANGED
            feedbackType = AccessibilityServiceInfo.FEEDBACK_GENERIC
            flags = flags or AccessibilityServiceInfo.FLAG_REPORT_VIEW_IDS or
                AccessibilityServiceInfo.FLAG_RETRIEVE_INTERACTIVE_WINDOWS
            notificationTimeout = 80
        }
        HardcoreLockPrefs.setMasterArmed(applicationContext, true)
        mainHandler.removeCallbacks(syncTick)
        mainHandler.post(syncTick)
        PosApiClient.enqueue {
            HardcoreLockApi.syncConfig(applicationContext)
            HardcoreLockApi.syncStatus(applicationContext)
            OnTrackScheduler.ensureScheduled(applicationContext)
        }
        android.util.Log.i(TAG, "Hardcore phone lock accessibility connected")
    }

    override fun onAccessibilityEvent(event: AccessibilityEvent?) {
        if (event == null) return
        if (event.eventType != AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED
            && event.eventType != AccessibilityEvent.TYPE_WINDOW_CONTENT_CHANGED
        ) {
            return
        }
        val pkg = event.packageName?.toString() ?: return
        if (pkg == packageName) return
        if (pkg == HardcoreLockActivity::class.java.`package`?.name) return

        // Debounce repeated events for same package
        val now = System.currentTimeMillis()
        if (pkg == lastBlockedPkg && now - lastBlockAtMs < 700L) return

        if (now - lastSyncAtMs > 20_000L) {
            lastSyncAtMs = now
            PosApiClient.enqueue { HardcoreLockApi.syncStatus(applicationContext) }
        }

        if (!HardcoreLockEngine.shouldBlock(applicationContext, pkg)) return

        lastBlockedPkg = pkg
        lastBlockAtMs = now
        HardcoreLockEngine.presentLockScreen(applicationContext, pkg)
    }

    override fun onInterrupt() {
        // no-op
    }

    override fun onUnbind(intent: Intent?): Boolean {
        mainHandler.removeCallbacks(syncTick)
        HardcoreLockPrefs.setMasterArmed(applicationContext, false)
        return super.onUnbind(intent)
    }

    override fun onDestroy() {
        mainHandler.removeCallbacks(syncTick)
        super.onDestroy()
    }

    companion object {
        private const val TAG = "HardcorePhoneLockSvc"
    }
}
