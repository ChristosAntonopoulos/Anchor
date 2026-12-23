package com.pos.mobile.phonelock

import android.accessibilityservice.AccessibilityService
import android.accessibilityservice.AccessibilityServiceInfo
import android.accessibilityservice.AccessibilityWindowInfo
import android.content.Intent
import android.os.Handler
import android.os.Looper
import android.view.accessibility.AccessibilityEvent
import com.pos.mobile.PosApiClient

/**
 * Watches foreground window package changes and redirects blocked apps to [HardcoreLockActivity].
 * Also gates friction opens and fails active focus sessions.
 */
class HardcorePhoneLockService : AccessibilityService() {
    private val mainHandler = Handler(Looper.getMainLooper())
    private var lastBlockedPkg: String? = null
    private var lastBlockAtMs = 0L
    private var lastFrictionPkg: String? = null
    private var lastFrictionAtMs = 0L
    private var lastSyncAtMs = 0L
    private var lastGuardAtMs = 0L
    private var packageReceiver: PackageChangeReceiver? = null
    private lateinit var chordDetector: OverrideChordDetector

    private val syncTick = object : Runnable {
        override fun run() {
            PosApiClient.enqueue {
                HardcoreLockApi.syncStatus(applicationContext)
                HardcoreLockApi.syncConfig(applicationContext)
                DeviceGuardApi.sync(applicationContext)
                BannedInstallGuard.sweepInstalled(applicationContext)
                PhoneLockWatchdog.heartbeat(applicationContext)
                OnTrackScheduler.ensureScheduled(applicationContext)
                MissionAlarmScheduler.ensureScheduled(applicationContext)
                WindDownHelper.tick(applicationContext)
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
                AccessibilityServiceInfo.FLAG_RETRIEVE_INTERACTIVE_WINDOWS or
                AccessibilityServiceInfo.FLAG_REQUEST_FILTER_KEY_EVENTS
            notificationTimeout = 80
        }
        HardcoreLockPrefs.refreshMasterArmed(applicationContext)
        chordDetector = OverrideChordDetector(DeviceGuardPrefs.overrideChordHoldMs(applicationContext)) {
            OverrideActivity.present(applicationContext)
        }
        try {
            // Single PACKAGE_ADDED owner: share the process receiver with the FGS.
            packageReceiver = PackageChangeReceiver.register(applicationContext)
        } catch (error: Exception) {
            android.util.Log.w(TAG, "Could not register package receiver", error)
        }
        mainHandler.removeCallbacks(syncTick)
        mainHandler.post(syncTick)
        PosApiClient.enqueue {
            HardcoreLockApi.syncConfig(applicationContext)
            HardcoreLockApi.syncStatus(applicationContext)
            DeviceGuardApi.sync(applicationContext)
            BannedInstallGuard.sweepInstalled(applicationContext)
            OnTrackScheduler.ensureScheduled(applicationContext)
            MissionAlarmScheduler.ensureScheduled(applicationContext)
            WindDownHelper.tick(applicationContext)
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
        AccessibilityUsageTracker.onEvent(event)
        val pkg = event.packageName?.toString() ?: return
        val root = rootInActiveWindow
        // Overlay is independent of the Phone Lock master switch; Accessibility is enough.
        ProblematicAppOverlay.sync(this, resolveAppPackage(pkg))
        if (HardcoreLockPrefs.isOverridePaused(applicationContext)) return
        if (pkg == packageName) return

        val now = System.currentTimeMillis()
        if (handleDeviceGuards(pkg, root, event, now)) {
            ProblematicAppOverlay.hide(this)
            return
        }

        // Debounce repeated events for same package
        if (pkg == lastBlockedPkg && now - lastBlockAtMs < 700L) return

        if (now - lastSyncAtMs > 20_000L) {
            lastSyncAtMs = now
            PosApiClient.enqueue {
                HardcoreLockApi.syncStatus(applicationContext)
                DeviceGuardApi.sync(applicationContext)
            }
        }

        // Mandatory morning/night: bounce back into Anchor (calls still allowed).
        if (HardcoreLockPrefs.isRoutineLockActive(applicationContext)
            && !HardcoreLockEngine.isAlwaysAllowed(applicationContext, pkg)
        ) {
            lastBlockedPkg = pkg
            lastBlockAtMs = now
            ProblematicAppOverlay.hide(this)
            mainHandler.post { reenterRoutine(applicationContext) }
            return
        }

        // Focus break: non-allowlisted app during active focus
        if (HardcoreLockPrefs.isFocusActive(applicationContext)
            && !HardcoreLockEngine.isAlwaysAllowed(applicationContext, pkg)
        ) {
            lastBlockedPkg = pkg
            lastBlockAtMs = now
            ProblematicAppOverlay.hide(this)
            PosApiClient.enqueue {
                HardcoreLockApi.failFocus(applicationContext, pkg)
                mainHandler.post {
                    HardcoreLockEngine.presentLockScreen(applicationContext, pkg)
                }
            }
            return
        }

        // Friction gate while unlocked
        if (HardcoreLockPrefs.shouldApplyFriction(applicationContext, pkg)
            && !HardcoreLockPrefs.hasFrictionPass(applicationContext, pkg)
        ) {
            if (pkg == lastFrictionPkg && now - lastFrictionAtMs < 2_500L) return
            lastFrictionPkg = pkg
            lastFrictionAtMs = now
            lastBlockedPkg = pkg
            lastBlockAtMs = now
            ProblematicAppOverlay.hide(this)
            presentFriction(pkg)
            return
        }

        if (!HardcoreLockEngine.shouldBlock(applicationContext, pkg)) return

        lastBlockedPkg = pkg
        lastBlockAtMs = now
        ProblematicAppOverlay.hide(this)
        HardcoreLockEngine.presentLockScreen(applicationContext, pkg)
    }

    private fun resolveAppPackage(eventPkg: String): String {
        try {
            val appWindows = windows.orEmpty().filter {
                it.type == AccessibilityWindowInfo.TYPE_APPLICATION
            }
            val active = appWindows.firstOrNull { it.isActive } ?: appWindows.maxByOrNull { it.layer }
            val fromWindow = active?.root?.packageName?.toString()
            if (!fromWindow.isNullOrBlank()) return fromWindow
        } catch (_: Exception) {
        }
        return eventPkg
    }

    private fun handleDeviceGuards(
        pkg: String,
        root: android.view.accessibility.AccessibilityNodeInfo?,
        event: AccessibilityEvent,
        now: Long,
    ): Boolean {
        if (BannedInstallGuard.shouldBlockOpen(applicationContext, pkg)) {
            lastBlockedPkg = pkg
            lastBlockAtMs = now
            GuardBlockActivity.present(
                applicationContext,
                "Banned app",
                "This app is blocked on this phone.",
                pkg,
            )
            if (DeviceGuardPrefs.autoRemove(applicationContext)) {
                BannedInstallGuard.requestUninstall(applicationContext, pkg)
            }
            return true
        }

        val playOrInstaller = BannedInstallMatcher.PLAY_PACKAGES.contains(pkg.lowercase())
            || BannedInstallMatcher.INSTALLER_PACKAGES.contains(pkg.lowercase())
        if (playOrInstaller) {
            if (BannedInstallGuard.confirmPendingUninstall(applicationContext, pkg, root)) {
                lastGuardAtMs = now
                return true
            }
            val hit = BannedInstallGuard.playListingHit(applicationContext, pkg, root)
            if (hit != null) {
                lastGuardAtMs = now
                try {
                    performGlobalAction(GLOBAL_ACTION_BACK)
                } catch (_: Exception) {
                }
                GuardBlockActivity.present(
                    applicationContext,
                    "Install blocked",
                    "${hit.label} cannot be installed from Play.",
                    hit.packageName,
                )
                return true
            }
        }

        if (AdultSiteGuard.isBrowser(applicationContext, pkg)) {
            if (now - lastGuardAtMs < 350L) return false
            val title = event.text?.joinToString(" ").orEmpty()
            // Chrome URL inspect is the fallback when Private DNS is missing or mismatched.
            if (!PhoneLockHealth.isPrivateDnsEnforcing(applicationContext)
                && AdultSiteGuard.inspect(this, applicationContext, root, title)
            ) {
                lastGuardAtMs = now
                lastBlockedPkg = pkg
                lastBlockAtMs = now
                return true
            }
        }
        return false
    }

    private fun presentFriction(pkg: String) {
        PosApiClient.enqueue {
            val result = HardcoreLockApi.frictionOpen(applicationContext, pkg)
            val wait = result?.optInt("waitSeconds", 5) ?: 5
            val prompt = result?.optString("prompt").orEmpty()
            val capHit = result?.optBoolean("capHit", false) == true
                || result?.optBoolean("deviceUnlockCapHit", false) == true
            mainHandler.post {
                if (capHit || HardcoreLockPrefs.isLockActive(applicationContext)) {
                    HardcoreLockEngine.presentLockScreen(applicationContext, pkg)
                    return@post
                }
                val intent = Intent(applicationContext, FrictionWaitActivity::class.java).apply {
                    addFlags(
                        Intent.FLAG_ACTIVITY_NEW_TASK
                            or Intent.FLAG_ACTIVITY_CLEAR_TOP
                            or Intent.FLAG_ACTIVITY_SINGLE_TOP
                    )
                    putExtra(FrictionWaitActivity.EXTRA_PACKAGE, pkg)
                    putExtra(FrictionWaitActivity.EXTRA_WAIT_SECONDS, wait)
                    if (prompt.isNotBlank()) putExtra(FrictionWaitActivity.EXTRA_PROMPT, prompt)
                }
                try {
                    startActivity(intent)
                } catch (error: Exception) {
                    android.util.Log.e(TAG, "Could not present friction wait", error)
                }
            }
        }
    }

    private fun reenterRoutine(context: android.content.Context) {
        val mode = HardcoreLockPrefs.routineLockMode(context)
        try {
            when (mode) {
                "night" -> com.pos.mobile.NightModeLauncher.launchActivity(context)
                else -> com.pos.mobile.MorningModeLauncher.launchActivity(context)
            }
        } catch (error: Exception) {
            android.util.Log.e(TAG, "Could not re-enter routine", error)
        }
    }

    override fun onKeyEvent(event: android.view.KeyEvent): Boolean {
        if (this::chordDetector.isInitialized) {
            chordDetector.onKey(event)
        }
        return super.onKeyEvent(event)
    }

    override fun onInterrupt() {
        // no-op
    }

    override fun onUnbind(intent: Intent?): Boolean {
        mainHandler.removeCallbacks(syncTick)
        PackageChangeReceiver.unregister(applicationContext, packageReceiver)
        packageReceiver = null
        ProblematicAppOverlay.hide(this)
        HardcoreLockPrefs.refreshMasterArmed(applicationContext)
        return super.onUnbind(intent)
    }

    override fun onDestroy() {
        mainHandler.removeCallbacks(syncTick)
        PackageChangeReceiver.unregister(applicationContext, packageReceiver)
        packageReceiver = null
        ProblematicAppOverlay.hide(this)
        super.onDestroy()
    }

    companion object {
        private const val TAG = "HardcorePhoneLockSvc"
    }
}
