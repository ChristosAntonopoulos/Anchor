package com.pos.mobile.phonelock

import android.accessibilityservice.AccessibilityService
import android.content.res.Configuration
import android.graphics.Color
import android.graphics.PixelFormat
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.util.TypedValue
import android.view.Gravity
import android.view.View
import android.view.WindowManager
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.TextView
import com.pos.mobile.launcher.DockMark
import com.pos.mobile.launcher.DockMarks
import com.pos.mobile.launcher.LauncherIntents
import com.pos.mobile.launcher.LauncherPalette

/**
 * Compact Accessibility overlay shown on top of API-listed problematic apps.
 * Independent of the Phone Lock master switch. Touches outside the bar pass through.
 */
object ProblematicAppOverlay {
    private const val TAG = "ProblematicAppOverlay"
    private val mainHandler = Handler(Looper.getMainLooper())

    @Volatile
    private var overlayView: View? = null

    @Volatile
    private var lastOrientation = Configuration.ORIENTATION_UNDEFINED

    fun sync(service: AccessibilityService, packageName: String?) {
        if (Looper.myLooper() == Looper.getMainLooper()) {
            syncOnMain(service, packageName)
        } else {
            mainHandler.post { syncOnMain(service, packageName) }
        }
    }

    fun hide(service: AccessibilityService) {
        if (Looper.myLooper() == Looper.getMainLooper()) {
            hideOnMain(service)
        } else {
            mainHandler.post { hideOnMain(service) }
        }
    }

    private fun syncOnMain(service: AccessibilityService, packageName: String?) {
        if (ProblematicAppMatcher.isTransientSystemPackage(packageName)) {
            return
        }
        if (DeviceGuardPrefs.isProblematicApp(service, packageName)) {
            showOnMain(service)
        } else {
            hideOnMain(service)
        }
    }

    private fun showOnMain(service: AccessibilityService) {
        val orientation = service.resources.configuration.orientation
        if (overlayView != null && lastOrientation == orientation) {
            return
        }
        hideOnMain(service)
        val wm = service.getSystemService(AccessibilityService.WINDOW_SERVICE) as? WindowManager ?: return
        val view = buildBar(service)
        val params = WindowManager.LayoutParams(
            WindowManager.LayoutParams.MATCH_PARENT,
            WindowManager.LayoutParams.WRAP_CONTENT,
            overlayType(),
            WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE
                or WindowManager.LayoutParams.FLAG_NOT_TOUCH_MODAL
                or WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN,
            PixelFormat.TRANSLUCENT,
        ).apply {
            gravity = Gravity.BOTTOM or Gravity.CENTER_HORIZONTAL
            y = dp(service, 18)
        }
        try {
            wm.addView(view, params)
            overlayView = view
            lastOrientation = orientation
        } catch (error: Exception) {
            android.util.Log.w(TAG, "Could not show problematic-app overlay", error)
            overlayView = null
        }
    }

    private fun hideOnMain(service: AccessibilityService) {
        val view = overlayView ?: return
        overlayView = null
        lastOrientation = Configuration.ORIENTATION_UNDEFINED
        val wm = service.getSystemService(AccessibilityService.WINDOW_SERVICE) as? WindowManager ?: return
        try {
            wm.removeView(view)
        } catch (error: Exception) {
            android.util.Log.w(TAG, "Could not hide problematic-app overlay", error)
        }
    }

    private fun overlayType(): Int {
        return if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.LOLLIPOP_MR1) {
            WindowManager.LayoutParams.TYPE_ACCESSIBILITY_OVERLAY
        } else {
            @Suppress("DEPRECATION")
            WindowManager.LayoutParams.TYPE_PHONE
        }
    }

    private fun buildBar(service: AccessibilityService): View {
        val landscape = service.resources.configuration.orientation == Configuration.ORIENTATION_LANDSCAPE
        val pad = dp(service, if (landscape) 10 else 12)
        val bar = LinearLayout(service).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER
            setPadding(pad, dp(service, 8), pad, dp(service, 8))
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#E60B1220"))
                cornerRadius = dp(service, 18).toFloat()
                setStroke(dp(service, 1), Color.parseColor("#334155"))
            }
        }
        bar.addView(choice(service, DockMark.RESCUE, "Rescue", LauncherPalette.rescue, true) {
            LauncherIntents.openUrgeRescue(service, "overlay")
        }, cellParams(service))
        bar.addView(choice(service, DockMark.MOTIVATION, "Motivation", Color.parseColor("#34D399"), false) {
            LauncherIntents.openMotivation(service)
        }, cellParams(service))
        bar.addView(choice(service, DockMark.RANDOM, "Random", Color.parseColor("#5EEAD4"), false) {
            LauncherIntents.openMotivationRandom(service)
        }, cellParams(service))

        val wrap = LinearLayout(service).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            setPadding(dp(service, if (landscape) 48 else 16), 0, dp(service, if (landscape) 48 else 16), 0)
            addView(
                bar,
                LinearLayout.LayoutParams(
                    LinearLayout.LayoutParams.MATCH_PARENT,
                    LinearLayout.LayoutParams.WRAP_CONTENT,
                ),
            )
        }
        return wrap
    }

    private fun cellParams(service: AccessibilityService): LinearLayout.LayoutParams {
        return LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f).apply {
            marginStart = dp(service, 4)
            marginEnd = dp(service, 4)
        }
    }

    private fun choice(
        service: AccessibilityService,
        mark: DockMark,
        label: String,
        color: Int,
        prominent: Boolean,
        onClick: () -> Unit,
    ): LinearLayout {
        val minH = dp(service, 56)
        return LinearLayout(service).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER
            isClickable = true
            isFocusable = true
            minimumHeight = minH
            contentDescription = "Open $label"
            setPadding(dp(service, 6), dp(service, 8), dp(service, 6), dp(service, 8))
            background = GradientDrawable().apply {
                setColor(if (prominent) Color.parseColor("#C62828") else Color.parseColor("#1C2738"))
                cornerRadius = dp(service, 12).toFloat()
            }
            setOnClickListener { onClick() }
            val size = dp(service, 22)
            addView(
                ImageView(service).apply {
                    setImageDrawable(DockMarks.drawable(mark, if (prominent) Color.WHITE else color, 2.2f))
                    layoutParams = LinearLayout.LayoutParams(size, size)
                    importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
                },
            )
            addView(
                TextView(service).apply {
                    text = label
                    setTextColor(Color.WHITE)
                    setTextSize(TypedValue.COMPLEX_UNIT_SP, 11f)
                    typeface = if (prominent) Typeface.DEFAULT_BOLD else Typeface.DEFAULT
                    gravity = Gravity.CENTER
                    maxLines = 1
                    setPadding(0, dp(service, 3), 0, 0)
                },
            )
        }
    }

    private fun dp(service: AccessibilityService, value: Int): Int {
        return TypedValue.applyDimension(
            TypedValue.COMPLEX_UNIT_DIP,
            value.toFloat(),
            service.resources.displayMetrics,
        ).toInt()
    }
}
