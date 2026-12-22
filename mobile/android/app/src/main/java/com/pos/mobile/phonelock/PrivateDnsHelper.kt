package com.pos.mobile.phonelock

import android.app.admin.DevicePolicyManager
import android.content.ComponentName
import android.content.Context
import android.os.Build
import android.os.UserManager
import android.provider.Settings
import com.pos.mobile.PhoneLockReceiver

object PrivateDnsHelper {
    fun apply(context: Context) {
        if (!DeviceGuardPrefs.privateDnsEnabled(context)) return
        val host = DeviceGuardPrefs.privateDnsHostname(context)
        if (host.isBlank()) return
        if (applyDeviceOwner(context, host)) return
        applySecureSettings(context, host)
    }

    fun lockIfDeviceOwner(context: Context) {
        if (!PhoneLockHealth.isDeviceOwner(context)) return
        apply(context)
        try {
            val dpm = context.getSystemService(Context.DEVICE_POLICY_SERVICE) as DevicePolicyManager
            val admin = ComponentName(context, PhoneLockReceiver::class.java)
            dpm.addUserRestriction(admin, UserManager.DISALLOW_CONFIG_PRIVATE_DNS)
        } catch (error: Exception) {
            android.util.Log.w("PrivateDns", "Could not lock Private DNS config", error)
        }
    }

    private fun applyDeviceOwner(context: Context, host: String): Boolean {
        if (Build.VERSION.SDK_INT < 29) return false
        if (!PhoneLockHealth.isDeviceOwner(context) && !PhoneLockHealth.isDeviceAdmin(context)) return false
        return try {
            val dpm = context.getSystemService(Context.DEVICE_POLICY_SERVICE) as DevicePolicyManager
            val admin = ComponentName(context, PhoneLockReceiver::class.java)
            val result = dpm.setGlobalPrivateDnsModeSpecifiedHost(admin, host)
            result == DevicePolicyManager.PRIVATE_DNS_SET_NO_ERROR
        } catch (error: Exception) {
            android.util.Log.d("PrivateDns", "Device owner DNS apply skipped: ${error.message}")
            false
        }
    }

    private fun applySecureSettings(context: Context, host: String) {
        try {
            Settings.Global.putString(context.contentResolver, "private_dns_mode", "hostname")
            Settings.Global.putString(context.contentResolver, "private_dns_specifier", host)
        } catch (error: Exception) {
            android.util.Log.d("PrivateDns", "Private DNS needs user/settings grant: ${error.message}")
        }
    }
}
