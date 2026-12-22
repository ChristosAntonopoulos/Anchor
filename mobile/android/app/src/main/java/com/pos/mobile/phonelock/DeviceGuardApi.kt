package com.pos.mobile.phonelock

import android.content.Context
import com.pos.mobile.PosApiClient
import org.json.JSONObject

object DeviceGuardApi {
    private const val TAG = "DeviceGuardApi"

    fun sync(context: Context): JSONObject? {
        return try {
            val envelope = PosApiClient.getJson(context, "phone-lock/guard")
            val data = envelope.optJSONObject("data") ?: return null
            DeviceGuardPrefs.applyGuard(context, data)
            PrivateDnsHelper.apply(context)
            DeviceOwnerPolicy.apply(context)
            data
        } catch (error: Exception) {
            android.util.Log.w(TAG, "guard sync failed", error)
            null
        }
    }
}
