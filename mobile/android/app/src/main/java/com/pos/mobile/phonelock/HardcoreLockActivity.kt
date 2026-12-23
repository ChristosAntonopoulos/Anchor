package com.pos.mobile.phonelock

import android.app.Activity
import android.content.Intent
import android.content.res.Configuration
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.os.SystemClock
import android.view.MotionEvent
import android.view.View
import android.view.WindowManager
import android.widget.Button
import android.widget.EditText
import android.widget.TextView
import com.pos.mobile.PosApiClient
import com.pos.mobile.R

class HardcoreLockActivity : Activity() {
    private val mainHandler = Handler(Looper.getMainLooper())
    private var holdStartedElapsed = 0L
    private var holdProgressRunnable: Runnable? = null

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(
            WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON
                or WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED
                or WindowManager.LayoutParams.FLAG_DISMISS_KEYGUARD
        )
        inflateLockUi()
        PosApiClient.enqueue { HardcoreLockApi.syncStatus(applicationContext) }
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        inflateLockUi()
    }

    private fun inflateLockUi() {
        setContentView(R.layout.hardcore_lock_screen)
        findViewById<TextView>(R.id.lockBrand).setOnTouchListener(
            HiddenHoldListener(DeviceGuardPrefs.overrideHiddenHoldMs(this)) {
                OverrideActivity.present(this)
            }
        )
        bindUi()
    }

    override fun onResume() {
        super.onResume()
        bindUi()
        if (!HardcoreLockEngine.shouldBlock(this, intent.getStringExtra(EXTRA_BLOCKED_PACKAGE))
            && !HardcoreLockPrefs.isLockActive(this)
        ) {
            // Cap-only lock for a package — if unlocked via escape, finish
            if (!HardcoreLockPrefs.isLockActive(this)
                && HardcoreLockPrefs.capLocked(this).isEmpty()
            ) {
                finish()
            }
        }
    }

    override fun onBackPressed() {
        // No casual dismiss
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == ScanKeyActivity.REQUEST_SCAN && resultCode == RESULT_OK) {
            finish()
        }
    }

    private fun bindUi() {
        val reasonOverride = intent.getStringExtra(EXTRA_REASON_OVERRIDE)
        val reason = reasonOverride ?: HardcoreLockPrefs.reason(this)
        val blocked = intent.getStringExtra(EXTRA_BLOCKED_PACKAGE)
        val remaining = HardcoreLockPrefs.remainingSeconds(this)
        val checklist = HardcoreLockPrefs.checklistRemaining(this)
        val titles = HardcoreLockPrefs.checklistTitles(this)
        val physicalKey = HardcoreLockPrefs.isPhysicalKeyEnabled(this)

        findViewById<TextView>(R.id.lockReason).text = reason
        val detail = buildString {
            when {
                remaining != null -> append("Time left: ${formatDuration(remaining)}")
                checklist > 0 -> {
                    append("$checklist checklist item(s) remaining")
                    if (titles.isNotEmpty()) {
                        append("\n")
                        append(titles.take(4).joinToString("\n") { "• $it" })
                    }
                }
                else -> append("Calls and Anchor only until unlock.")
            }
        }
        findViewById<TextView>(R.id.lockDetail).text = detail
        findViewById<TextView>(R.id.lockBlocked).text =
            if (blocked.isNullOrBlank()) "" else "Blocked: $blocked"

        findViewById<Button>(R.id.lockOpenPhone).setOnClickListener {
            HardcoreLockEngine.openDialer(this)
        }

        findViewById<Button>(R.id.lockOpenUrgeRescue).setOnClickListener {
            // Anchor is always allowlisted; open Urge Rescue while lock stays active.
            com.pos.mobile.launcher.LauncherIntents.openUrgeRescue(this, "overlay")
        }
        findViewById<Button>(R.id.lockOpenMotivation).setOnClickListener {
            // Anchor is always allowlisted; open motivation while lock stays active.
            com.pos.mobile.launcher.LauncherIntents.openMotivation(this)
        }
        findViewById<Button>(R.id.lockOpenRandom).setOnClickListener {
            com.pos.mobile.launcher.LauncherIntents.openMotivationRandom(this)
        }

        val scanBtn = findViewById<Button>(R.id.lockScanKey)
        if (physicalKey) {
            scanBtn.visibility = View.VISIBLE
            scanBtn.setOnClickListener {
                val intent = Intent(this, ScanKeyActivity::class.java).apply {
                    putExtra(ScanKeyActivity.EXTRA_PURPOSE, ScanKeyActivity.PURPOSE_UNLOCK)
                }
                startActivityForResult(intent, ScanKeyActivity.REQUEST_SCAN)
            }
        } else {
            scanBtn.visibility = View.GONE
        }

        val holdBtn = findViewById<Button>(R.id.lockEscapeHold)
        val codeField = findViewById<EditText>(R.id.lockEscapeCode)
        val confirm = findViewById<Button>(R.id.lockEscapeConfirm)
        val holdSeconds = HardcoreLockPrefs.holdSeconds(this).coerceIn(3, 60)
        val escapeAllowed = !physicalKey || HardcoreLockPrefs.allowEmergencyEscape(this)
        holdBtn.visibility = if (escapeAllowed) View.VISIBLE else View.GONE
        findViewById<TextView>(R.id.lockEscapeHint).visibility =
            if (escapeAllowed) View.VISIBLE else View.GONE

        holdBtn.setOnTouchListener { _, event ->
            when (event.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    holdStartedElapsed = SystemClock.elapsedRealtime()
                    holdBtn.text = "Hold… 0/$holdSeconds"
                    val tick = object : Runnable {
                        override fun run() {
                            val held = ((SystemClock.elapsedRealtime() - holdStartedElapsed) / 1000L).toInt()
                            holdBtn.text = "Hold… $held/$holdSeconds"
                            if (held >= holdSeconds) {
                                codeField.visibility = android.view.View.VISIBLE
                                confirm.visibility = android.view.View.VISIBLE
                                holdBtn.text = "Hold complete — enter code"
                            } else {
                                mainHandler.postDelayed(this, 200L)
                            }
                        }
                    }
                    holdProgressRunnable = tick
                    mainHandler.post(tick)
                    true
                }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                    holdProgressRunnable?.let { mainHandler.removeCallbacks(it) }
                    val held = (SystemClock.elapsedRealtime() - holdStartedElapsed) / 1000L
                    if (held < holdSeconds) {
                        holdBtn.text = getString(R.string.hardcore_lock_emergency)
                        codeField.visibility = android.view.View.GONE
                        confirm.visibility = android.view.View.GONE
                    }
                    true
                }
                else -> false
            }
        }

        confirm.setOnClickListener {
            val expected = HardcoreLockPrefs.escapeCode(this)
            val entered = codeField.text?.toString().orEmpty().trim()
            if (expected.isNotEmpty() && entered != expected) {
                codeField.error = "Wrong code"
                return@setOnClickListener
            }
            PosApiClient.enqueue {
                HardcoreLockApi.unlock(applicationContext, entered, override = false, source = "emergency_escape")
                HardcoreLockPrefs.setLocalLock(applicationContext, false, "Emergency escape", "emergency_escape")
                mainHandler.post { finish() }
            }
        }
    }

    private fun formatDuration(seconds: Int): String {
        val m = seconds / 60
        val s = seconds % 60
        return if (m > 0) "${m}m ${s}s" else "${s}s"
    }

    companion object {
        const val EXTRA_BLOCKED_PACKAGE = "blockedPackage"
        const val EXTRA_REASON_OVERRIDE = "reasonOverride"
    }
}
