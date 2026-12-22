package com.pos.mobile.phonelock

import android.app.Activity
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.text.InputType
import android.view.ActionMode
import android.view.Menu
import android.view.MenuItem
import android.view.WindowManager
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.TextView
import android.widget.Toast
import com.pos.mobile.PosApiClient
import org.json.JSONObject

class OverrideActivity : Activity() {
    private val handler = Handler(Looper.getMainLooper())
    private var remaining = 60
    private lateinit var countdownView: TextView
    private lateinit var phraseInput: EditText
    private lateinit var pauseButton: Button
    private lateinit var releaseButton: Button

    private val tick = object : Runnable {
        override fun run() {
            remaining -= 1
            countdownView.text = if (remaining > 0) {
                "Wait ${remaining}s before override"
            } else {
                "Type the phrase. Paste is disabled."
            }
            val ready = remaining <= 0
            phraseInput.isEnabled = ready
            pauseButton.isEnabled = ready
            releaseButton.isEnabled = ready
            if (remaining > 0) handler.postDelayed(this, 1000L)
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(
            WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON
                or WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED
        )
        remaining = DeviceGuardPrefs.overrideCountdownSeconds(this)
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(48, 72, 48, 48)
            setBackgroundColor(0xFF0B1220.toInt())
        }
        root.addView(TextView(this).apply {
            text = "Emergency override"
            textSize = 24f
            setTextColor(0xFFF4F7FB.toInt())
        })
        countdownView = TextView(this).apply {
            text = "Wait ${remaining}s before override"
            textSize = 16f
            setTextColor(0xFFD5DEEA.toInt())
            setPadding(0, 24, 0, 24)
        }
        root.addView(countdownView)
        phraseInput = EditText(this).apply {
            hint = "Type the phrase exactly"
            setTextColor(0xFFF4F7FB.toInt())
            setHintTextColor(0xFF8FA3BF.toInt())
            inputType = InputType.TYPE_CLASS_TEXT
            isEnabled = false
            isLongClickable = false
            setTextIsSelectable(false)
            customSelectionActionModeCallback = blockPaste
            customInsertionActionModeCallback = blockPaste
        }
        root.addView(phraseInput)
        pauseButton = Button(this).apply {
            text = "Pause 15 minutes"
            isEnabled = false
            setOnClickListener { submit("pause") }
        }
        releaseButton = Button(this).apply {
            text = "Request permanent release"
            isEnabled = false
            setOnClickListener { submitPermanent() }
        }
        root.addView(pauseButton)
        root.addView(releaseButton)
        root.addView(Button(this).apply {
            text = "Cancel"
            setOnClickListener { finish() }
        })
        setContentView(root)
        handler.postDelayed(tick, 1000L)
    }

    override fun onDestroy() {
        handler.removeCallbacks(tick)
        super.onDestroy()
    }

    private fun submitPermanent() {
        PosApiClient.enqueue {
            try {
                val status = HardcoreLockApi.overrideStatus(this)
                val pending = status?.optBoolean("permanentPending", false) == true
                val applies = status?.optString("permanentAppliesAtUtc").orEmpty()
                val kind = if (pending) "permanent_apply" else "permanent_request"
                runOnUiThread {
                    if (pending) {
                        Toast.makeText(this, "Applying permanent release if cooling finished ($applies)", Toast.LENGTH_LONG).show()
                    }
                }
                submit(kind)
            } catch (error: Exception) {
                runOnUiThread {
                    Toast.makeText(this, error.message ?: "Override failed", Toast.LENGTH_LONG).show()
                }
            }
        }
    }

    private fun submit(kind: String) {
        val phrase = phraseInput.text?.toString().orEmpty()
        PosApiClient.enqueue {
            try {
                HardcoreLockApi.recordOverride(this, kind, phrase, "chord")
                if (kind == "pause") {
                    HardcoreLockPrefs.setOverridePauseUntil(
                        this,
                        System.currentTimeMillis() + DeviceGuardPrefs.tempPauseMinutes(this) * 60_000L
                    )
                }
                if (kind == "permanent_apply") {
                    HardcoreLockPrefs.setLocalLock(this, false, "Permanent release", "override")
                }
                runOnUiThread {
                    Toast.makeText(this, "Override recorded", Toast.LENGTH_SHORT).show()
                    finish()
                }
            } catch (error: Exception) {
                runOnUiThread {
                    Toast.makeText(this, error.message ?: "Override failed", Toast.LENGTH_LONG).show()
                }
            }
        }
    }

    companion object {
        private val blockPaste = object : ActionMode.Callback {
            override fun onCreateActionMode(mode: ActionMode?, menu: Menu?) = false
            override fun onPrepareActionMode(mode: ActionMode?, menu: Menu?) = false
            override fun onActionItemClicked(mode: ActionMode?, item: MenuItem?) = false
            override fun onDestroyActionMode(mode: ActionMode?) {}
        }

        fun present(context: android.content.Context) {
            if (!DeviceGuardPrefs.overrideEnabled(context)) return
            val intent = android.content.Intent(context, OverrideActivity::class.java).apply {
                addFlags(
                    android.content.Intent.FLAG_ACTIVITY_NEW_TASK
                        or android.content.Intent.FLAG_ACTIVITY_CLEAR_TOP
                )
            }
            try {
                context.startActivity(intent)
            } catch (error: Exception) {
                android.util.Log.e("OverrideActivity", "Could not present override", error)
            }
        }
    }
}
