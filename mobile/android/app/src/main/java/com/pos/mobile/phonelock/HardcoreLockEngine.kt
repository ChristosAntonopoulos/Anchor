package com.pos.mobile.phonelock

import android.content.Context
import android.content.Intent
import android.net.Uri
import android.provider.Settings

object HardcoreLockEngine {
    const val OWN_PACKAGE = "com.pos.mobile"

    val ALWAYS_ALLOW = setOf(
        OWN_PACKAGE,
        "com.google.android.dialer",
        "com.samsung.android.dialer",
        "com.android.dialer",
        "com.android.phone",
        "com.android.server.telecom",
        "com.android.incallui",
        "com.android.emergency",
        "com.google.android.apps.safetyhub",
        "com.android.systemui",
        "com.android.contacts",
        "com.samsung.android.contacts",
        "com.google.android.contacts",
        "com.android.permissioncontroller",
        "com.google.android.permissioncontroller",
        "com.android.intentresolver",
        "com.android.vpndialogs",
    )

    private val STRICT_BLOCK = setOf(
        "com.android.settings",
        "com.android.systemui.settings",
        "com.android.packageinstaller",
        "com.google.android.packageinstaller",
        "com.samsung.android.packageinstaller",
        "com.android.vending", // Play Store installs
    )

    fun shouldBlock(context: Context, packageName: String?): Boolean {
        if (packageName.isNullOrBlank()) return false
        val pkg = packageName.lowercase()
        if (HardcoreLockPrefs.isOverridePaused(context)) return false
        val focusBlocks = HardcoreLockPrefs.isFocusActive(context)
        if (!HardcoreLockPrefs.isLockActive(context) && !isCapLockedOnly(context, pkg) && !focusBlocks) {
            return false
        }
        if (isAlwaysAllowed(context, pkg)) return false

        val strict = HardcoreLockPrefs.isStrict(context)
        if (strict && isStrictBlocked(pkg)) return true

        if (isCapLockedOnly(context, pkg)) return true
        if (focusBlocks) return true
        if (!HardcoreLockPrefs.isLockActive(context)) return false

        return !HardcoreLockPrefs.allowlist(context).contains(pkg)
    }

    fun isAlwaysAllowed(context: Context, packageName: String): Boolean {
        val pkg = packageName.lowercase()
        if (ALWAYS_ALLOW.contains(pkg)) return true
        if (pkg.contains("dialer") || pkg.contains("incallui") || pkg.contains("emergency")) return true
        if (HardcoreLockPrefs.allowlist(context).contains(pkg)) return true
        return false
    }

    fun isStrictBlocked(packageName: String): Boolean {
        val pkg = packageName.lowercase()
        if (STRICT_BLOCK.contains(pkg)) return true
        if (pkg.contains("packageinstaller")) return true
        if (pkg == "com.android.settings" || pkg.startsWith("com.android.settings.")) return true
        return false
    }

    private fun isCapLockedOnly(context: Context, pkg: String): Boolean {
        return HardcoreLockPrefs.isEnabled(context)
            && HardcoreLockPrefs.isMasterArmed(context)
            && HardcoreLockPrefs.capLocked(context).contains(pkg)
    }

    fun openDialer(context: Context) {
        val dial = Intent(Intent.ACTION_DIAL).apply {
            data = Uri.parse("tel:")
            addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        }
        try {
            context.startActivity(dial)
            return
        } catch (_: Exception) {
        }
        for (pkg in listOf(
            "com.google.android.dialer",
            "com.samsung.android.dialer",
            "com.android.dialer",
        )) {
            try {
                val launch = context.packageManager.getLaunchIntentForPackage(pkg) ?: continue
                launch.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                context.startActivity(launch)
                return
            } catch (_: Exception) {
            }
        }
    }

    fun openAccessibilitySettings(context: Context) {
        try {
            context.startActivity(
                Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            )
        } catch (_: Exception) {
            context.startActivity(
                Intent(Settings.ACTION_SETTINGS).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            )
        }
    }

    fun openUsageAccessSettings(context: Context) {
        try {
            context.startActivity(
                Intent(Settings.ACTION_USAGE_ACCESS_SETTINGS).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            )
        } catch (_: Exception) {
        }
    }

    fun openOverlaySettings(context: Context) {
        try {
            context.startActivity(
                Intent(
                    Settings.ACTION_MANAGE_OVERLAY_PERMISSION,
                    Uri.parse("package:${context.packageName}")
                ).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            )
        } catch (_: Exception) {
        }
    }

    fun presentLockScreen(context: Context, blockedPackage: String?) {
        val intent = Intent(context, HardcoreLockActivity::class.java).apply {
            addFlags(
                Intent.FLAG_ACTIVITY_NEW_TASK
                    or Intent.FLAG_ACTIVITY_CLEAR_TOP
                    or Intent.FLAG_ACTIVITY_SINGLE_TOP
                    or Intent.FLAG_ACTIVITY_REORDER_TO_FRONT
            )
            putExtra(HardcoreLockActivity.EXTRA_BLOCKED_PACKAGE, blockedPackage)
            if (HardcoreLockPrefs.capLocked(context).contains(blockedPackage?.lowercase().orEmpty())
                && !HardcoreLockPrefs.isLockActive(context)
            ) {
                putExtra(HardcoreLockActivity.EXTRA_REASON_OVERRIDE, "Daily cap reached for this app")
            }
        }
        try {
            context.startActivity(intent)
        } catch (error: Exception) {
            android.util.Log.e("HardcoreLock", "Could not present lock activity", error)
        }
    }
}
