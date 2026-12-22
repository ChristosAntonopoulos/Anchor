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

    private val HOME_CUES = listOf(
        "for you", "top charts", "categories", "editors' choice", "play pass",
        "recommended for you",
    )

    private val BROWSE_CUES = HOME_CUES + listOf(
        "sponsored", "advertisement", "similar apps", "you might also like",
        "search results", "users also installed",
    )

    // Listing identity, not the Install button that also appears on home cards.
    private val LISTING_IDENTITY_CUES = listOf(
        "about this app", "in-app purchases", "uninstall", "what's new",
        "contains ads", "rated for", "data safety",
    )

    private val INSTALLER_CUES = listOf(
        "do you want to install", "install this app", "do you want to update",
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

    fun isPlayHome(haystack: String): Boolean {
        if (haystack.isBlank()) return false
        val lower = haystack.lowercase()
        val looksHome = HOME_CUES.any { lower.contains(it) }
        val looksListing = LISTING_IDENTITY_CUES.any { lower.contains(it) }
        return looksHome && !looksListing
    }

    fun isPlayBrowseSurface(haystack: String): Boolean {
        if (haystack.isBlank()) return false
        val lower = haystack.lowercase()
        return BROWSE_CUES.any { lower.contains(it) } && !isListingScreen(lower)
    }

    fun haystackHits(haystack: String, rules: List<BannedPackageRule>): BannedPackageRule? {
        if (haystack.isBlank()) return null
        val lower = haystack.lowercase()
        val listing = isListingScreen(lower)
        val installer = INSTALLER_CUES.any { lower.contains(it) }
        val browse = isPlayBrowseSurface(haystack)
        for (rule in rules.filter { it.enabled }) {
            if (browse && !listing && !installer) continue
            if (isRealBannedScreen(lower, rule, listing, installer)) return rule
        }
        return null
    }

    private fun isListingScreen(lower: String): Boolean =
        LISTING_IDENTITY_CUES.any { lower.contains(it) }

    private fun isRealBannedScreen(
        lower: String,
        rule: BannedPackageRule,
        listing: Boolean,
        installer: Boolean,
    ): Boolean {
        val pkgHit = packageOrAliasPresent(lower, rule)
        if (pkgHit && (listing || installer || lower.contains("install"))) return true
        if (!listing && !installer) {
            // Dedicated Play search for this banned app is still an install path,
            // but a browse/ad/review mention is not.
            return dedicatedSearchFor(lower, rule)
        }
        if (pkgHit) return true
        if (!identityMention(lower, rule)) return false
        // Reviews and similar-app shelves mention other apps after the listing body.
        return mentionIsListingSubject(lower, rule)
    }

    private fun packageOrAliasPresent(lower: String, rule: BannedPackageRule): Boolean {
        val pkg = rule.packageName.lowercase()
        if (pkg.isNotBlank() && lower.contains(pkg)) return true
        return rule.aliases.any { it.isNotBlank() && lower.contains(it.lowercase()) }
    }

    private fun identityMention(lower: String, rule: BannedPackageRule): Boolean {
        if (rule.playSearchTerms.any { term ->
                val t = term.trim().lowercase()
                t.isNotBlank() && lower.contains(t)
            }
        ) {
            return true
        }
        val label = rule.label.trim().lowercase()
        if (label.length >= 6 && lower.contains(label)) return true
        return label == "boo" && (lower.contains("boo dating") || lower.contains("dating app"))
    }

    private fun dedicatedSearchFor(lower: String, rule: BannedPackageRule): Boolean {
        if (!lower.contains("search")) return false
        if (isPlayBrowseSurface(lower) || HOME_CUES.any { lower.contains(it) }) return false
        return identityMention(lower, rule) || packageOrAliasPresent(lower, rule)
    }

    private fun mentionIsListingSubject(lower: String, rule: BannedPackageRule): Boolean {
        val mentionAt = firstIdentityIndex(lower, rule)
        if (mentionAt < 0) return false
        val reviewsAt = lower.indexOf("ratings and reviews")
        if (reviewsAt >= 0 && mentionAt > reviewsAt) return false
        val similarAt = listOf("similar apps", "you might also like", "users also installed")
            .map { lower.indexOf(it) }
            .filter { it >= 0 }
            .minOrNull()
        if (similarAt != null && mentionAt > similarAt) return false
        return true
    }

    private fun firstIdentityIndex(lower: String, rule: BannedPackageRule): Int {
        val needles = mutableListOf<String>()
        val pkg = rule.packageName.lowercase()
        if (pkg.isNotBlank()) needles.add(pkg)
        needles.addAll(rule.aliases.map { it.lowercase() }.filter { it.isNotBlank() })
        needles.addAll(rule.playSearchTerms.map { it.trim().lowercase() }.filter { it.isNotBlank() })
        val label = rule.label.trim().lowercase()
        if (label.isNotBlank()) needles.add(label)
        if (label == "boo") {
            needles.add("boo dating")
            needles.add("dating app")
        }
        return needles.map { lower.indexOf(it) }.filter { it >= 0 }.minOrNull() ?: -1
    }
}
