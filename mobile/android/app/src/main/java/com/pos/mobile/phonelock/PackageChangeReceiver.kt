package com.pos.mobile.phonelock

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.os.Build

class PackageChangeReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent?) {
        val action = intent?.action ?: return
        if (action != Intent.ACTION_PACKAGE_ADDED && action != Intent.ACTION_PACKAGE_REPLACED) return
        if (intent.getBooleanExtra(Intent.EXTRA_REPLACING, false) && action == Intent.ACTION_PACKAGE_ADDED) {
            // Updates still get checked below via REPLACED / ADDED pair.
        }
        val pkg = intent.data?.schemeSpecificPart
        BannedInstallGuard.onPackageAdded(context.applicationContext, pkg)
    }

    companion object {
        fun register(context: Context): PackageChangeReceiver {
            val receiver = PackageChangeReceiver()
            val filter = IntentFilter().apply {
                addAction(Intent.ACTION_PACKAGE_ADDED)
                addAction(Intent.ACTION_PACKAGE_REPLACED)
                addDataScheme("package")
            }
            if (Build.VERSION.SDK_INT >= 33) {
                context.applicationContext.registerReceiver(receiver, filter, Context.RECEIVER_NOT_EXPORTED)
            } else {
                context.applicationContext.registerReceiver(receiver, filter)
            }
            return receiver
        }

        fun unregister(context: Context, receiver: PackageChangeReceiver?) {
            if (receiver == null) return
            try {
                context.applicationContext.unregisterReceiver(receiver)
            } catch (_: Exception) {
            }
        }
    }
}
