package com.pos.mobile.phonelock

import android.app.Activity
import android.app.KeyguardManager
import android.content.Intent
import android.media.AudioAttributes
import android.media.Ringtone
import android.media.RingtoneManager
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.WindowManager
import android.widget.Button
import android.widget.TextView
import com.pos.mobile.PosApiClient
import com.pos.mobile.R

/**
 * Full-screen mission alarm. Stops only after scanning a registered physical key.
 */
class MissionAlarmActivity : Activity() {
    private val mainHandler = Handler(Looper.getMainLooper())
    private var ringtone: Ringtone? = null
    private var acked = false

    private val stopSoundRunnable = Runnable { stopSound() }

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
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        setContentView(R.layout.mission_alarm_screen)

        findViewById<TextView>(R.id.missionAlarmTitle).text = getString(R.string.mission_alarm_title)
        findViewById<TextView>(R.id.missionAlarmDetail).text = getString(R.string.mission_alarm_detail)

        findViewById<Button>(R.id.missionAlarmScan).setOnClickListener {
            val intent = Intent(this, ScanKeyActivity::class.java).apply {
                putExtra(ScanKeyActivity.EXTRA_PURPOSE, ScanKeyActivity.PURPOSE_MISSION_ACK)
            }
            startActivityForResult(intent, ScanKeyActivity.REQUEST_SCAN)
        }

        PosApiClient.enqueue {
            HardcoreLockApi.setMissionAlarmRinging(applicationContext, true)
        }
        playAlarm()
        // Re-ring later if not acked
        MissionAlarmScheduler.scheduleReRing(applicationContext)
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == ScanKeyActivity.REQUEST_SCAN && resultCode == RESULT_OK) {
            onAcked()
        }
    }

    override fun onBackPressed() {
        // Must scan key
    }

    override fun onDestroy() {
        mainHandler.removeCallbacks(stopSoundRunnable)
        stopSound()
        if (!acked) {
            // Leaving without ack — keep re-ring schedule
            MissionAlarmScheduler.scheduleReRing(applicationContext)
        }
        super.onDestroy()
    }

    private fun onAcked() {
        if (acked) return
        acked = true
        stopSound()
        MissionAlarmScheduler.cancelReRing(applicationContext)
        val localDate = HardcoreLockPrefs.missionAlarmStatusJson(this).optString("localDate", "")
        if (localDate.isNotBlank()) {
            HardcoreLockPrefs.setMissionAckedLocalDate(this, localDate)
        }
        PosApiClient.enqueue {
            HardcoreLockApi.setMissionAlarmRinging(applicationContext, false)
            HardcoreLockApi.syncStatus(applicationContext)
            MissionAlarmScheduler.ensureScheduled(applicationContext)
            mainHandler.post { finish() }
        }
    }

    private fun playAlarm() {
        try {
            val uri = RingtoneManager.getDefaultUri(RingtoneManager.TYPE_ALARM)
                ?: RingtoneManager.getDefaultUri(RingtoneManager.TYPE_RINGTONE)
            ringtone = RingtoneManager.getRingtone(applicationContext, uri)
            if (Build.VERSION.SDK_INT >= 28) {
                ringtone?.audioAttributes = AudioAttributes.Builder()
                    .setUsage(AudioAttributes.USAGE_ALARM)
                    .setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION)
                    .build()
            }
            ringtone?.play()
            val secs = HardcoreLockPrefs.missionSoundSeconds(this)
            mainHandler.postDelayed(stopSoundRunnable, secs * 1000L)
        } catch (error: Exception) {
            android.util.Log.w("MissionAlarm", "Could not play alarm", error)
        }
    }

    private fun stopSound() {
        try {
            ringtone?.stop()
        } catch (_: Exception) {
        }
        ringtone = null
    }
}
