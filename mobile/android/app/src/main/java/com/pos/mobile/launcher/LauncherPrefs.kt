package com.pos.mobile.launcher

import android.content.Context

/**
 * Launcher start page preference (Home vs Developer).
 * Default: Home. Persisted separately from widget layout JSON.
 */
object LauncherPrefs {
    private const val PREFS = "pos_launcher"
    private const val KEY_START_PAGE = "startPage"
    const val PAGE_HOME = "home"
    const val PAGE_DEVELOPER = "developer"

    fun startPage(context: Context): String {
        val raw = prefs(context).getString(KEY_START_PAGE, PAGE_HOME) ?: PAGE_HOME
        return if (raw == PAGE_DEVELOPER) PAGE_DEVELOPER else PAGE_HOME
    }

    fun startOnDeveloper(context: Context): Boolean = startPage(context) == PAGE_DEVELOPER

    fun setStartPage(context: Context, page: String) {
        val normalized = if (page == PAGE_DEVELOPER) PAGE_DEVELOPER else PAGE_HOME
        prefs(context).edit().putString(KEY_START_PAGE, normalized).apply()
    }

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
}
