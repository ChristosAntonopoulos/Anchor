package com.pos.mobile

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Intent
import android.os.Build
import android.os.Handler
import android.os.IBinder
import android.os.Looper
import androidx.core.app.NotificationCompat

class POSForegroundService : Service() {
    private val TAG = "POSForegroundService"
    private val CHANNEL_ID = "pos_foreground_service_channel"
    private val NOTIFICATION_ID = 1
    private var unlockReceiver: PhoneUnlockReceiver? = null
    private var packageReceiver: com.pos.mobile.phonelock.PackageChangeReceiver? = null
    private val handler = Handler(Looper.getMainLooper())
    private val watchdogTick = object : Runnable {
        override fun run() {
            com.pos.mobile.PosApiClient.enqueue {
                com.pos.mobile.phonelock.HardcoreLockApi.syncConfig(applicationContext)
                com.pos.mobile.phonelock.HardcoreLockApi.syncStatus(applicationContext)
                com.pos.mobile.phonelock.DeviceGuardApi.sync(applicationContext)
                com.pos.mobile.phonelock.PhoneLockWatchdog.heartbeat(applicationContext)
                com.pos.mobile.steps.StepsApi.sync(applicationContext, force = false)
            }
            handler.postDelayed(this, 45_000L)
        }
    }

    override fun onCreate() {
        super.onCreate()
        createNotificationChannel()
        registerUnlockReceiver()
        registerPackageReceiver()
        com.pos.mobile.PosApiClient.enqueue {
            com.pos.mobile.phonelock.DeviceGuardApi.sync(applicationContext)
            com.pos.mobile.phonelock.BannedInstallGuard.sweepInstalled(applicationContext)
            com.pos.mobile.launcher.LockScreenQuoteApi.sync(applicationContext, force = false)
        }
        if (!UnlockReasonOverlay.isShowing) {
            PhoneUnlockStore.interruptStalePending(applicationContext)
        }
        PhoneUnlockApi.enqueueSync(applicationContext)
        handler.removeCallbacks(watchdogTick)
        handler.post(watchdogTick)
        android.util.Log.d(TAG, "Foreground service created")
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        android.util.Log.d(TAG, "Foreground service started")
        
        val notificationIntent = Intent(this, MainActivity::class.java)
        val pendingIntent = PendingIntent.getActivity(
            this,
            0,
            notificationIntent,
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        )

        val notification = NotificationCompat.Builder(this, CHANNEL_ID)
            .setContentTitle("Personal Operating System")
            .setContentText("Running in background")
            .setSmallIcon(R.drawable.ic_stat_anchor)
            .setContentIntent(pendingIntent)
            .setOngoing(true)
            .setPriority(NotificationCompat.PRIORITY_LOW)
            .setCategory(NotificationCompat.CATEGORY_SERVICE)
            .build()

        // Start foreground service with notification
        // For Android 14+ (API 34+), use FOREGROUND_SERVICE_TYPE_SPECIAL_USE
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            startForeground(
                NOTIFICATION_ID,
                notification,
                android.content.pm.ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE
            )
        } else {
            startForeground(NOTIFICATION_ID, notification)
        }

        return START_STICKY // Restart service if killed
    }

    override fun onBind(intent: Intent?): IBinder? {
        return null
    }

    override fun onDestroy() {
        handler.removeCallbacks(watchdogTick)
        unregisterUnlockReceiver()
        com.pos.mobile.phonelock.PackageChangeReceiver.unregister(this, packageReceiver)
        packageReceiver = null
        super.onDestroy()
        android.util.Log.d(TAG, "Foreground service destroyed")
    }

    private fun registerUnlockReceiver() {
        if (unlockReceiver != null) {
            return
        }
        try {
            unlockReceiver = PhoneUnlockReceiver.register(this)
            android.util.Log.d(TAG, "Unlock receiver registered")
        } catch (error: Exception) {
            android.util.Log.e(TAG, "Could not register unlock receiver", error)
        }
    }

    private fun registerPackageReceiver() {
        if (packageReceiver != null) return
        try {
            packageReceiver = com.pos.mobile.phonelock.PackageChangeReceiver.register(this)
        } catch (error: Exception) {
            android.util.Log.e(TAG, "Could not register package receiver", error)
        }
    }

    private fun unregisterUnlockReceiver() {
        PhoneUnlockReceiver.unregister(this, unlockReceiver)
        unlockReceiver = null
    }

    private fun createNotificationChannel() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val channel = NotificationChannel(
                CHANNEL_ID,
                "POS Background Service",
                NotificationManager.IMPORTANCE_LOW
            ).apply {
                description = "Keeps Personal Operating System running in the background"
                setShowBadge(false)
            }

            val notificationManager = getSystemService(NotificationManager::class.java)
            notificationManager.createNotificationChannel(channel)
        }
    }
}
