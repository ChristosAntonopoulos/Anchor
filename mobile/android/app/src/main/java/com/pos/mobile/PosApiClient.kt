package com.pos.mobile

import android.content.Context
import org.json.JSONObject
import java.io.OutputStreamWriter
import java.net.HttpURLConnection
import java.net.URL
import java.text.SimpleDateFormat
import java.util.Locale
import java.util.TimeZone
import java.util.concurrent.Executors

/**
 * Shared Anchor API access for native launcher cards (same base URL as unlock sync).
 */
object PosApiClient {
    private const val PREFS = "pos_unlock"
    private const val KEY_URL = "apiUrl"
    private const val KEY_API_KEY = "anchorApiKey"
    const val DEFAULT_URL = "http://185.193.66.50:31247/api"
    private val executor = Executors.newSingleThreadExecutor()

    fun apiBase(context: Context): String {
        return context.applicationContext
            .getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            .getString(KEY_URL, DEFAULT_URL)
            ?: DEFAULT_URL
    }

    fun apiKey(context: Context): String {
        return context.applicationContext
            .getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            .getString(KEY_API_KEY, "")
            .orEmpty()
    }

    fun enqueue(work: () -> Unit) {
        executor.execute {
            try {
                work()
            } catch (_: Exception) {
            }
        }
    }

    fun getJson(context: Context, path: String, connectTimeoutMs: Int = 8_000, readTimeoutMs: Int = 8_000): JSONObject {
        val endpoint = "${apiBase(context).trimEnd('/')}/${path.trimStart('/')}"
        val connection = (URL(endpoint).openConnection() as HttpURLConnection).apply {
            requestMethod = "GET"
            connectTimeout = connectTimeoutMs
            readTimeout = readTimeoutMs
            setRequestProperty("Accept", "application/json")
            val key = apiKey(context)
            if (key.isNotBlank()) {
                setRequestProperty("X-Anchor-Key", key)
            }
        }
        return try {
            val code = connection.responseCode
            val stream = if (code in 200..299) connection.inputStream else connection.errorStream
            val body = stream?.bufferedReader(Charsets.UTF_8)?.use { it.readText() }.orEmpty()
            if (code !in 200..299) {
                throw IllegalStateException("GET $path returned HTTP $code")
            }
            JSONObject(body)
        } finally {
            connection.disconnect()
        }
    }

    fun postJson(context: Context, path: String, body: JSONObject, connectTimeoutMs: Int = 8_000, readTimeoutMs: Int = 8_000): JSONObject {
        return sendJson(context, "POST", path, body, connectTimeoutMs, readTimeoutMs)
    }

    fun putJson(context: Context, path: String, body: JSONObject, connectTimeoutMs: Int = 8_000, readTimeoutMs: Int = 8_000): JSONObject {
        return sendJson(context, "PUT", path, body, connectTimeoutMs, readTimeoutMs)
    }

    private fun sendJson(
        context: Context,
        method: String,
        path: String,
        body: JSONObject,
        connectTimeoutMs: Int,
        readTimeoutMs: Int,
    ): JSONObject {
        val endpoint = "${apiBase(context).trimEnd('/')}/${path.trimStart('/')}"
        val connection = (URL(endpoint).openConnection() as HttpURLConnection).apply {
            requestMethod = method
            connectTimeout = connectTimeoutMs
            readTimeout = readTimeoutMs
            doOutput = true
            setRequestProperty("Content-Type", "application/json")
            setRequestProperty("Accept", "application/json")
            val key = apiKey(context)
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
                throw IllegalStateException("$method $path returned HTTP $code")
            }
            JSONObject(text)
        } finally {
            connection.disconnect()
        }
    }

    fun parseUtcMillis(raw: String?): Long? {
        if (raw.isNullOrBlank()) return null
        val patterns = listOf(
            "yyyy-MM-dd'T'HH:mm:ss.SSSSSSS'Z'",
            "yyyy-MM-dd'T'HH:mm:ss.SSS'Z'",
            "yyyy-MM-dd'T'HH:mm:ss'Z'",
        )
        for (pattern in patterns) {
            try {
                val format = SimpleDateFormat(pattern, Locale.US)
                format.timeZone = TimeZone.getTimeZone("UTC")
                return format.parse(raw)?.time
            } catch (_: Exception) {
            }
        }
        return null
    }
}
