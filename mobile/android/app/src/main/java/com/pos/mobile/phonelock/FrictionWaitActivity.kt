package com.pos.mobile.phonelock

import android.app.Activity
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.WindowManager
import android.widget.Button
import android.widget.TextView
import com.pos.mobile.R

/**
 * Countdown friction gate before opening a non-essential app.
 */
class FrictionWaitActivity : Activity() {
    private val mainHandler = Handler(Looper.getMainLooper())
    private var remaining = 5
    private var packageNameExtra: String = ""
    private var finished = false

    private val tick = object : Runnable {
        override fun run() {
            if (finished) return
            remaining -= 1
            updateCountdown()
            if (remaining <= 0) {
                complete()
            } else {
                mainHandler.postDelayed(this, 1_000L)
            }
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        setContentView(R.layout.friction_wait_screen)

        packageNameExtra = intent.getStringExtra(EXTRA_PACKAGE).orEmpty()
        remaining = intent.getIntExtra(EXTRA_WAIT_SECONDS, 5).coerceIn(0, 300)
        val prompt = intent.getStringExtra(EXTRA_PROMPT)
            ?.takeIf { it.isNotBlank() }
            ?: getString(R.string.friction_prompt)

        findViewById<TextView>(R.id.frictionPrompt).text = prompt
        findViewById<TextView>(R.id.frictionPackage).text =
            if (packageNameExtra.isBlank()) "" else packageNameExtra
        findViewById<Button>(R.id.frictionContinue).apply {
            isEnabled = remaining <= 0
            setOnClickListener { complete() }
        }
        updateCountdown()
        if (remaining <= 0) {
            findViewById<Button>(R.id.frictionContinue).isEnabled = true
        } else {
            mainHandler.postDelayed(tick, 1_000L)
        }
    }

    override fun onDestroy() {
        mainHandler.removeCallbacks(tick)
        super.onDestroy()
    }

    override fun onBackPressed() {
        // Wait out the friction
    }

    private fun updateCountdown() {
        findViewById<TextView>(R.id.frictionCountdown).text =
            if (remaining > 0) {
                getString(R.string.friction_countdown, remaining)
            } else {
                getString(R.string.friction_ready)
            }
        findViewById<Button>(R.id.frictionContinue).isEnabled = remaining <= 0
    }

    private fun complete() {
        if (finished) return
        finished = true
        mainHandler.removeCallbacks(tick)
        if (packageNameExtra.isNotBlank()) {
            HardcoreLockPrefs.grantFrictionPass(this, packageNameExtra, 12)
        }
        finish()
    }

    companion object {
        const val EXTRA_PACKAGE = "packageName"
        const val EXTRA_WAIT_SECONDS = "waitSeconds"
        const val EXTRA_PROMPT = "prompt"
    }
}
