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
            UsageCapMonitor.cacheCapsFromConfig(context, data)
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
}
