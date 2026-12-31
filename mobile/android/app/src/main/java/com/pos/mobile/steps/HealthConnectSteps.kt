package com.pos.mobile.steps

import android.content.Context
import android.content.pm.PackageManager
import android.health.connect.AggregateRecordsRequest
import android.health.connect.AggregateRecordsResponse
import android.health.connect.HealthConnectException
import android.health.connect.HealthConnectManager
import android.health.connect.HealthPermissions
import android.health.connect.LocalTimeRangeFilter
import android.health.connect.datatypes.StepsRecord
import android.os.Build
import android.os.OutcomeReceiver
import androidx.core.content.ContextCompat
import java.time.LocalDate
import java.util.concurrent.CountDownLatch
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit

/**
 * Platform Health Connect (API 34+) daily aggregates for the Europe/Athens calendar day.
 * Older phones and missing grants fall back to TYPE_STEP_COUNTER.
 */
object HealthConnectSteps {
    val readPermission: String = if (Build.VERSION.SDK_INT >= 34) {
        HealthPermissions.READ_STEPS
    } else {
        "android.permission.health.READ_STEPS"
    }

    fun sdkAvailable(context: Context): Boolean {
        if (Build.VERSION.SDK_INT < 34) return false
        return manager(context) != null
    }

    fun hasPermission(context: Context): Boolean {
        if (!sdkAvailable(context)) return false
        return ContextCompat.checkSelfPermission(context, readPermission) == PackageManager.PERMISSION_GRANTED
    }

    fun readDay(context: Context, date: String): Int? {
        if (!hasPermission(context)) return null
        return try {
            aggregate(context, date)
        } catch (error: Exception) {
            android.util.Log.w(TAG, "Health Connect read failed for $date", error)
            null
        }
    }

    fun readRange(context: Context, dates: List<String>): Map<String, Int> {
        if (!hasPermission(context)) return emptyMap()
        return dates.mapNotNull { date ->
            val steps = readDay(context, date) ?: return@mapNotNull null
            date to steps
        }.toMap()
    }

    fun needsInstallOrUpdate(context: Context): Boolean = false

    private fun manager(context: Context): HealthConnectManager? {
        if (Build.VERSION.SDK_INT < 34) return null
        return context.getSystemService(HealthConnectManager::class.java)
    }

    private fun aggregate(context: Context, date: String): Int? {
        val health = manager(context) ?: return null
        val day = LocalDate.parse(date)
        val deviceZone = java.time.ZoneId.systemDefault()
        val start = day.atStartOfDay(StepsLogic.ATHENS).withZoneSameInstant(deviceZone).toLocalDateTime()
        val end = day.plusDays(1).atStartOfDay(StepsLogic.ATHENS).withZoneSameInstant(deviceZone).toLocalDateTime()
        val filter = LocalTimeRangeFilter.Builder()
            .setStartTime(start)
            .setEndTime(end)
            .build()
        val request = AggregateRecordsRequest.Builder<Long>(filter)
            .addAggregationType(StepsRecord.STEPS_COUNT_TOTAL)
            .build()
        val latch = CountDownLatch(1)
        var value: Int? = null
        var failure: Exception? = null
        health.aggregate(
            request,
            executor,
            object : OutcomeReceiver<AggregateRecordsResponse<Long>, HealthConnectException> {
                override fun onResult(result: AggregateRecordsResponse<Long>) {
                    value = (result.get(StepsRecord.STEPS_COUNT_TOTAL) ?: 0L).toInt().coerceAtLeast(0)
                    latch.countDown()
                }

                override fun onError(error: HealthConnectException) {
                    failure = error
                    latch.countDown()
                }
            },
        )
        if (!latch.await(4, TimeUnit.SECONDS)) {
            android.util.Log.w(TAG, "Health Connect aggregate timed out for $date")
            return null
        }
        failure?.let { throw it }
        return value
    }

    private val executor = Executors.newSingleThreadExecutor()
    private const val TAG = "HealthConnectSteps"
}
