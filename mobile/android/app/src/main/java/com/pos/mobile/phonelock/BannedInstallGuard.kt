package com.pos.mobile.phonelock

import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.view.accessibility.AccessibilityNodeInfo

object BannedInstallGuard {
    private const val TAG = "BannedInstallGuard"

    fun sweepInstalled(context: Context) {
        if (!DeviceGuardPrefs.bannedEnabled(context) || !DeviceGuardPrefs.autoRemove(context)) return
        val rules = DeviceGuardPrefs.bannedRules(context)
        for (pkg in BannedInstallMatcher.enabledPackages(rules)) {
            if (isInstalled(context, pkg)) {
                requestUninstall(context, pkg)
                return
            }
        }
    }

    fun onPackageAdded(context: Context, packageName: String?) {
        if (packageName.isNullOrBlank()) return
        if (!DeviceGuardPrefs.bannedEnabled(context)) return
        val rules = DeviceGuardPrefs.bannedRules(context)
        if (!BannedInstallMatcher.isBannedPackage(packageName, rules)) return
        android.util.Log.i(TAG, "Banned package appeared: $packageName")
        GuardBlockActivity.present(
            context,
            "Banned app",
            "This app is blocked and will be removed.",
            packageName,
        )
        if (DeviceGuardPrefs.autoRemove(context)) {
            requestUninstall(context, packageName)
        }
    }

    fun shouldBlockOpen(context: Context, packageName: String?): Boolean {
        if (!DeviceGuardPrefs.bannedEnabled(context)) return false
        return BannedInstallMatcher.isBannedPackage(packageName, DeviceGuardPrefs.bannedRules(context))
    }

    fun confirmPendingUninstall(
        context: Context,
        foregroundPackage: String,
        root: AccessibilityNodeInfo?,
    ): Boolean {
        val pending = DeviceGuardPrefs.pendingUninstall(context) ?: return false
        if (!BannedInstallMatcher.INSTALLER_PACKAGES.contains(foregroundPackage.lowercase())) return false
        return tryConfirmUninstall(context, root, pending)
    }

    fun playListingHit(
        context: Context,
        foregroundPackage: String,
        root: AccessibilityNodeInfo?,
    ): BannedPackageRule? {
        if (!DeviceGuardPrefs.bannedEnabled(context)) return null
        if (!BannedInstallMatcher.PLAY_PACKAGES.contains(foregroundPackage.lowercase())
            && !BannedInstallMatcher.INSTALLER_PACKAGES.contains(foregroundPackage.lowercase())
        ) {
            return null
        }
        val haystack = AccessibilityTree.collectText(root)
        return BannedInstallMatcher.haystackHits(haystack, DeviceGuardPrefs.bannedRules(context))
    }

    fun requestUninstall(context: Context, packageName: String) {
        if (!isInstalled(context, packageName)) {
            DeviceGuardPrefs.clearPendingUninstall(context)
            return
        }
        if (PhoneLockHealth.isDeviceOwner(context)) {
            DeviceOwnerPolicy.apply(context)
            if (!isInstalled(context, packageName)) {
                DeviceGuardPrefs.clearPendingUninstall(context)
                return
            }
        }
        DeviceGuardPrefs.setPendingUninstall(context, packageName)
        val intent = Intent(Intent.ACTION_DELETE).apply {
            data = Uri.parse("package:$packageName")
            addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        }
        try {
            context.startActivity(intent)
        } catch (error: Exception) {
            android.util.Log.e(TAG, "Could not start uninstall for $packageName", error)
        }
    }

    fun isInstalled(context: Context, packageName: String): Boolean {
        return try {
            if (Build.VERSION.SDK_INT >= 33) {
                context.packageManager.getPackageInfo(packageName, PackageManager.PackageInfoFlags.of(0))
            } else {
                @Suppress("DEPRECATION")
                context.packageManager.getPackageInfo(packageName, 0)
            }
            true
        } catch (_: Exception) {
            false
        }
    }

    private fun tryConfirmUninstall(
        context: Context,
        root: AccessibilityNodeInfo?,
        pending: String,
    ): Boolean {
        val haystack = AccessibilityTree.collectText(root).lowercase()
        val mentionsPending = haystack.contains(pending) ||
            DeviceGuardPrefs.bannedRules(context).any { rule ->
                rule.packageName.equals(pending, true) && haystack.contains(rule.label.lowercase())
            }
        if (!mentionsPending && !haystack.contains("uninstall") && !haystack.contains("do you want to uninstall")) {
            return false
        }
        val clicked = AccessibilityTree.clickMatchingButton(
            root,
            listOf("uninstall", "ok", "delete"),
        ) || clickSystemOk(root)
        if (clicked) {
            android.util.Log.i(TAG, "Auto-confirmed uninstall for $pending")
        }
        if (!isInstalled(context, pending)) {
            DeviceGuardPrefs.clearPendingUninstall(context)
        }
        return clicked
    }

    private fun clickSystemOk(root: AccessibilityNodeInfo?): Boolean {
        val button = AccessibilityTree.findByViewId(root, "android:id/button1") ?: return false
        return button.isEnabled && button.performAction(AccessibilityNodeInfo.ACTION_CLICK)
    }
}
