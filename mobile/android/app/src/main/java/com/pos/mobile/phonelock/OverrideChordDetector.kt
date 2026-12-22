package com.pos.mobile.phonelock

import android.view.KeyEvent

class OverrideChordDetector(
    private val holdMs: Long,
    private val onChord: () -> Unit,
) {
    private var upDown = false
    private var downDown = false
    private var startedAt = 0L
    private var fired = false

    fun onKey(event: KeyEvent): Boolean {
        val code = event.keyCode
        if (code != KeyEvent.KEYCODE_VOLUME_UP && code != KeyEvent.KEYCODE_VOLUME_DOWN) return false
        val pressed = event.action == KeyEvent.ACTION_DOWN
        if (code == KeyEvent.KEYCODE_VOLUME_UP) upDown = pressed
        if (code == KeyEvent.KEYCODE_VOLUME_DOWN) downDown = pressed
        if (upDown && downDown) {
            if (startedAt == 0L) startedAt = System.currentTimeMillis()
            if (!fired && System.currentTimeMillis() - startedAt >= holdMs) {
                fired = true
                onChord()
            }
        } else {
            startedAt = 0L
            fired = false
        }
        return false
    }
}
