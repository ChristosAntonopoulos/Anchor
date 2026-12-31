package com.pos.mobile.steps

import android.content.Context
import android.hardware.Sensor
import android.hardware.SensorEvent
import android.hardware.SensorEventListener
import android.hardware.SensorManager
import android.os.SystemClock
import java.util.concurrent.CountDownLatch
import java.util.concurrent.TimeUnit

/**
 * One-shot TYPE_STEP_COUNTER read. Registers, waits for the first sample, then unregisters.
 */
object StepCounterReader {
    fun available(context: Context): Boolean {
        val manager = context.getSystemService(Context.SENSOR_SERVICE) as? SensorManager ?: return false
        return manager.getDefaultSensor(Sensor.TYPE_STEP_COUNTER) != null
    }

    fun readOnce(context: Context, timeoutMs: Long = 1_500L): Float? {
        val manager = context.getSystemService(Context.SENSOR_SERVICE) as? SensorManager ?: return null
        val sensor = manager.getDefaultSensor(Sensor.TYPE_STEP_COUNTER) ?: return null
        val latch = CountDownLatch(1)
        var value: Float? = null
        val listener = object : SensorEventListener {
            override fun onSensorChanged(event: SensorEvent?) {
                val sample = event?.values?.firstOrNull() ?: return
                value = sample
                latch.countDown()
            }

            override fun onAccuracyChanged(sensor: Sensor?, accuracy: Int) = Unit
        }
        return try {
            manager.registerListener(listener, sensor, SensorManager.SENSOR_DELAY_NORMAL)
            latch.await(timeoutMs, TimeUnit.MILLISECONDS)
            value
        } catch (_: Exception) {
            null
        } finally {
            try {
                manager.unregisterListener(listener)
            } catch (_: Exception) {
            }
        }
    }

    fun bootStamp(): Long {
        // elapsedRealtime resets on reboot; pair with wall clock bucket so a same-ms collision is rare.
        return System.currentTimeMillis() - SystemClock.elapsedRealtime()
    }
}
