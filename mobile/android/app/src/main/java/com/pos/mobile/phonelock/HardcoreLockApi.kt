package com.pos.mobile.phonelock

import android.content.Context
import com.pos.mobile.PosApiClient
import org.json.JSONArray
import org.json.JSONObject
import java.io.OutputStreamWriter
import java.net.HttpURLConnection
import java.net.URL

object HardcoreLockApi {
    private const val TAG = "HardcoreLockApi"

    fun syncStatus(context: Context): JSONObject? {
        return try {
            val envelope = PosApiClient.getJson(context, "phone-lock/status")
            val data = envelope.optJSONObject("data") ?: return null
            HardcoreLockPrefs.applyStatus(context, data)
            DeviceGuardPrefs.applyFromStatusOrConfig(context, data)
            data
        } catch (error: Exception) {
            android.util.Log.w(TAG, "status sync failed", error)
            null
        }
    }

    fun syncConfig(context: Context): JSONObject? {
        return try {
            val envelope = PosApiClient.getJson(context, "phone-lock/config")
            val data = envelope.optJSONObject("data") ?: return null
            HardcoreLockPrefs.applyConfig(context, data)
            DeviceGuardPrefs.applyFromStatusOrConfig(context, data)
            UsageCapMonitor.cacheCapsFromConfig(context, data)
            PrivateDnsHelper.apply(context)
            DeviceOwnerPolicy.apply(context)
            data
        } catch (error: Exception) {
            android.util.Log.w(TAG, "config sync failed", error)
            null
        }
    }

    fun postJson(context: Context, path: String, body: JSONObject): JSONObject {
        val endpoint = "${PosApiClient.apiBase(context).trimEnd('/')}/${path.trimStart('/')}"
        val connection = (URL(endpoint).openConnection() as HttpURLConnection).apply {
            requestMethod = "POST"
            connectTimeout = 8_000
            readTimeout = 8_000
            doOutput = true
            setRequestProperty("Content-Type", "application/json")
            setRequestProperty("Accept", "application/json")
            val key = PosApiClient.apiKey(context)
            if (key.isNotBlank()) {
                setRequestProperty("X-Anchor-Key", key)
            }
        }
        return try {
            OutputStreamWriter(connection.outputStream, Charsets.UTF_8).use { it.write(body.toString()) }
            val code = connection.responseCode
            val stream = if (code in 200..299) connection.inputStream else connection.errorStream
            val text = stream?.bufferedReader(Charsets.UTF_8)?.use { it.readText() }.orEmpty()
            if (code !in 200..299) {
                throw IllegalStateException("POST $path HTTP $code $text")
            }
            JSONObject(text)
        } finally {
            connection.disconnect()
        }
    }

    fun putJson(context: Context, path: String, body: JSONObject): JSONObject {
        val endpoint = "${PosApiClient.apiBase(context).trimEnd('/')}/${path.trimStart('/')}"
        val connection = (URL(endpoint).openConnection() as HttpURLConnection).apply {
            requestMethod = "PUT"
            connectTimeout = 8_000
            readTimeout = 8_000
            doOutput = true
            setRequestProperty("Content-Type", "application/json")
            setRequestProperty("Accept", "application/json")
            val key = PosApiClient.apiKey(context)
            if (key.isNotBlank()) {
                setRequestProperty("X-Anchor-Key", key)
            }
        }
        return try {
            OutputStreamWriter(connection.outputStream, Charsets.UTF_8).use { it.write(body.toString()) }
            val code = connection.responseCode
            val stream = if (code in 200..299) connection.inputStream else connection.errorStream
            val text = stream?.bufferedReader(Charsets.UTF_8)?.use { it.readText() }.orEmpty()
            if (code !in 200..299) {
                throw IllegalStateException("PUT $path HTTP $code $text")
            }
            JSONObject(text)
        } finally {
            connection.disconnect()
        }
    }

    fun lock(context: Context, reason: String, minutes: Int?, source: String): JSONObject? {
        return try {
            val body = JSONObject()
                .put("reason", reason)
                .put("source", source)
            if (minutes != null && minutes > 0) body.put("minutes", minutes)
            val envelope = postJson(context, "phone-lock/lock", body)
            val data = envelope.optJSONObject("data")
            if (data != null) HardcoreLockPrefs.applyStatus(context, data)
            data
        } catch (error: Exception) {
            android.util.Log.e(TAG, "lock failed", error)
            null
        }
    }

