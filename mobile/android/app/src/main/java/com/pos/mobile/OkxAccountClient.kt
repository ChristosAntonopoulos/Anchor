package com.pos.mobile

import android.content.Context
import org.json.JSONObject
import java.net.HttpURLConnection
import java.net.URL
import java.util.concurrent.Executors

/**
 * Read-only OKX live account feed for the Developer home card.
 * URL is stored as data (prefs) with a baked default — not a hardcoded-only call site.
 */
object OkxAccountClient {
    private const val PREFS = "pos_okx_account"
    private const val KEY_URL = "accountUrl"
    const val DEFAULT_ACCOUNT_URL = "http://185.193.66.50:30091/api/okx/account"
    private val executor = Executors.newSingleThreadExecutor()

    fun accountUrl(context: Context): String {
        val stored = context.applicationContext
            .getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            .getString(KEY_URL, null)
            ?.trim()
        return if (stored.isNullOrBlank()) DEFAULT_ACCOUNT_URL else stored
    }

    fun setAccountUrl(context: Context, url: String) {
        val trimmed = url.trim()
        if (trimmed.isEmpty()) return
        context.applicationContext
            .getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            .edit()
            .putString(KEY_URL, trimmed)
            .apply()
    }

    fun enqueue(work: () -> Unit) {
        executor.execute {
            try {
                work()
            } catch (_: Exception) {
            }
        }
    }

    sealed class AccountFetch {
        data class Ok(val snapshot: com.pos.mobile.launcher.OkxAccountSnapshot) : AccountFetch()
        data class Failed(val message: String, val httpCode: Int? = null) : AccountFetch()
    }

    fun fetchAccount(context: Context): AccountFetch {
        val endpoint = accountUrl(context)
        val connection = (URL(endpoint).openConnection() as HttpURLConnection).apply {
            requestMethod = "GET"
            connectTimeout = 8_000
            readTimeout = 12_000
            setRequestProperty("Accept", "application/json")
        }
        return try {
            val code = connection.responseCode
            val stream = if (code in 200..299) connection.inputStream else connection.errorStream
            val body = stream?.bufferedReader(Charsets.UTF_8)?.use { it.readText() }.orEmpty()
            when {
                code !in 200..299 -> AccountFetch.Failed("HTTP $code", code)
                else -> {
                    val json = runCatching { JSONObject(body) }.getOrElse {
                        return AccountFetch.Failed("Invalid OKX account JSON")
                    }
                    AccountFetch.Ok(com.pos.mobile.launcher.OkxAccountSnapshot.fromJson(json))
                }
            }
        } catch (error: Exception) {
            AccountFetch.Failed(error.message ?: "Network error")
        } finally {
            connection.disconnect()
        }
    }
}
