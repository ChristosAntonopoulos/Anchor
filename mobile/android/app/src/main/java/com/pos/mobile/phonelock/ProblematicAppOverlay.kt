package com.pos.mobile.phonelock

import android.accessibilityservice.AccessibilityService
import android.content.Context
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
import android.view.MotionEvent
import android.view.View
import android.view.ViewConfiguration
import android.view.WindowInsets
import android.view.WindowManager
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.TextView
import com.pos.mobile.launcher.DockMark
import com.pos.mobile.launcher.DockMarks
import com.pos.mobile.launcher.LauncherIntents
import com.pos.mobile.launcher.LauncherPalette
import kotlin.math.hypot

/**
 * Compact Accessibility overlay shown on top of API-listed problematic apps.
 * Independent of the Phone Lock master switch. Touches outside the stack pass through.
 * Docks as a vertical stack on the left edge by default so app bottom bars stay usable.
 */
object ProblematicAppOverlay {
    private const val TAG = "ProblematicAppOverlay"
    private const val PREFS = "anchor_problematic_overlay"
    private const val KEY_SIDE = "side"
    private const val KEY_Y = "y"
    private const val UNSAVED_Y = Int.MIN_VALUE
    private val mainHandler = Handler(Looper.getMainLooper())

    @Volatile
    private var overlayView: View? = null

