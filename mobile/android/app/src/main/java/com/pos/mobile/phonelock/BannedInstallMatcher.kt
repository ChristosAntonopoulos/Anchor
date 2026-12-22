package com.pos.mobile.phonelock

data class BannedPackageRule(
    val packageName: String,
    val label: String,
    val aliases: List<String> = emptyList(),
    val playSearchTerms: List<String> = emptyList(),
    val enabled: Boolean = true,
)

object BannedInstallMatcher {
    val DEFAULT_RULES = listOf(
        BannedPackageRule(
            packageName = "enterprises.dating.boo",
            label = "Boo",
            aliases = listOf("enter.boo.dating"),
            playSearchTerms = listOf("boo dating", "boo dating app", "enterprises.dating.boo"),
        ),
        BannedPackageRule(
            packageName = "com.whatsapp",
            label = "WhatsApp",
            playSearchTerms = listOf("whatsapp messenger", "com.whatsapp"),
        ),
        BannedPackageRule(
            packageName = "com.whatsapp.w4b",
            label = "WhatsApp Business",
            playSearchTerms = listOf("whatsapp business", "com.whatsapp.w4b"),
        ),
    )

    val PLAY_PACKAGES = setOf("com.android.vending")

    val INSTALLER_PACKAGES = setOf(
        "com.android.packageinstaller",
        "com.google.android.packageinstaller",
        "com.samsung.android.packageinstaller",
        "com.google.android.permissioncontroller",
    )

    fun enabledPackages(rules: List<BannedPackageRule>): Set<String> =
        rules.filter { it.enabled }.flatMap { listOf(it.packageName) + it.aliases }
            .map { it.lowercase() }
            .filter { it.isNotBlank() }
            .toSet()

    fun isBannedPackage(packageName: String?, rules: List<BannedPackageRule>): Boolean {
        if (packageName.isNullOrBlank()) return false
        val pkg = packageName.lowercase()
        return enabledPackages(rules).contains(pkg)
    }

    fun haystackHits(haystack: String, rules: List<BannedPackageRule>): BannedPackageRule? {
        if (haystack.isBlank()) return null
        val lower = haystack.lowercase()
        for (rule in rules.filter { it.enabled }) {
            val pkg = rule.packageName.lowercase()
            if (pkg.isNotBlank() && lower.contains(pkg)) return rule
            if (rule.aliases.any { it.isNotBlank() && lower.contains(it.lowercase()) }) return rule
            if (rule.playSearchTerms.any { term ->
                    val t = term.trim().lowercase()
                    t.isNotBlank() && lower.contains(t)
                }
            ) {
                return rule
            }
            val label = rule.label.trim().lowercase()
            if (label.length >= 6 && lower.contains(label)) return rule
            // Short labels such as "Boo" need a dating/app cue so Play home is not blocked.
            if (label == "boo" && (lower.contains("boo dating") || lower.contains("dating app"))) {
                return rule
            }
        }
        return null
    }
}
