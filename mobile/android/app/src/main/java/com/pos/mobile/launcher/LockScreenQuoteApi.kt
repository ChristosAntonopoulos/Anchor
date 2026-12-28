package com.pos.mobile.launcher

import android.content.Context
import com.pos.mobile.PosApiClient

/**
 * Pulls the lock-screen quote catalog into local cache. Lock UI never waits on the network.
 */
object LockScreenQuoteApi {
    private const val TAG = "LockScreenQuoteApi"
    private const val STALE_MS = 6 * 60 * 60_000L

    fun enqueueSync(context: Context, force: Boolean = false) {
        val app = context.applicationContext
        PosApiClient.enqueue {
            sync(app, force)
        }
    }

    fun sync(context: Context, force: Boolean = false) {
        val app = context.applicationContext
        if (!force && LockScreenQuoteStore.hasSyncedCatalog(app)) {
            val age = System.currentTimeMillis() - LockScreenQuoteStore.syncedAt(app)
            if (age in 0 until STALE_MS) return
        }
        try {
            val json = PosApiClient.getJson(app, "lock-screen/quotes")
            val snapshot = LockScreenQuoteLogic.parseCatalog(json.toString())
            if (snapshot != null) {
                LockScreenQuoteStore.writeCatalog(app, snapshot)
                android.util.Log.d(TAG, "Cached ${snapshot.quotes.size} lock quotes")
            }
        } catch (error: Exception) {
            android.util.Log.w(TAG, "Quote sync failed; lock face keeps cache/fallback", error)
        }
    }
}
