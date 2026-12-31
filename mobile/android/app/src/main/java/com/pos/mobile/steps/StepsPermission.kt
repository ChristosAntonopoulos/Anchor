package com.pos.mobile.steps

import android.Manifest
import android.content.Context
import android.content.pm.PackageManager
import android.os.Build
import androidx.core.content.ContextCompat

object StepsPermission {
    fun activityRecognitionGranted(context: Context): Boolean {
        if (Build.VERSION.SDK_INT < 29) return true
        return ContextCompat.checkSelfPermission(context, Manifest.permission.ACTIVITY_RECOGNITION) ==
            PackageManager.PERMISSION_GRANTED
    }

    fun healthConnectGranted(context: Context): Boolean = HealthConnectSteps.hasPermission(context)

    fun anySourceReady(context: Context): Boolean =
        healthConnectGranted(context) || (StepCounterReader.available(context) && activityRecognitionGranted(context))

    fun needsPrompt(context: Context): Boolean = !anySourceReady(context)

    fun promptCopy(context: Context): String {
        return if (HealthConnectSteps.sdkAvailable(context) || HealthConnectSteps.needsInstallOrUpdate(context)) {
            "Allow steps so Home can show today's count. Health Connect is preferred; the phone step counter is the fallback."
        } else {
            "Allow activity access so Home can count today's steps from this phone."
        }
    }
}
