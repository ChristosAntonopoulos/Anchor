package com.pos.mobile.phonelock

data class ProblematicAppRule(
    val packageName: String,
    val label: String,
    val aliases: List<String> = emptyList(),
    val enabled: Boolean = true,
)

object ProblematicAppMatcher {
    val DEFAULT_RULES = listOf(
        ProblematicAppRule(
            packageName = "com.android.chrome",
            label = "Chrome",
            aliases = listOf(
                "com.chrome.beta",
                "com.chrome.dev",
                "com.chrome.canary",
                "com.google.android.apps.chrome",
            ),
        ),
        ProblematicAppRule(
            packageName = "com.instagram.android",
            label = "Instagram",
        ),
    )

    fun isProblematic(packageName: String?, rules: List<ProblematicAppRule>): Boolean {
        val pkg = packageName?.trim()?.lowercase().orEmpty()
        if (pkg.isBlank()) return false
        for (rule in rules) {
            if (!rule.enabled) continue
            if (rule.packageName.equals(pkg, ignoreCase = true)) return true
            if (rule.aliases.any { it.equals(pkg, ignoreCase = true) }) return true
        }
        return false
    }

    fun isTransientSystemPackage(packageName: String?): Boolean {
        val pkg = packageName?.trim()?.lowercase().orEmpty()
        if (pkg.isBlank()) return false
        if (pkg == "com.android.systemui") return true
        if (pkg.contains("inputmethod") || pkg.contains("keyboard")) return true
        return false
    }
}