    fun unlock(context: Context, code: String?, override: Boolean, source: String): JSONObject? {
        return try {
            val body = JSONObject()
                .put("override", override)
                .put("source", source)
            if (!code.isNullOrBlank()) body.put("code", code)
            val envelope = postJson(context, "phone-lock/unlock", body)
            val data = envelope.optJSONObject("data")
            if (data != null) HardcoreLockPrefs.applyStatus(context, data)
            HardcoreLockPrefs.setLocalLock(context, false, "Unlocked", source)
            data
        } catch (error: Exception) {
            android.util.Log.e(TAG, "unlock failed", error)
            null
        }
    }

    fun registerKey(
        context: Context,
        kind: String,
        token: String,
        label: String? = null,
    ): JSONObject? {
        return try {
            val body = JSONObject()
                .put("kind", kind)
                .put("token", token)
            if (!label.isNullOrBlank()) body.put("label", label)
            val envelope = postJson(context, "phone-lock/keys", body)
            envelope.optJSONObject("data")
        } catch (error: Exception) {
            android.util.Log.e(TAG, "keys register failed", error)
            null
        }
    }

    fun unlockWithKey(context: Context, token: String, purpose: String, source: String = "physical_key"): JSONObject? {
        return try {
            val body = JSONObject()
                .put("token", token)
                .put("purpose", purpose)
                .put("source", source)
            val envelope = postJson(context, "phone-lock/unlock-with-key", body)
            val data = envelope.optJSONObject("data")
            if (data != null) HardcoreLockPrefs.applyStatus(context, data)
            if (purpose == "unlock" || purpose == "loosen") {
                HardcoreLockPrefs.setLocalLock(context, false, "Unlocked with key", source)
            }
            data
        } catch (error: Exception) {
            android.util.Log.e(TAG, "unlock-with-key failed", error)
            null
        }
    }

    fun ackMissionAlarm(context: Context, token: String, source: String = "physical_key"): JSONObject? {
        return try {
            val body = JSONObject().put("token", token).put("source", source)
            val envelope = postJson(context, "phone-lock/mission-alarm/ack", body)
            val data = envelope.optJSONObject("data")
            syncStatus(context)
            data
        } catch (error: Exception) {
            android.util.Log.e(TAG, "mission-alarm/ack failed", error)
            null
        }
    }

    fun setMissionAlarmRinging(context: Context, ringing: Boolean): Boolean {
        return try {
            postJson(context, "phone-lock/mission-alarm/ringing", JSONObject().put("ringing", ringing))
            true
        } catch (error: Exception) {
            android.util.Log.w(TAG, "mission-alarm/ringing failed", error)
            false
        }
    }

    fun startFocus(context: Context, minutes: Int?): JSONObject? {
        return try {
            val body = JSONObject()
            if (minutes != null && minutes > 0) body.put("minutes", minutes)
            val envelope = postJson(context, "phone-lock/focus/start", body)
            val data = envelope.optJSONObject("data")
            if (data != null) {
                HardcoreLockPrefs.setActiveFocus(context, data)
                val rem = data.optInt("remainingSeconds", data.optInt("minutes", 30) * 60)
                HardcoreLockPrefs.setLocalLock(
                    context,
                    true,
                    "Focus session",
                    "focus_session",
                    if (rem > 0) System.currentTimeMillis() + rem * 1000L else 0L
                )
            }
            syncStatus(context)
            data
        } catch (error: Exception) {
            android.util.Log.e(TAG, "focus/start failed", error)
            null
        }
    }

    fun endFocus(context: Context, finishedNote: String? = null): JSONObject? {
        return try {
            val body = JSONObject()
            if (!finishedNote.isNullOrBlank()) body.put("finishedNote", finishedNote)
            val envelope = postJson(context, "phone-lock/focus/end", body)
            val data = envelope.optJSONObject("data")
            HardcoreLockPrefs.setActiveFocus(context, JSONObject().put("active", false))
            syncStatus(context)
            data
        } catch (error: Exception) {
            android.util.Log.e(TAG, "focus/end failed", error)
            null
        }
    }