    @Volatile
    private var overlayParams: WindowManager.LayoutParams? = null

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
        val view = buildStack(service)
        val params = WindowManager.LayoutParams(
            WindowManager.LayoutParams.WRAP_CONTENT,
            WindowManager.LayoutParams.WRAP_CONTENT,
            overlayType(),
            WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE
                or WindowManager.LayoutParams.FLAG_NOT_TOUCH_MODAL
                or WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN,
            PixelFormat.TRANSLUCENT,
        ).apply {
            gravity = Gravity.TOP or Gravity.LEFT
            x = 0
            y = 0
        }
        try {
            view.alpha = 0f
            wm.addView(view, params)
            overlayView = view
            overlayParams = params
            lastOrientation = orientation
            view.post { applyPlacement(service, persist = false) }
        } catch (error: Exception) {
            android.util.Log.w(TAG, "Could not show problematic-app overlay", error)
            overlayView = null
            overlayParams = null
        }
    }

    private fun hideOnMain(service: AccessibilityService) {
        val view = overlayView ?: return
        overlayView = null
        overlayParams = null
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

    private fun buildStack(service: AccessibilityService): View {
        val landscape = service.resources.configuration.orientation == Configuration.ORIENTATION_LANDSCAPE
        val pad = dp(service, if (landscape) 6 else 8)
        val stack = DragStack(
            service,
            onDragBy = { dx, dy -> moveBy(service, dx, dy) },
            onDragEnd = { snapAndPersist(service) },
        ).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            setPadding(pad, pad, pad, pad)
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#E60B1220"))
                cornerRadius = dp(service, 18).toFloat()
                setStroke(dp(service, 1), Color.parseColor("#334155"))
            }
            contentDescription = "Rescue, Motivation, and Random. Drag to move or switch sides."
        }
        stack.addView(choice(service, DockMark.RESCUE, "Rescue", LauncherPalette.rescue, true, landscape) {
            LauncherIntents.openUrgeRescue(service, "overlay")
        }, cellParams(service))
        stack.addView(choice(service, DockMark.MOTIVATION, "Motivation", Color.parseColor("#34D399"), false, landscape) {
            LauncherIntents.openMotivation(service)
        }, cellParams(service))
        stack.addView(choice(service, DockMark.RANDOM, "Random", Color.parseColor("#5EEAD4"), false, landscape) {
            LauncherIntents.openMotivationRandom(service)
        }, cellParams(service))
        return stack
    }

    private fun cellParams(service: AccessibilityService): LinearLayout.LayoutParams {
        return LinearLayout.LayoutParams(
            dp(service, 80),
            LinearLayout.LayoutParams.WRAP_CONTENT,
        ).apply {
            topMargin = dp(service, 4)
            bottomMargin = dp(service, 4)
        }
    }

    private fun choice(
        service: AccessibilityService,
        mark: DockMark,
        label: String,
        color: Int,
        prominent: Boolean,
        landscape: Boolean,
        onClick: () -> Unit,
    ): LinearLayout {
        val minH = dp(service, if (landscape) 48 else 56)
        return LinearLayout(service).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER
            isClickable = true
            isFocusable = true
            minimumHeight = minH
            contentDescription = "Open $label"
            setPadding(dp(service, 4), dp(service, 6), dp(service, 4), dp(service, 6))
            background = GradientDrawable().apply {
                setColor(if (prominent) Color.parseColor("#C62828") else Color.parseColor("#1C2738"))
                cornerRadius = dp(service, 12).toFloat()
            }
            setOnClickListener { onClick() }
            val size = dp(service, if (landscape) 20 else 22)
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

    private fun moveBy(service: AccessibilityService, dx: Int, dy: Int) {
        val view = overlayView ?: return
        val params = overlayParams ?: return
        val wm = service.getSystemService(AccessibilityService.WINDOW_SERVICE) as? WindowManager ?: return
        val metrics = screenMetrics(service)
        val insets = systemInsets(service, view)
        val gap = dp(service, 8)
        val reserved = reservedBottom(service)
        params.x = ProblematicAppOverlayPlacement.clampX(
            params.x + dx,
            metrics.width,
            view.width.coerceAtLeast(view.measuredWidth),
            insets.left,
            insets.right,
            gap,
        )
        params.y = ProblematicAppOverlayPlacement.clampY(
            params.y + dy,
            metrics.height,
            view.height.coerceAtLeast(view.measuredHeight),
            insets.top,
            insets.bottom,
            reserved,
            gap,
        )
        try {
            wm.updateViewLayout(view, params)
        } catch (error: Exception) {
            android.util.Log.w(TAG, "Could not drag overlay", error)
        }
    }

    private fun snapAndPersist(service: AccessibilityService) {
        applyPlacement(service, persist = true, snapFromCurrentX = true)
    }

    private fun applyPlacement(
        service: AccessibilityService,
        persist: Boolean,
        snapFromCurrentX: Boolean = false,
    ) {
        val view = overlayView ?: return
        val params = overlayParams ?: return
        val wm = service.getSystemService(AccessibilityService.WINDOW_SERVICE) as? WindowManager ?: return
        val metrics = screenMetrics(service)
        val insets = systemInsets(service, view)
        val gap = dp(service, 8)
        val reserved = reservedBottom(service)
        val overlayW = view.width.coerceAtLeast(view.measuredWidth)
        val overlayH = view.height.coerceAtLeast(view.measuredHeight)
        if (overlayW <= 0 || overlayH <= 0) {
            view.post { applyPlacement(service, persist, snapFromCurrentX) }
            return
        }
        val savedSide = loadSide(service)
        val savedY = loadY(service)
        val side = if (snapFromCurrentX) {
            ProblematicAppOverlayPlacement.snapSide(params.x + overlayW / 2, metrics.width)
        } else {
            savedSide
        }
        val y = when {
            snapFromCurrentX -> params.y
            savedY != UNSAVED_Y -> savedY
            else -> ProblematicAppOverlayPlacement.defaultY(
                metrics.height, overlayH, insets.top, insets.bottom, reserved, gap,
            )
        }
        params.x = ProblematicAppOverlayPlacement.xForSide(
            side, metrics.width, overlayW, insets.left, insets.right, gap,
        )
        params.y = ProblematicAppOverlayPlacement.clampY(
            y, metrics.height, overlayH, insets.top, insets.bottom, reserved, gap,
        )
        try {
            wm.updateViewLayout(view, params)
            view.alpha = 1f
        } catch (error: Exception) {
            android.util.Log.w(TAG, "Could not place overlay", error)
            view.alpha = 1f
            return
        }
        if (persist) {
            savePlacement(service, side, params.y)
        }
    }

    private fun reservedBottom(service: AccessibilityService): Int {
        val landscape = service.resources.configuration.orientation == Configuration.ORIENTATION_LANDSCAPE
        return dp(service, if (landscape) 56 else 80)
    }

    private fun screenMetrics(service: AccessibilityService): ScreenSize {
        val wm = service.getSystemService(AccessibilityService.WINDOW_SERVICE) as WindowManager
        return if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            val bounds = wm.currentWindowMetrics.bounds
            ScreenSize(bounds.width(), bounds.height())
        } else {
            val metrics = service.resources.displayMetrics
            ScreenSize(metrics.widthPixels, metrics.heightPixels)
        }
    }

    private fun systemInsets(service: AccessibilityService, view: View): EdgeInsets {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            val wm = service.getSystemService(AccessibilityService.WINDOW_SERVICE) as WindowManager
            val types = WindowInsets.Type.systemBars() or WindowInsets.Type.displayCutout()
            val insets = wm.currentWindowMetrics.windowInsets.getInsetsIgnoringVisibility(types)
            return EdgeInsets(insets.left, insets.top, insets.right, insets.bottom)
        }
        val applied = view.rootWindowInsets
        if (applied != null) {
            @Suppress("DEPRECATION")
            return EdgeInsets(
                applied.systemWindowInsetLeft,
                applied.systemWindowInsetTop,
                applied.systemWindowInsetRight,
                applied.systemWindowInsetBottom,
            )
        }
        return EdgeInsets(0, statusBarHeight(service), 0, navigationBarHeight(service))
    }

    private fun statusBarHeight(service: AccessibilityService): Int {
        val id = service.resources.getIdentifier("status_bar_height", "dimen", "android")
        return if (id > 0) service.resources.getDimensionPixelSize(id) else dp(service, 24)
    }

    private fun navigationBarHeight(service: AccessibilityService): Int {
        val id = service.resources.getIdentifier("navigation_bar_height", "dimen", "android")
        return if (id > 0) service.resources.getDimensionPixelSize(id) else dp(service, 48)
    }

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences(PREFS, Context.MODE_PRIVATE)

    private fun loadSide(context: Context): OverlaySide {
        return ProblematicAppOverlayPlacement.parseSide(prefs(context).getString(KEY_SIDE, null))
    }

    private fun loadY(context: Context): Int {
        val store = prefs(context)
        return if (store.contains(KEY_Y)) store.getInt(KEY_Y, UNSAVED_Y) else UNSAVED_Y
    }

    private fun savePlacement(context: Context, side: OverlaySide, y: Int) {
        prefs(context).edit()
            .putString(KEY_SIDE, ProblematicAppOverlayPlacement.persistValue(side))
            .putInt(KEY_Y, y)
            .apply()
    }

    private fun dp(service: AccessibilityService, value: Int): Int {
        return TypedValue.applyDimension(
            TypedValue.COMPLEX_UNIT_DIP,
            value.toFloat(),
            service.resources.displayMetrics,
        ).toInt()
    }

    private data class ScreenSize(val width: Int, val height: Int)
    private data class EdgeInsets(val left: Int, val top: Int, val right: Int, val bottom: Int)

    private class DragStack(
        context: Context,
        private val onDragBy: (dx: Int, dy: Int) -> Unit,
        private val onDragEnd: () -> Unit,
    ) : LinearLayout(context) {
        private val slop = ViewConfiguration.get(context).scaledTouchSlop
        private var downRawX = 0f
        private var downRawY = 0f
        private var lastRawX = 0f
        private var lastRawY = 0f
        private var dragging = false

        override fun onInterceptTouchEvent(ev: MotionEvent): Boolean {
            when (ev.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    downRawX = ev.rawX
                    downRawY = ev.rawY
                    lastRawX = ev.rawX
                    lastRawY = ev.rawY
                    dragging = false
                }
                MotionEvent.ACTION_MOVE -> {
                    if (!dragging) {
                        val dist = hypot((ev.rawX - downRawX).toDouble(), (ev.rawY - downRawY).toDouble())
                        if (dist > slop) dragging = true
                    }
                    return dragging
                }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> return dragging
            }
            return false
        }

        override fun onTouchEvent(ev: MotionEvent): Boolean {
            when (ev.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    downRawX = ev.rawX
                    downRawY = ev.rawY
                    lastRawX = ev.rawX
                    lastRawY = ev.rawY
                    dragging = false
                    return true
                }
                MotionEvent.ACTION_MOVE -> {
                    if (!dragging) {
                        val dist = hypot((ev.rawX - downRawX).toDouble(), (ev.rawY - downRawY).toDouble())
                        if (dist > slop) dragging = true
                    }
                    if (dragging) {
                        onDragBy((ev.rawX - lastRawX).toInt(), (ev.rawY - lastRawY).toInt())
                        lastRawX = ev.rawX
                        lastRawY = ev.rawY
                    }
                    return true
                }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                    if (dragging) onDragEnd()
                    dragging = false
                    return true
                }
            }
            return super.onTouchEvent(ev)
        }
    }
}
