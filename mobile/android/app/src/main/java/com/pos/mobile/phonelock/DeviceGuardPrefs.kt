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
    private const val KEY_DNS_JSON = "privateDnsJson"
    private const val KEY_OVERRIDE_JSON = "overrideExitJson"
    private const val KEY_PROBLEMATIC_JSON = "problematicAppsJson"

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(NAME, Context.MODE_PRIVATE)

    fun applyGuard(context: Context, data: JSONObject) {
        val banned = data.optJSONObject("bannedInstall") ?: JSONObject()
        val adult = data.optJSONObject("adultBlock") ?: JSONObject()
        val editor = prefs(context).edit()
            .putString(KEY_BANNED_JSON, banned.toString())
            .putString(KEY_ADULT_JSON, adult.toString())
            .putBoolean(KEY_SYNCED, true)
        data.optJSONObject("privateDns")?.let { editor.putString(KEY_DNS_JSON, it.toString()) }
        data.optJSONObject("overrideExit")?.let { editor.putString(KEY_OVERRIDE_JSON, it.toString()) }
        data.optJSONObject("problematicApps")?.let { editor.putString(KEY_PROBLEMATIC_JSON, it.toString()) }
        editor.apply()
    }

    fun applyFromStatusOrConfig(context: Context, data: JSONObject) {
        if (data.has("bannedInstall") || data.has("adultBlock") || data.has("privateDns") || data.has("overrideExit") || data.has("problematicApps")) {
            applyGuard(context, data)
        }
        if (data.has("overridePauseUntilUtc") || data.has("overridePauseActive")) {
            val until = data.optString("overridePauseUntilUtc")
            if (data.optBoolean("overridePauseActive", false) && until.isNotBlank()) {
                val ms = parseUtcMs(until)
                if (ms > 0L) HardcoreLockPrefs.setOverridePauseUntil(context, ms)
            } else if (!data.optBoolean("overridePauseActive", false)) {
                HardcoreLockPrefs.setOverridePauseUntil(context, 0L)
            }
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

    fun problematicEnabled(context: Context): Boolean =
        problematicJson(context).optBoolean("enabled", true)

    fun problematicRules(context: Context): List<ProblematicAppRule> {
        if (!prefs(context).contains(KEY_PROBLEMATIC_JSON)) {
            return ProblematicAppMatcher.DEFAULT_RULES
        }
        val json = problematicJson(context)
        val arr = json.optJSONArray("packages") ?: return emptyList()
        return buildList {
            for (i in 0 until arr.length()) {
                val obj = arr.optJSONObject(i) ?: continue
                val pkg = obj.optString("packageName").trim()
                if (pkg.isBlank()) continue
                add(
                    ProblematicAppRule(
                        packageName = pkg,
                        label = obj.optString("label", pkg),
                        aliases = jsonStrings(obj.optJSONArray("aliases")),
                        enabled = obj.optBoolean("enabled", true),
                    )
                )
            }
        }
    }

    fun isProblematicApp(context: Context, packageName: String?): Boolean {
        if (!problematicEnabled(context)) return false
        return ProblematicAppMatcher.isProblematic(packageName, problematicRules(context))
    }

    fun browserPackages(context: Context): Set<String> {
        val synced = jsonStrings(adultJson(context).optJSONArray("browserPackages"))
        return if (synced.isEmpty()) AdultBlocklistFallback.BROWSER_PACKAGES
        else synced.map { it.lowercase() }.toSet()
    }

    fun privateDnsEnabled(context: Context): Boolean =
        dnsJson(context).optBoolean("enabled", true)

    fun privateDnsHostname(context: Context): String =
        dnsJson(context).optString("hostname", "family-filter-dns.cleanbrowsing.org")
            .ifBlank { "family-filter-dns.cleanbrowsing.org" }

    fun overrideEnabled(context: Context): Boolean =
        overrideJson(context).optBoolean("enabled", true)

    fun overrideCountdownSeconds(context: Context): Int =
        overrideJson(context).optInt("countdownSeconds", 60).coerceIn(15, 180)

    fun overrideChordHoldMs(context: Context): Long =
        overrideJson(context).optInt("chordHoldMs", 5000).coerceIn(3000, 15000).toLong()

    fun overrideHiddenHoldMs(context: Context): Long =
        overrideJson(context).optInt("hiddenHoldMs", 10000).coerceIn(5000, 20000).toLong()

    fun tempPauseMinutes(context: Context): Int =
        overrideJson(context).optInt("tempPauseMinutes", 15).coerceIn(1, 15)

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
    private fun dnsJson(context: Context): JSONObject = read(context, KEY_DNS_JSON)
    private fun overrideJson(context: Context): JSONObject = read(context, KEY_OVERRIDE_JSON)
    private fun problematicJson(context: Context): JSONObject = read(context, KEY_PROBLEMATIC_JSON)

    private fun read(context: Context, key: String): JSONObject {
        val raw = prefs(context).getString(key, "{}") ?: "{}"
        return try {
            JSONObject(raw)
        } catch (_: Exception) {
            JSONObject()
        }
    }

    private fun parseUtcMs(raw: String): Long {
        return try {
            val cleaned = raw.trim().removeSuffix("Z")
            val fmt = java.text.SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ss", java.util.Locale.US)
            fmt.timeZone = java.util.TimeZone.getTimeZone("UTC")
            fmt.parse(cleaned.take(19))?.time ?: 0L
        } catch (_: Exception) {
            0L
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
