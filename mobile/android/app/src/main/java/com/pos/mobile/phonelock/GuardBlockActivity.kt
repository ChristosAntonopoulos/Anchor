package com.pos.mobile.phonelock

import android.app.Activity
import android.content.Intent
import android.os.Bundle
import android.view.WindowManager
import android.widget.Button
import android.widget.TextView
import com.pos.mobile.R

class GuardBlockActivity : Activity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(
            WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON
                or WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED
        )
        setContentView(R.layout.guard_block_screen)
        bind()
        findViewById<Button>(R.id.guardGoHome).setOnClickListener { goHome() }
        val hidden = findViewById<TextView>(R.id.guardTitle)
        hidden.setOnTouchListener(HiddenHoldListener(DeviceGuardPrefs.overrideHiddenHoldMs(this)) {
            OverrideActivity.present(this)
        })
    }

    override fun onNewIntent(intent: Intent?) {
        super.onNewIntent(intent)
        if (intent != null) setIntent(intent)
        bind()
    }

    override fun onBackPressed() {
        goHome()
    }

    private fun bind() {
        findViewById<TextView>(R.id.guardTitle).text =
            intent.getStringExtra(EXTRA_TITLE) ?: "Blocked by Anchor"
        findViewById<TextView>(R.id.guardReason).text =
            intent.getStringExtra(EXTRA_REASON) ?: "This content is blocked."
        findViewById<TextView>(R.id.guardDetail).text =
            intent.getStringExtra(EXTRA_DETAIL).orEmpty()
    }

    private fun goHome() {
        val home = Intent(Intent.ACTION_MAIN).apply {
            addCategory(Intent.CATEGORY_HOME)
            addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        }
        try {
            startActivity(home)
        } catch (_: Exception) {
        }
        finish()
    }

    companion object {
        const val EXTRA_TITLE = "title"
        const val EXTRA_REASON = "reason"
        const val EXTRA_DETAIL = "detail"

        fun present(context: android.content.Context, title: String, reason: String, detail: String = "") {
            val intent = Intent(context, GuardBlockActivity::class.java).apply {
                addFlags(
                    Intent.FLAG_ACTIVITY_NEW_TASK
                        or Intent.FLAG_ACTIVITY_CLEAR_TOP
                        or Intent.FLAG_ACTIVITY_SINGLE_TOP
                        or Intent.FLAG_ACTIVITY_REORDER_TO_FRONT
                )
                putExtra(EXTRA_TITLE, title)
                putExtra(EXTRA_REASON, reason)
                putExtra(EXTRA_DETAIL, detail)
            }
            try {
                context.startActivity(intent)
            } catch (error: Exception) {
                android.util.Log.e("GuardBlock", "Could not present guard overlay", error)
            }
        }
    }
}
