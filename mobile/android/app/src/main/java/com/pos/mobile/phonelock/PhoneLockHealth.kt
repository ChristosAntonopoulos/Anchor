package com.pos.mobile.phonelock

import android.accessibilityservice.AccessibilityServiceInfo
import android.app.admin.DevicePolicyManager
import android.content.ComponentName
import android.content.Context
import android.provider.Settings
import android.view.accessibility.AccessibilityManager
import com.pos.mobile.PhoneLockReceiver

object PhoneLockHealth {
    fun isAccessibilityEnabled(context: Context): Boolean {
        return try {
            val am = context.getSystemService(Context.ACCESSIBILITY_SERVICE) as AccessibilityManager
            val enabled = am.getEnabledAccessibilityServiceList(AccessibilityServiceInfo.FEEDBACK_ALL_MASK)
            val expected = ComponentName(context, HardcorePhoneLockService::class.java).flattenToString()
            enabled.any {
                val id = it.resolveInfo?.serviceInfo?.let { si ->
                    ComponentName(si.packageName, si.name).flattenToString()
                }
                id == expected || it.id.contains("HardcorePhoneLockService")
            }
        } catch (_: Exception) {
            false
        }
    }

    fun isDeviceOwner(context: Context): Boolean {
        return try {
            val dpm = context.getSystemService(Context.DEVICE_POLICY_SERVICE) as DevicePolicyManager
            dpm.isDeviceOwnerApp(context.packageName)
        } catch (_: Exception) {
            false
        }
    }

    fun isDeviceAdmin(context: Context): Boolean {
        return try {
            val dpm = context.getSystemService(Context.DEVICE_POLICY_SERVICE) as DevicePolicyManager
            dpm.isAdminActive(ComponentName(context, PhoneLockReceiver::class.java))
        } catch (_: Exception) {
            false
        }
    }

    fun privateDnsHostname(context: Context): String {
        return try {
            Settings.Global.getString(context.contentResolver, "private_dns_specifier").orEmpty()
        } catch (_: Exception) {
            ""
        }
    }

    fun privateDnsMode(context: Context): String {
        return try {
            Settings.Global.getString(context.contentResolver, "private_dns_mode").orEmpty()
        } catch (_: Exception) {
            ""
        }
    }

    fun isPrivateDnsMatching(context: Context): Boolean {
        if (!DeviceGuardPrefs.privateDnsEnabled(context)) return true
        return isPrivateDnsEnforcing(context)
    }

    fun isPrivateDnsEnforcing(context: Context): Boolean {
        if (!DeviceGuardPrefs.privateDnsEnabled(context)) return false
        val want = DeviceGuardPrefs.privateDnsHostname(context)
        if (want.isBlank()) return false
        val mode = privateDnsMode(context)
        val host = privateDnsHostname(context)
        return mode.equals("hostname", ignoreCase = true) && host.equals(want, ignoreCase = true)
    }

    fun snapshot(context: Context): Map<String, Boolean> = mapOf(
        "accessibility" to isAccessibilityEnabled(context),
        "usageAccess" to UsageCapMonitor.hasUsageAccess(context),
        "privateDns" to isPrivateDnsMatching(context),
        "deviceOwner" to isDeviceOwner(context),
        "deviceAdmin" to isDeviceAdmin(context),
        "masterArmed" to isAccessibilityEnabled(context),
    )
}
