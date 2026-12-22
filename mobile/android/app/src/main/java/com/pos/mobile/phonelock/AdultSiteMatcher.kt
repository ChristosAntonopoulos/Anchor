package com.pos.mobile.phonelock

/**
 * Pure URL-bar matching for Chrome adult blocking.
 * Domain hits are suffix-based. Keywords use token or phrase match to avoid
 * accidental hits such as "sussex" or "analysis". Callers must pass Chrome URL
 * bar text only — never the window title or page body.
 */
object AdultSiteMatcher {
    fun normalizeHost(raw: String?): String {
        if (raw.isNullOrBlank()) return ""
        var value = raw.trim().lowercase()
        value = value.removePrefix("https://").removePrefix("http://")
        value = value.substringBefore('/').substringBefore('?').substringBefore('#')
        if (value.startsWith("www.")) value = value.removePrefix("www.")
        return value.trim('.')
    }

    fun extractHostCandidate(text: String?): String {
        if (text.isNullOrBlank()) return ""
        val trimmed = text.trim()
        val urlLike = Regex("""(?i)\b((?:https?://)?(?:www\.)?[a-z0-9.-]+\.[a-z]{2,})(?:[/:?#]|$)""")
        val match = urlLike.find(trimmed)
        return if (match != null) normalizeHost(match.groupValues[1]) else normalizeHost(trimmed)
    }

    fun hostMatchesDomain(host: String, domain: String): Boolean {
        val h = normalizeHost(host)
        val d = normalizeHost(domain)
        if (h.isBlank() || d.isBlank()) return false
        return h == d || h.endsWith(".$d")
    }

    fun matchesAdultTld(host: String): Boolean {
        val h = normalizeHost(host)
        return AdultBlocklistFallback.ADULT_TLDS.any { h.endsWith(it) }
    }

    fun tokenize(text: String): List<String> =
        text.lowercase().split(Regex("[^a-z0-9]+")).filter { it.isNotBlank() }

    fun keywordHit(text: String, keywords: Collection<String>): String? {
        if (text.isBlank()) return null
        val lower = text.lowercase()
        val tokens = tokenize(lower).toSet()
        for (raw in keywords) {
            val key = raw.trim().lowercase()
            if (key.isBlank()) continue
            if (key.contains(' ')) {
                if (lower.contains(key)) return key
            } else if (tokens.contains(key) || hostContainsToken(lower, key)) {
                return key
            }
        }
        return null
    }

    private fun hostContainsToken(text: String, key: String): Boolean {
        // Match a whole host label or a hyphen/underscore segment, never a
        // substring inside an unrelated label (sussex, analysis, essexporn).
        val host = extractHostCandidate(text)
        if (host.isBlank() || key.isBlank()) return false
        return host.split('.').any { label ->
            label == key || label.split('-', '_').any { part -> part == key }
        }
    }

    fun isBlocked(
        sample: String?,
        domains: Collection<String>,
        keywords: Collection<String>,
    ): Boolean {
        if (sample.isNullOrBlank()) return false
        val host = extractHostCandidate(sample)
        if (host.isNotBlank()) {
            if (matchesAdultTld(host)) return true
            if (domains.any { hostMatchesDomain(host, it) }) return true
            if (keywordHit(host, keywords) != null) return true
        }
        return keywordHit(sample, keywords) != null
    }
}