    fun failFocus(context: Context, packageName: String?): JSONObject? {
        return try {
            val body = JSONObject()
            if (!packageName.isNullOrBlank()) body.put("packageName", packageName)
            val envelope = postJson(context, "phone-lock/focus/fail", body)
            HardcoreLockPrefs.setActiveFocus(context, JSONObject().put("active", false))
            syncStatus(context)
            envelope.optJSONObject("data")
        } catch (error: Exception) {
            android.util.Log.e(TAG, "focus/fail failed", error)
            null
        }
    }

    fun frictionOpen(context: Context, packageName: String): JSONObject? {
        return try {
            val body = JSONObject().put("packageName", packageName)
            val envelope = postJson(context, "phone-lock/friction/open", body)
            val data = envelope.optJSONObject("data")
            if (data != null && (data.optBoolean("capHit", false) || data.optBoolean("deviceUnlockCapHit", false))) {
                syncStatus(context)
            }
            data
        } catch (error: Exception) {
            android.util.Log.e(TAG, "friction/open failed", error)
            null
        }
    }

    fun recordDeviceUnlock(context: Context, source: String = "user_present"): JSONObject? {
        return try {
            val body = JSONObject().put("source", source)
            val envelope = postJson(context, "phone-lock/counters/unlock", body)
            val data = envelope.optJSONObject("data")
            if (data != null && data.optBoolean("lockTriggered", false)) {
                syncStatus(context)
            }
            data
        } catch (error: Exception) {
            android.util.Log.e(TAG, "counters/unlock failed", error)
            null
        }
    }

    fun reportWindDownCapability(
        context: Context,
        dnd: Boolean,
        dim: Boolean,
        greyscale: Boolean,
        missing: List<String>,
    ): JSONObject? {
        return try {
            val arr = JSONArray()
            missing.forEach { arr.put(it) }
            val body = JSONObject()
                .put("dndAvailable", dnd)
                .put("dimAvailable", dim)
                .put("greyscaleAvailable", greyscale)
                .put("missing", arr)
            val envelope = postJson(context, "phone-lock/wind-down/capability", body)
            envelope.optJSONObject("data")
        } catch (error: Exception) {
            android.util.Log.w(TAG, "wind-down/capability failed", error)
            null
        }
    }

    fun recordOnTrack(context: Context, answer: String, promptId: String, shownAtMs: Long): JSONObject? {
        return try {
            val body = JSONObject()
                .put("answer", answer)
                .put("promptId", promptId)
                .put("shownAtUtc", com.pos.mobile.PhoneUnlockApi.isoUtc(shownAtMs))
            val envelope = postJson(context, "phone-lock/on-track", body)
            val data = envelope.optJSONObject("data")
            // Refresh status in case miss triggered lock
            syncStatus(context)
            data
        } catch (error: Exception) {
            android.util.Log.e(TAG, "on-track failed", error)
            null
        }
    }

    fun reportUsage(context: Context, packages: List<Pair<String, Double>>, localDate: String?): JSONObject? {
        return try {
            val arr = JSONArray()
            packages.forEach { (pkg, minutes) ->
                arr.put(JSONObject().put("packageName", pkg).put("usedMinutes", minutes))
            }
            val body = JSONObject().put("packages", arr)
            if (!localDate.isNullOrBlank()) body.put("localDate", localDate)
            val envelope = postJson(context, "phone-lock/usage/report", body)
            envelope.optJSONObject("data")
        } catch (error: Exception) {
            android.util.Log.e(TAG, "usage report failed", error)
            null
        }
    }

    fun overrideStatus(context: Context): JSONObject? {
        return try {
            val envelope = PosApiClient.getJson(context, "phone-lock/overrides/status")
            envelope.optJSONObject("data")
        } catch (error: Exception) {
            android.util.Log.w(TAG, "override status failed", error)
            null
        }
    }

    fun recordOverride(context: Context, kind: String, phrase: String, source: String): JSONObject? {
        val body = JSONObject()
            .put("kind", kind)
            .put("phrase", phrase)
            .put("source", source)
        val envelope = postJson(context, "phone-lock/overrides", body)
        return envelope.optJSONObject("data")
    }
}
