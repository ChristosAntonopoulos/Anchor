package com.pos.mobile.phonelock

import android.accessibilityservice.AccessibilityServiceInfo
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import android.provider.Settings
import android.view.accessibility.AccessibilityManager
import com.facebook.react.bridge.Arguments
import com.facebook.react.bridge.Promise
import com.facebook.react.bridge.ReactApplicationContext
import com.facebook.react.bridge.ReactContextBaseJavaModule
import com.facebook.react.bridge.ReactMethod
import com.facebook.react.bridge.ReadableMap
import com.pos.mobile.PosApiClient
import org.json.JSONObject

class HardcorePhoneLockModule(private val ctx: ReactApplicationContext) :
    ReactContextBaseJavaModule(ctx) {

    override fun getName(): String = "HardcorePhoneLock"

    @ReactMethod
    fun getPermissionStatus(promise: Promise) {
        try {
            val map = Arguments.createMap()
            map.putBoolean("accessibility", isAccessibilityEnabled())
            map.putBoolean("usageAccess", UsageCapMonitor.hasUsageAccess(ctx))
            map.putBoolean(
                "overlay",
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) Settings.canDrawOverlays(ctx) else true
            )
            map.putBoolean("notifications", notificationsGranted())
            map.putBoolean("deviceAdmin", com.pos.mobile.PhoneLock.isAdminActive(ctx))
            map.putBoolean("masterArmed", HardcoreLockPrefs.isMasterArmed(ctx))
            map.putBoolean("lockActive", HardcoreLockPrefs.isLockActive(ctx))
            promise.resolve(map)
        } catch (e: Exception) {
            promise.reject("PERM", e.message, e)
        }
    }

    @ReactMethod
    fun openAccessibilitySettings(promise: Promise) {
        HardcoreLockEngine.openAccessibilitySettings(ctx)
        promise.resolve(true)
    }

    @ReactMethod
    fun openUsageAccessSettings(promise: Promise) {
        HardcoreLockEngine.openUsageAccessSettings(ctx)
        promise.resolve(true)
    }

    @ReactMethod
    fun openOverlaySettings(promise: Promise) {
        HardcoreLockEngine.openOverlaySettings(ctx)
        promise.resolve(true)
    }

    @ReactMethod
    fun openNotificationSettings(promise: Promise) {
        try {
            val intent = if (Build.VERSION.SDK_INT >= 26) {
                Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).apply {
                    putExtra(Settings.EXTRA_APP_PACKAGE, ctx.packageName)
                }
            } else {
                Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS).apply {
                    data = android.net.Uri.parse("package:${ctx.packageName}")
                }
            }
            intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            ctx.startActivity(intent)
            promise.resolve(true)
        } catch (e: Exception) {
            promise.reject("NOTIF", e.message, e)
        }
    }

    @ReactMethod
    fun syncFromApi(promise: Promise) {
        PosApiClient.enqueue {
            try {
                HardcoreLockApi.syncConfig(ctx)
                val status = HardcoreLockApi.syncStatus(ctx)
                OnTrackScheduler.ensureScheduled(ctx)
                val map = Arguments.createMap()
                map.putBoolean("ok", status != null)
                map.putBoolean("lockActive", HardcoreLockPrefs.isLockActive(ctx))
                map.putBoolean("enabled", HardcoreLockPrefs.isEnabled(ctx))
                promise.resolve(map)
            } catch (e: Exception) {
                promise.reject("SYNC", e.message, e)
            }
        }
    }

    @ReactMethod
    fun startInstantLock(minutes: Int, reason: String?, promise: Promise) {
        PosApiClient.enqueue {
            try {
                val data = HardcoreLockApi.lock(
                    ctx,
                    reason ?: "Instant focus lock",
                    if (minutes > 0) minutes else null,
                    "instant"
                )
                if (data != null) {
                    HardcoreLockPrefs.setMasterArmed(ctx, true)
                    HardcoreLockEngine.presentLockScreen(ctx, null)
                }
                promise.resolve(data != null)
            } catch (e: Exception) {
                promise.reject("LOCK", e.message, e)
            }
        }
    }

    @ReactMethod
    fun unlockWithCode(code: String?, promise: Promise) {
        PosApiClient.enqueue {
            try {
                val data = HardcoreLockApi.unlock(ctx, code, override = false, source = "in_app")
                promise.resolve(data != null)
            } catch (e: Exception) {
                promise.reject("UNLOCK", e.message, e)
            }
        }
    }

    @ReactMethod
    fun apiUnlockOverride(promise: Promise) {
        PosApiClient.enqueue {
            try {
                val data = HardcoreLockApi.unlock(ctx, null, override = true, source = "api_override")
                promise.resolve(data != null)
            } catch (e: Exception) {
                promise.reject("UNLOCK", e.message, e)
            }
        }
    }

    @ReactMethod
    fun updateConfig(json: ReadableMap, promise: Promise) {
        PosApiClient.enqueue {
            try {
                val body = readableMapToJson(json)
                val envelope = HardcoreLockApi.putJson(ctx, "phone-lock/config", body)
                val data = envelope.optJSONObject("data")
                if (data != null) {
                    HardcoreLockPrefs.applyConfig(ctx, data)
                    UsageCapMonitor.cacheCapsFromConfig(ctx, data)
                }
                OnTrackScheduler.ensureScheduled(ctx)
                promise.resolve(true)
            } catch (e: Exception) {
                promise.reject("CONFIG", e.message, e)
            }
        }
    }

    private fun readableMapToJson(map: ReadableMap): JSONObject {
        val json = JSONObject()
        val iterator = map.keySetIterator()
        while (iterator.hasNextKey()) {
            val key = iterator.nextKey()
            when (map.getType(key)) {
                com.facebook.react.bridge.ReadableType.Null -> json.put(key, JSONObject.NULL)
                com.facebook.react.bridge.ReadableType.Boolean -> json.put(key, map.getBoolean(key))
                com.facebook.react.bridge.ReadableType.Number -> json.put(key, map.getDouble(key))
                com.facebook.react.bridge.ReadableType.String -> json.put(key, map.getString(key))
                com.facebook.react.bridge.ReadableType.Map -> {
                    val child = map.getMap(key)
                    if (child != null) json.put(key, readableMapToJson(child))
                }
                com.facebook.react.bridge.ReadableType.Array -> {
                    val arr = map.getArray(key)
                    val out = org.json.JSONArray()
                    if (arr != null) {
                        for (i in 0 until arr.size()) {
                            when (arr.getType(i)) {
                                com.facebook.react.bridge.ReadableType.Null -> out.put(JSONObject.NULL)
                                com.facebook.react.bridge.ReadableType.Boolean -> out.put(arr.getBoolean(i))
                                com.facebook.react.bridge.ReadableType.Number -> out.put(arr.getDouble(i))
                                com.facebook.react.bridge.ReadableType.String -> out.put(arr.getString(i))
                                com.facebook.react.bridge.ReadableType.Map -> {
                                    val child = arr.getMap(i)
                                    if (child != null) out.put(readableMapToJson(child))
                                }
                                else -> {}
                            }
                        }
                    }
                    json.put(key, out)
                }
            }
        }
        return json
    }

    @ReactMethod
    fun getCachedStatus(promise: Promise) {
        val map = Arguments.createMap()
        map.putBoolean("enabled", HardcoreLockPrefs.isEnabled(ctx))
        map.putBoolean("strictMode", HardcoreLockPrefs.isStrict(ctx))
        map.putBoolean("lockActive", HardcoreLockPrefs.isLockActive(ctx))
        map.putString("reason", HardcoreLockPrefs.reason(ctx))
        map.putInt("checklistRemaining", HardcoreLockPrefs.checklistRemaining(ctx))
        val rem = HardcoreLockPrefs.remainingSeconds(ctx)
        if (rem != null) map.putInt("remainingSeconds", rem) else map.putNull("remainingSeconds")
        promise.resolve(map)
    }

    private fun isAccessibilityEnabled(): Boolean {
        val am = ctx.getSystemService(Context.ACCESSIBILITY_SERVICE) as AccessibilityManager
        val enabled = am.getEnabledAccessibilityServiceList(AccessibilityServiceInfo.FEEDBACK_ALL_MASK)
        val expected = ComponentName(ctx, HardcorePhoneLockService::class.java).flattenToString()
        return enabled.any {
            val id = it.resolveInfo?.serviceInfo?.let { si ->
                ComponentName(si.packageName, si.name).flattenToString()
            }
            id == expected || it.id.contains("HardcorePhoneLockService")
        }
    }

    private fun notificationsGranted(): Boolean {
        if (Build.VERSION.SDK_INT < 33) return true
        return ctx.checkSelfPermission(android.Manifest.permission.POST_NOTIFICATIONS) ==
            PackageManager.PERMISSION_GRANTED
    }
}
