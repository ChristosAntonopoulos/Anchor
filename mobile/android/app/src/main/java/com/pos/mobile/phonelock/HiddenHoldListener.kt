package com.pos.mobile.phonelock

import android.os.Handler
import android.os.Looper
import android.view.MotionEvent
import android.view.View

class HiddenHoldListener(
    private val holdMs: Long,
    private val onHold: () -> Unit,
) : View.OnTouchListener {
    private val handler = Handler(Looper.getMainLooper())
    private var fire: Runnable? = null

    override fun onTouch(v: View?, event: MotionEvent?): Boolean {
        when (event?.action) {
            MotionEvent.ACTION_DOWN -> {
                fire = Runnable { onHold() }
                handler.postDelayed(fire!!, holdMs)
            }
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                fire?.let { handler.removeCallbacks(it) }
            }
        }
        return false
    }
}
