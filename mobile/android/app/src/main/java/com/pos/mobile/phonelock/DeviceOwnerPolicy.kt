package com.pos.mobile.phonelock

import android.app.admin.DevicePolicyManager
import android.content.ComponentName
import android.content.Context
import android.os.Build
import android.os.Bundle
import android.os.UserManager
import com.pos.mobile.PhoneLockReceiver

object DeviceOwnerPolicy {
    const val ADB_SET_DEVICE_OWNER =
        "adb shell dpm set-device-owner com.pos.mobile/.PhoneLockReceiver"

    fun apply(context: Context) {
        if (!PhoneLockHealth.isDeviceOwner(context)) return
        val dpm = context.getSystemService(Context.DEVICE_POLICY_SERVICE) as DevicePolicyManager
        val admin = ComponentName(context, PhoneLockReceiver::class.java)
        hideOrSuspendBanned(context, dpm, admin)
        PrivateDnsHelper.lockIfDeviceOwner(context)
        restrictChrome(dpm, admin)
        antiTamper(context, dpm, admin)
    }

    private fun hideOrSuspendBanned(
        context: Context,
        dpm: DevicePolicyManager,
        admin: ComponentName,
    ) {
        if (!DeviceGuardPrefs.bannedEnabled(context)) return
        val pkgs = BannedInstallMatcher.enabledPackages(DeviceGuardPrefs.bannedRules(context)).toTypedArray()
        if (pkgs.isEmpty()) return
        try {
            if (Build.VERSION.SDK_INT >= 24) {
                dpm.setPackagesSuspended(admin, pkgs, true)
            }
        } catch (error: Exception) {
            android.util.Log.w("DeviceOwner", "suspend failed", error)
        }
        for (pkg in pkgs) {
            try {
                dpm.setApplicationHidden(admin, pkg, true)
            } catch (_: Exception) {
            }
        }
    }

    private fun restrictChrome(dpm: DevicePolicyManager, admin: ComponentName) {
        val restrictions = Bundle().apply {
            putBoolean("ForceGoogleSafeSearch", true)
            putInt("IncognitoModeAvailability", 1)
            putString("DnsOverHttpsMode", "off")
        }
        for (pkg in AdultBlocklistFallback.BROWSER_PACKAGES) {
            try {
                dpm.setApplicationRestrictions(admin, pkg, restrictions)
            } catch (_: Exception) {
            }
        }
    }

    private fun antiTamper(
        context: Context,
        dpm: DevicePolicyManager,
        admin: ComponentName,
    ) {
        try {
            dpm.addUserRestriction(admin, UserManager.DISALLOW_APPS_CONTROL)
            dpm.addUserRestriction(admin, UserManager.DISALLOW_UNINSTALL_APPS)
            dpm.setUninstallBlocked(admin, context.packageName, true)
        } catch (error: Exception) {
            android.util.Log.w("DeviceOwner", "anti-tamper failed", error)
        }
    }
}
