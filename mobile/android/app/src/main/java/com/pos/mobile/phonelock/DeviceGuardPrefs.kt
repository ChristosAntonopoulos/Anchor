package com.pos.mobile.phonelock

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject

object DeviceGuardPrefs {
    private const val NAME = "anchor_device_guard"
    private const val KEY_BANNED_JSON = "bannedInstallJson"
    private const val KEY_ADULT_JSON = "adultBlockJson"
    private const val KEY_SYNCED = "synced"
    private const val KEY_PENDING_UNINSTALL = "pendingUninstallPkg"
    private const val KEY_PENDING_UNTIL = "pendingUninstallUntilMs"

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(NAME, Context.MODE_PRIVATE)

    fun applyGuard(context: Context, data: JSONObject) {
        val banned = data.optJSONObject("bannedInstall") ?: JSONObject()
        val adult = data.optJSONObject("adultBlock") ?: JSONObject()
        prefs(context).edit()
            .putString(KEY_BANNED_JSON, banned.toString())
            .putString(KEY_ADULT_JSON, adult.toString())
            .putBoolean(KEY_SYNCED, true)
            .apply()
    }

    fun applyFromStatusOrConfig(context: Context, data: JSONObject) {
        if (data.has("bannedInstall") || data.has("adultBlock")) {
            applyGuard(context, data)
        }
    }

    fun bannedEnabled(context: Context): Boolean =
        bannedJson(context).optBoolean("enabled", true)

    fun autoRemove(context: Context): Boolean =
        bannedJson(context).optBoolean("autoRemove", true)

    fun bannedRules(context: Context): List<BannedPackageRule> {
        val arr = bannedJson(context).optJSONArray("packages")
        if (arr == null || arr.length() == 0) {
            return if (prefs(context).getBoolean(KEY_SYNCED, false)) emptyList()
            else BannedInstallMatcher.DEFAULT_RULES
        }
        return buildList {
            for (i in 0 until arr.length()) {
                val obj = arr.optJSONObject(i) ?: continue
                val pkg = obj.optString("packageName").trim()
                if (pkg.isBlank()) continue
                add(
                    BannedPackageRule(
                        packageName = pkg,
                        label = obj.optString("label", pkg),
                        aliases = jsonStrings(obj.optJSONArray("aliases")),
                        playSearchTerms = jsonStrings(obj.optJSONArray("playSearchTerms")),
                        enabled = obj.optBoolean("enabled", true),
                    )
                )
            }
        }
    }

    fun adultEnabled(context: Context): Boolean =
        adultJson(context).optBoolean("enabled", true)

    fun adultDomains(context: Context): List<String> {
        val synced = jsonStrings(adultJson(context).optJSONArray("domains"))
        return if (synced.isEmpty()) AdultBlocklistFallback.DOMAINS else synced
    }

    fun adultKeywords(context: Context): List<String> {
        val synced = jsonStrings(adultJson(context).optJSONArray("keywords"))
        return if (synced.isEmpty()) AdultBlocklistFallback.KEYWORDS else synced
    }

    fun browserPackages(context: Context): Set<String> {
        val synced = jsonStrings(adultJson(context).optJSONArray("browserPackages"))
        return if (synced.isEmpty()) AdultBlocklistFallback.BROWSER_PACKAGES
        else synced.map { it.lowercase() }.toSet()
    }

    fun setPendingUninstall(context: Context, packageName: String, ttlMs: Long = 20_000L) {
        prefs(context).edit()
            .putString(KEY_PENDING_UNINSTALL, packageName.lowercase())
            .putLong(KEY_PENDING_UNTIL, System.currentTimeMillis() + ttlMs)
            .apply()
    }

    fun pendingUninstall(context: Context): String? {
        val until = prefs(context).getLong(KEY_PENDING_UNTIL, 0L)
        if (until < System.currentTimeMillis()) return null
        return prefs(context).getString(KEY_PENDING_UNINSTALL, null)?.takeIf { it.isNotBlank() }
    }

    fun clearPendingUninstall(context: Context) {
        prefs(context).edit().remove(KEY_PENDING_UNINSTALL).remove(KEY_PENDING_UNTIL).apply()
    }

    private fun bannedJson(context: Context): JSONObject = read(context, KEY_BANNED_JSON)
    private fun adultJson(context: Context): JSONObject = read(context, KEY_ADULT_JSON)

    private fun read(context: Context, key: String): JSONObject {
        val raw = prefs(context).getString(key, "{}") ?: "{}"
        return try {
            JSONObject(raw)
        } catch (_: Exception) {
            JSONObject()
        }
    }

    private fun jsonStrings(arr: JSONArray?): List<String> {
        if (arr == null) return emptyList()
        return buildList {
            for (i in 0 until arr.length()) {
                val v = arr.optString(i).trim()
                if (v.isNotBlank()) add(v)
            }
        }
    }
}
