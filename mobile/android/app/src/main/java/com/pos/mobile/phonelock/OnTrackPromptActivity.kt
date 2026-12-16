package com.pos.mobile.phonelock

import android.app.Activity
import android.app.KeyguardManager
import android.media.MediaPlayer
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.WindowManager
import android.widget.Button
import com.pos.mobile.PosApiClient
import com.pos.mobile.R
import java.util.UUID

class OnTrackPromptActivity : Activity() {
    private val mainHandler = Handler(Looper.getMainLooper())
    private var promptId: String = ""
    private var shownAtMs: Long = 0L
    private var answered = false
    private var player: MediaPlayer? = null

    private val missRunnable = Runnable {
        if (!answered) {
            submit("miss")
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        if (Build.VERSION.SDK_INT >= 27) {
            setShowWhenLocked(true)
            setTurnScreenOn(true)
            val kg = getSystemService(KEYGUARD_SERVICE) as KeyguardManager
            kg.requestDismissKeyguard(this, null)
        } else {
            @Suppress("DEPRECATION")
            window.addFlags(
                WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED
                    or WindowManager.LayoutParams.FLAG_TURN_SCREEN_ON
                    or WindowManager.LayoutParams.FLAG_DISMISS_KEYGUARD
            )
        }
        setContentView(R.layout.on_track_prompt)

        promptId = intent.getStringExtra(EXTRA_PROMPT_ID) ?: UUID.randomUUID().toString().replace("-", "")
        shownAtMs = intent.getLongExtra(EXTRA_SHOWN_AT, System.currentTimeMillis())
        playChime()

        findViewById<Button>(R.id.onTrackYes).setOnClickListener { submit("yes") }
        findViewById<Button>(R.id.onTrackNo).setOnClickListener { submit("no") }

        val missAfter = HardcoreLockPrefs.onTrackJson(this).optInt("missAfterSeconds", 90).coerceIn(15, 300)
        mainHandler.postDelayed(missRunnable, missAfter * 1000L)
    }

    override fun onDestroy() {
        mainHandler.removeCallbacks(missRunnable)
        try {
            player?.release()
        } catch (_: Exception) {
        }
        player = null
        super.onDestroy()
    }

    override fun onBackPressed() {
        // Must answer or wait for miss
    }

    private fun playChime() {
        try {
            player = MediaPlayer.create(this, R.raw.focus_chime)
            player?.setOnCompletionListener { it.release() }
            player?.start()
        } catch (_: Exception) {
        }
    }

    private fun submit(answer: String) {
        if (answered) return
        answered = true
        mainHandler.removeCallbacks(missRunnable)
        PosApiClient.enqueue {
            HardcoreLockApi.recordOnTrack(applicationContext, answer, promptId, shownAtMs)
            mainHandler.post { finish() }
        }
    }

    companion object {
        const val EXTRA_PROMPT_ID = "promptId"
        const val EXTRA_SHOWN_AT = "shownAtMs"
    }
}
