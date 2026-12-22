package com.pos.mobile.phonelock

import android.accessibilityservice.AccessibilityService
import android.content.Context
import android.view.accessibility.AccessibilityNodeInfo

object AdultSiteGuard {
    private val URL_BAR_IDS = listOf(
        "com.android.chrome:id/url_bar",
        "com.android.chrome:id/search_box_text",
        "com.android.chrome:id/location_bar_status",
        "com.chrome.beta:id/url_bar",
        "com.chrome.beta:id/search_box_text",
        "com.chrome.dev:id/url_bar",
        "com.chrome.dev:id/search_box_text",
        "com.chrome.canary:id/url_bar",
        "com.chrome.canary:id/search_box_text",
    )

    fun isBrowser(context: Context, packageName: String?): Boolean {
        if (packageName.isNullOrBlank()) return false
        return DeviceGuardPrefs.browserPackages(context).contains(packageName.lowercase())
    }

    fun inspect(
        service: AccessibilityService,
        context: Context,
        root: AccessibilityNodeInfo?,
        eventTitle: String?,
    ): Boolean {
        if (!DeviceGuardPrefs.adultEnabled(context)) return false
        val domains = DeviceGuardPrefs.adultDomains(context)
        val keywords = DeviceGuardPrefs.adultKeywords(context)
        val urlBar = AccessibilityTree.firstTextByViewIds(root, URL_BAR_IDS)
        val samples = listOf(
            urlBar,
            eventTitle.orEmpty(),
            AccessibilityTree.collectText(root, limit = 40),
        )
        val hit = samples.firstOrNull { AdultSiteMatcher.isBlocked(it, domains, keywords) } ?: return false
        try {
            service.performGlobalAction(AccessibilityService.GLOBAL_ACTION_BACK)
        } catch (_: Exception) {
        }
        GuardBlockActivity.present(
            context,
            "Site blocked",
            "Adult sites are blocked in Chrome.",
            hit.take(80),
        )
        return true
    }
}
