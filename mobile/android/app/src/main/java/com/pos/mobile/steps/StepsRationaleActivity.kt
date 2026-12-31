package com.pos.mobile.steps

import android.os.Bundle
import android.widget.LinearLayout
import android.widget.TextView
import androidx.appcompat.app.AppCompatActivity
import com.pos.mobile.launcher.LauncherPalette

/**
 * Health Connect rationale / privacy explanation. Shown from the system permission sheet.
 */
class StepsRationaleActivity : AppCompatActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(LauncherPalette.charcoal)
            val pad = LauncherPalette.dp(this, 24)
            setPadding(pad, pad, pad, pad)
        }
        root.addView(TextView(this).apply {
            text = "Steps access"
            setTextColor(LauncherPalette.text)
            textSize = 20f
        })
        root.addView(TextView(this).apply {
            text = "Anchor reads today's step total so Home can show progress toward your daily goal. Counts stay on your Anchor account. You can deny access and still use the rest of the app."
            setTextColor(LauncherPalette.muted)
            textSize = 15f
            setPadding(0, LauncherPalette.dp(root, 12), 0, 0)
        })
        root.addView(TextView(this).apply {
            text = "Close"
            setTextColor(LauncherPalette.accent)
            textSize = 15f
            setPadding(0, LauncherPalette.dp(root, 20), 0, 0)
            setOnClickListener { finish() }
        })
        setContentView(root)
    }
}
