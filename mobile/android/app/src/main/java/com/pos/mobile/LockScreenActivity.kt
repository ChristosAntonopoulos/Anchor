package com.pos.mobile

import android.app.ActivityManager
import android.app.KeyguardManager
import android.content.Context
import android.content.Intent
import android.content.res.Configuration
import android.graphics.Color
import android.graphics.Rect
import android.graphics.Typeface
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.util.TypedValue
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.view.ViewConfiguration
import android.view.WindowManager
import android.widget.FrameLayout
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.TextClock
import android.widget.TextView
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowCompat
import com.pos.mobile.launcher.DockMark
import com.pos.mobile.launcher.InstalledApps
import com.pos.mobile.launcher.LauncherPalette
import com.pos.mobile.launcher.LockScreenCallLogic
import com.pos.mobile.launcher.LockScreenContent
import com.pos.mobile.launcher.LockScreenQuoteApi
import com.pos.mobile.launcher.LockScreenQuoteLogic
import com.pos.mobile.launcher.LockScreenQuoteStore
import com.pos.mobile.launcher.NextActionResolver
import java.lang.ref.WeakReference
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import kotlin.math.abs

/**
 * Minimal lock face shown over the keyguard.
 * Armed on screen-off so wake paints Anchor immediately (no system lock / icon flash).
 * Finishes on unlock so Answer / swipe / Recents keep working.
 */
class LockScreenActivity : AppCompatActivity() {
    private lateinit var root: LinearLayout
    private lateinit var dateView: TextView
    private lateinit var clockView: TextClock
    private lateinit var cueEyebrow: TextView
    private lateinit var cueTitle: TextView
    private lateinit var cueDetail: TextView
    private lateinit var statusLine: TextView
    private lateinit var quoteBlock: LinearLayout
    private lateinit var quoteView: TextView
    private lateinit var quoteAuthorView: TextView
    private val timeoutHandler = Handler(Looper.getMainLooper())
    private val inactivityTimeout = Runnable { onInactivityTimeout() }
    private var dimmedForIdle = false
    private lateinit var mediaPanel: LinearLayout
    private lateinit var mediaLine: TextView
    private lateinit var mediaPlay: TextView
    private lateinit var callPanel: LinearLayout
    private lateinit var callEyebrow: TextView
    private lateinit var callLine: TextView
    private lateinit var callAnswer: TextView
    private lateinit var callDecline: TextView
    private lateinit var actionsRow: LinearLayout
    private lateinit var grokMark: ImageView
    private lateinit var grokLabel: TextView
    private lateinit var notifMark: ImageView
    private lateinit var notifBadge: TextView
    private var stopMediaObserve: (() -> Unit)? = null
    private var stopCallObserve: (() -> Unit)? = null
    private var stopNotifObserve: (() -> Unit)? = null
    private var activeCall: CallLockSnapshot? = null
    private var notifSnap: LockNotifSnapshot? = null
    private var edgeTrack = false
    private var edgeConsumed = false
    private var edgeStartX = 0f
    private var edgeStartY = 0f
    private val touchSlop by lazy { ViewConfiguration.get(this).scaledTouchSlop }

    override fun onCreate(savedInstanceState: Bundle?) {
        // Lock flags before first frame so the window is eligible over keyguard immediately.
        applyLockWindowBeforeContent()
        super.onCreate(savedInstanceState)
        overridePendingTransition(0, 0)
        showing = WeakReference(this)
        paintTaskDescription()

        root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(LauncherPalette.charcoal)
            setPadding(
                LauncherPalette.dp(this, 28),
                LauncherPalette.dp(this, 72),
                LauncherPalette.dp(this, 28),
                LauncherPalette.dp(this, 40),
            )
        }
        setContentView(root)
        bindSystemGestureExclusion()
        WindowCompat.getInsetsController(window, root).apply {
            isAppearanceLightStatusBars = false
            isAppearanceLightNavigationBars = false
        }

        dateView = LauncherPalette.text(root, 11f, LauncherPalette.faint, true).apply {
            letterSpacing = 0.2f
        }
        clockView = TextClock(this).apply {
            format12Hour = "h · mm"
            format24Hour = "HH · mm"
            setTextColor(LauncherPalette.text)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 56f)
            typeface = Typeface.create("sans-serif-thin", Typeface.NORMAL)
            letterSpacing = 0.08f
            includeFontPadding = false
            importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_YES
            contentDescription = "Clock"
        }
        val rule = View(this).apply { setBackgroundColor(LauncherPalette.hairline) }

        cueEyebrow = LauncherPalette.eyebrow(root, "NOW")
        cueTitle = LauncherPalette.text(root, 20f, LauncherPalette.text, true).apply {
            setLineSpacing(0f, 1.15f)
        }
        cueDetail = LauncherPalette.text(root, 14f, LauncherPalette.muted).apply {
            setLineSpacing(0f, 1.2f)
            setPadding(0, LauncherPalette.dp(root, 6), 0, 0)
        }
        statusLine = LauncherPalette.text(root, 12f, LauncherPalette.faint).apply {
            setPadding(0, LauncherPalette.dp(root, 18), 0, 0)
            letterSpacing = 0.02f
        }
        quoteBlock = buildQuoteBlock(root)
        mediaPanel = buildMediaPanel(root)
        callPanel = buildCallPanel(root)
        actionsRow = buildActionsRow(root)
        val hint = LauncherPalette.text(root, 12f, LauncherPalette.faint).apply {
            text = "Unlock to continue"
            gravity = Gravity.CENTER_HORIZONTAL
        }

        root.addView(dateView)
        root.addView(clockView, LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.WRAP_CONTENT,
            LinearLayout.LayoutParams.WRAP_CONTENT,
        ).apply { topMargin = LauncherPalette.dp(root, 8) })
        root.addView(rule, LinearLayout.LayoutParams(LauncherPalette.dp(root, 40), 1).apply {
            topMargin = LauncherPalette.dp(root, 22)
            bottomMargin = LauncherPalette.dp(root, 20)
        })
        root.addView(quoteBlock, LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MATCH_PARENT,
            LinearLayout.LayoutParams.WRAP_CONTENT,
        ).apply { bottomMargin = LauncherPalette.dp(root, 18) })
        root.addView(cueEyebrow)
        root.addView(cueTitle, LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MATCH_PARENT,
            LinearLayout.LayoutParams.WRAP_CONTENT,
        ).apply { topMargin = LauncherPalette.dp(root, 8) })
        root.addView(cueDetail)
        root.addView(statusLine)
        root.addView(View(this), LinearLayout.LayoutParams(0, 0, 1f))
        root.addView(callPanel, LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MATCH_PARENT,
            LinearLayout.LayoutParams.WRAP_CONTENT,
        ).apply { bottomMargin = LauncherPalette.dp(root, 18) })
        root.addView(mediaPanel, LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MATCH_PARENT,
            LinearLayout.LayoutParams.WRAP_CONTENT,
        ).apply { bottomMargin = LauncherPalette.dp(root, 18) })
        root.addView(actionsRow, LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MATCH_PARENT,
            LinearLayout.LayoutParams.WRAP_CONTENT,
        ).apply { bottomMargin = LauncherPalette.dp(root, 16) })
        root.addView(hint)

        root.isClickable = true
        root.isFocusable = true
        root.setOnClickListener { requestUnlock() }

        bindCopy()
        bindQuote()
        bindGrokCell()
        applyOrientationLayout()
        LockScreenQuoteApi.enqueueSync(this)
        // While arming on SCREEN_OFF, skip observers — onResume starts them when interactive.
        if (!isScreenOffLikely()) {
            startCallObserve()
            startMediaObserve()
            startNotifObserve()
        }
        // Only bail if we clearly woke into an unlocked phone (not while arming for lock).
        if (!isKeyguardLocked() && !isScreenOffLikely()) {
            finish()
        }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        setIntent(intent)
        overridePendingTransition(0, 0)
        bindCopy()
        bindQuote()
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        applyOrientationLayout()
    }

    private fun applyOrientationLayout() {
        if (!::root.isInitialized || !::clockView.isInitialized) return
        val landscape = resources.configuration.orientation == Configuration.ORIENTATION_LANDSCAPE
        root.setPadding(
            LauncherPalette.dp(root, if (landscape) 20 else 28),
            LauncherPalette.dp(root, if (landscape) 16 else 72),
            LauncherPalette.dp(root, if (landscape) 20 else 28),
            LauncherPalette.dp(root, if (landscape) 16 else 40),
        )
        clockView.setTextSize(TypedValue.COMPLEX_UNIT_SP, if (landscape) 36f else 56f)
        if (::quoteView.isInitialized) {
            quoteView.setTextSize(TypedValue.COMPLEX_UNIT_SP, if (landscape) 14f else 17f)
            quoteView.maxLines = if (landscape) 2 else 4
            quoteAuthorView.setTextSize(TypedValue.COMPLEX_UNIT_SP, if (landscape) 11f else 13f)
        }
        if (::cueTitle.isInitialized) {
            cueTitle.maxLines = if (landscape) 1 else 3
        }
        if (::actionsRow.isInitialized) {
            val min = LauncherPalette.dp(root, if (landscape) 56 else 48)
            for (i in 0 until actionsRow.childCount) {
                actionsRow.getChildAt(i).minimumHeight = min
            }
        }
    }

    override fun onResume() {
        super.onResume()
        showing = WeakReference(this)
        overridePendingTransition(0, 0)
        // Never KEEP_SCREEN_ON — that made the lock face hold the panel awake ("always open").
        @Suppress("DEPRECATION")
        window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        bindCopy()
        bindQuote()
        bindGrokCell()
        restoreBrightness()
        // Observers only while the face is interactive; paused in onStop for Doze.
        if (!isScreenOffLikely()) {
            startCallObserve()
            startMediaObserve()
            startNotifObserve()
            scheduleInactivityTimeout()
        }
        if (!isKeyguardLocked() && !isScreenOffLikely()) {
            finish()
        }
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        // If unlock raced past USER_PRESENT, drop the overlay as soon as we regain focus unlocked.
        if (hasFocus && !isKeyguardLocked() && !isScreenOffLikely()) {
            finish()
        }
    }

    override fun dispatchTouchEvent(event: MotionEvent): Boolean {
        // Swipe-up on the stock keyguard peeks the old lock UI under us — eat those climbs.
        when (event.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                resetInactivityTimer()
                edgeTrack = true
                edgeConsumed = false
                edgeStartX = event.x
                edgeStartY = event.y
            }
            MotionEvent.ACTION_MOVE -> {
                if (edgeTrack && isUpwardSwipe(event.x, event.y)) {
                    edgeConsumed = true
                    return true
                }
            }
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                val consumed = edgeConsumed || (edgeTrack && isUpwardSwipe(event.x, event.y))
                edgeTrack = false
                edgeConsumed = false
                if (consumed) {
                    return true
                }
            }
        }
        return super.dispatchTouchEvent(event)
    }

    override fun onStop() {
        // Stay armed (do not finish) so the next wake already has Anchor over keyguard,
        // but drop observers / media callbacks so we do not tick while the panel is off.
        stopCallObserve()
        stopMediaObserve()
        stopNotifObserve()
        clearInactivityTimeout()
        restoreBrightness()
        @Suppress("DEPRECATION")
        window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        super.onStop()
    }

    override fun finish() {
        stopCallObserve()
        stopMediaObserve()
        stopNotifObserve()
        clearInactivityTimeout()
        super.finish()
        overridePendingTransition(0, 0)
    }

    override fun onDestroy() {
        stopCallObserve()
        stopMediaObserve()
        stopNotifObserve()
        clearInactivityTimeout()
        if (showing?.get() === this) {
            showing = null
        }
        super.onDestroy()
    }

    private fun buildQuoteBlock(host: View): LinearLayout {
        quoteView = TextView(this).apply {
            setTextColor(LauncherPalette.text)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 17f)
            typeface = Typeface.create("serif", Typeface.ITALIC)
            setLineSpacing(0f, 1.22f)
            includeFontPadding = false
            maxLines = 4
            ellipsize = android.text.TextUtils.TruncateAt.END
            importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_YES
        }
        quoteAuthorView = TextView(this).apply {
            setTextColor(LauncherPalette.muted)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 13f)
            typeface = Typeface.create("serif", Typeface.ITALIC)
            includeFontPadding = false
            maxLines = 1
            ellipsize = android.text.TextUtils.TruncateAt.END
            setPadding(0, LauncherPalette.dp(host, 8), 0, 0)
        }
        return LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            addView(quoteView, LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT,
            ))
            addView(quoteAuthorView, LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT,
            ))
        }
    }

    private fun bindQuote() {
        if (!::quoteView.isInitialized) return
        val quote = LockScreenQuoteStore.current(this)
        quoteView.text = LockScreenQuoteLogic.formatQuote(quote.text)
        quoteAuthorView.text = LockScreenQuoteLogic.formatAuthor(quote.author)
        quoteView.contentDescription = "${quote.text} ${quote.author}"
        applyQuoteDensity()
    }

    private fun applyQuoteDensity() {
        if (!::quoteView.isInitialized) return
        val landscape = resources.configuration.orientation == Configuration.ORIENTATION_LANDSCAPE
        val crowded = (::callPanel.isInitialized && callPanel.visibility == View.VISIBLE) ||
            (::mediaPanel.isInitialized && mediaPanel.visibility == View.VISIBLE)
        quoteView.maxLines = when {
            landscape && crowded -> 1
            landscape || crowded -> 2
            else -> 4
        }
        if (::cueDetail.isInitialized && landscape) {
            cueDetail.maxLines = 1
        }
    }

    private fun scheduleInactivityTimeout() {
        timeoutHandler.removeCallbacks(inactivityTimeout)
        if (isScreenOffLikely() || isFinishing) return
        timeoutHandler.postDelayed(inactivityTimeout, LockScreenQuoteStore.timeoutMs(this))
    }

    private fun resetInactivityTimer() {
        restoreBrightness()
        scheduleInactivityTimeout()
    }

    private fun clearInactivityTimeout() {
        timeoutHandler.removeCallbacks(inactivityTimeout)
    }

    /**
     * After idle timeout: dim and drop any keep-awake flag so the system can sleep.
     * Stay armed; SCREEN_OFF / onStop cleans observers. Touch restores brightness.
     */
    private fun onInactivityTimeout() {
        if (isFinishing || isDestroyed || isScreenOffLikely()) return
        dimmedForIdle = true
        val params = window.attributes
        params.screenBrightness = 0.04f
        window.attributes = params
        @Suppress("DEPRECATION")
        window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
    }

    private fun restoreBrightness() {
        if (!dimmedForIdle) return
        dimmedForIdle = false
        val params = window.attributes
        params.screenBrightness = WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_NONE
        window.attributes = params
    }

    /** Bottom row: Urge Rescue + Motivation + Random + Grok + mute (lock-allowlist paths). */
    private fun buildActionsRow(host: View): LinearLayout {
        val urgeCol = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            isClickable = true
            isFocusable = true
            minimumHeight = LauncherPalette.dp(host, 48)
            contentDescription = "Open Urge Rescue"
            setOnClickListener { openUrgeRescueFromLock() }
        }
        urgeCol.addView(LauncherPalette.mark(host, DockMark.RESCUE, 28, LauncherPalette.rescue))
        urgeCol.addView(
            LauncherPalette.text(host, 11f, LauncherPalette.rescue, true).apply {
                text = "Rescue"
                gravity = Gravity.CENTER
                maxLines = 1
            },
            LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.WRAP_CONTENT,
                LinearLayout.LayoutParams.WRAP_CONTENT,
            ).apply { topMargin = LauncherPalette.dp(host, 4) },
        )

        val motivationCol = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            isClickable = true
            isFocusable = true
            minimumHeight = LauncherPalette.dp(host, 48)
            contentDescription = "Open Motivation"
            setOnClickListener { openMotivationFromLock() }
        }
        motivationCol.addView(LauncherPalette.mark(host, DockMark.MOTIVATION, 28, LauncherPalette.accent))
        motivationCol.addView(
            LauncherPalette.text(host, 11f, LauncherPalette.muted).apply {
                text = "Motivation"
                gravity = Gravity.CENTER
                maxLines = 1
            },
            LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.WRAP_CONTENT,
                LinearLayout.LayoutParams.WRAP_CONTENT,
            ).apply { topMargin = LauncherPalette.dp(host, 4) },
        )

        val randomCol = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            isClickable = true
            isFocusable = true
            minimumHeight = LauncherPalette.dp(host, 48)
            contentDescription = "Open random Motivation clip"
            setOnClickListener { openMotivationRandomFromLock() }
        }
        randomCol.addView(LauncherPalette.mark(host, DockMark.RANDOM, 28, LauncherPalette.accent))
        randomCol.addView(
            LauncherPalette.text(host, 11f, LauncherPalette.muted).apply {
                text = "Random"
                gravity = Gravity.CENTER
                maxLines = 1
            },
            LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.WRAP_CONTENT,
                LinearLayout.LayoutParams.WRAP_CONTENT,
            ).apply { topMargin = LauncherPalette.dp(host, 4) },
        )

        val grokCol = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            isClickable = true
            isFocusable = true
            minimumHeight = LauncherPalette.dp(host, 48)
            contentDescription = "Open Grok"
            setOnClickListener { openGrokFromLock() }
        }
        grokMark = LauncherPalette.mark(host, DockMark.GROK, 28, LauncherPalette.accent)
        grokLabel = LauncherPalette.text(host, 11f, LauncherPalette.muted).apply {
            text = "Grok"
            gravity = Gravity.CENTER
            maxLines = 1
        }
        grokCol.addView(grokMark)
        grokCol.addView(
            grokLabel,
            LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.WRAP_CONTENT,
                LinearLayout.LayoutParams.WRAP_CONTENT,
            ).apply { topMargin = LauncherPalette.dp(host, 4) },
        )

        // CHAT mark doubles as a calm “alerts” glyph (no emoji).
        val notifCol = FrameLayout(this).apply {
            isClickable = true
            isFocusable = true
            minimumWidth = LauncherPalette.dp(host, 56)
            minimumHeight = LauncherPalette.dp(host, 48)
            contentDescription = "Toggle notifications mute"
            setOnClickListener { toggleNotificationsFromLock() }
        }
        notifMark = LauncherPalette.mark(host, DockMark.CHAT, 26, LauncherPalette.faint)
        notifBadge = LauncherPalette.text(host, 11f, LauncherPalette.accent, true).apply {
            text = ""
            gravity = Gravity.CENTER
            visibility = View.GONE
            setPadding(
                LauncherPalette.dp(host, 5),
                LauncherPalette.dp(host, 1),
                LauncherPalette.dp(host, 5),
                LauncherPalette.dp(host, 1),
            )
        }
        notifCol.addView(
            notifMark,
            FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.WRAP_CONTENT,
                FrameLayout.LayoutParams.WRAP_CONTENT,
                Gravity.CENTER,
            ),
        )
        notifCol.addView(
            notifBadge,
            FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.WRAP_CONTENT,
                FrameLayout.LayoutParams.WRAP_CONTENT,
                Gravity.TOP or Gravity.END,
            ),
        )

        return LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            isClickable = true
            isFocusable = true
            setOnClickListener { /* absorb — don't unlock */ }
            setPadding(0, LauncherPalette.dp(host, 4), 0, 0)
            addView(
                View(context).apply { setBackgroundColor(LauncherPalette.hairline) },
                LinearLayout.LayoutParams(LauncherPalette.dp(host, 40), 1).apply {
                    gravity = Gravity.CENTER_VERTICAL
                    marginEnd = LauncherPalette.dp(host, 16)
                },
            )
            addView(
                urgeCol,
                LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f),
            )
            addView(
                motivationCol,
                LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f),
            )
            addView(
                randomCol,
                LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f),
            )
            addView(
                grokCol,
                LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f),
            )
            addView(
                notifCol,
                LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f),
            )
        }
    }

    private fun buildCallPanel(host: View): LinearLayout {
        callEyebrow = LauncherPalette.eyebrow(host, "Incoming")
        callLine = LauncherPalette.text(host, 18f, LauncherPalette.text, true).apply {
            maxLines = 2
            ellipsize = android.text.TextUtils.TruncateAt.END
            isClickable = true
            isFocusable = true
            contentDescription = "Open call"
            setOnClickListener { openCallFromLock() }
        }
        callAnswer = transportButton(host, "Answer", "Answer call") {
            runCallAction(dismissLock = true) { LockScreenCall.answer(this, activeCall) }
        }.apply {
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 15f)
            setTextColor(LauncherPalette.accent)
        }
        callDecline = transportButton(host, "Decline", "Decline or hang up") {
            // Decline / hang up should clear the strip even if the dialer is slow to remove the notif.
            val snap = activeCall
            val ok = LockScreenCall.declineOrHangUp(this, snap)
            if (ok) {
                bindCall(null)
            }
        }.apply {
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 15f)
            setTextColor(LauncherPalette.danger)
        }
        val actions = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER
            addView(callDecline, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f))
            addView(callAnswer, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f))
        }
        return LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            visibility = View.GONE
            isClickable = true
            isFocusable = true
            setOnClickListener { /* absorb — don't unlock */ }
            addView(View(context).apply { setBackgroundColor(LauncherPalette.hairline) },
                LinearLayout.LayoutParams(LauncherPalette.dp(host, 40), 1).apply {
                    bottomMargin = LauncherPalette.dp(host, 14)
                })
            addView(callEyebrow)
            addView(callLine, LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT,
            ).apply { topMargin = LauncherPalette.dp(host, 6) })
            addView(actions, LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT,
            ).apply { topMargin = LauncherPalette.dp(host, 12) })
        }
    }

    private fun buildMediaPanel(host: View): LinearLayout {
        mediaLine = LauncherPalette.text(host, 14f, LauncherPalette.text, true).apply {
            maxLines = 1
            ellipsize = android.text.TextUtils.TruncateAt.END
            isClickable = true
            isFocusable = true
            contentDescription = "Open Spotify"
            setOnClickListener { openSpotifyFromLock() }
        }
        val prev = transportButton(host, "‹‹", "Previous") {
            LockScreenSpotify.skipPrevious()
        }
        mediaPlay = transportButton(host, "▶", "Play or pause") {
            LockScreenSpotify.playPause()
        }
        val next = transportButton(host, "››", "Next") {
            LockScreenSpotify.skipNext()
        }
        val transport = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER
            addView(prev, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f))
            addView(mediaPlay, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f))
            addView(next, LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f))
        }
        return LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            visibility = View.GONE
            isClickable = true
            isFocusable = true
            // Absorb taps on the strip so they don't request unlock.
            setOnClickListener { /* no-op */ }
            addView(View(context).apply { setBackgroundColor(LauncherPalette.hairline) },
                LinearLayout.LayoutParams(LauncherPalette.dp(host, 40), 1).apply {
                    bottomMargin = LauncherPalette.dp(host, 14)
                })
            addView(LauncherPalette.eyebrow(host, "Spotify"))
            addView(mediaLine, LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT,
            ).apply { topMargin = LauncherPalette.dp(host, 6) })
            addView(transport, LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT,
            ).apply { topMargin = LauncherPalette.dp(host, 10) })
        }
    }

    private fun transportButton(host: View, glyph: String, label: String, onClick: () -> Unit): TextView {
        return LauncherPalette.text(host, 22f, LauncherPalette.accent, true).apply {
            text = glyph
            gravity = Gravity.CENTER
            minHeight = LauncherPalette.dp(host, 48)
            isClickable = true
            isFocusable = true
            contentDescription = label
            setOnClickListener { onClick() }
        }
    }

    private fun startCallObserve() {
        if (stopCallObserve != null) return
        stopCallObserve = LockScreenCall.observe(this) { snap ->
            if (!::callPanel.isInitialized) return@observe
            bindCall(snap)
        }
    }

    private fun stopCallObserve() {
        stopCallObserve?.invoke()
        stopCallObserve = null
        activeCall = null
    }

    private fun startMediaObserve() {
        if (stopMediaObserve != null) return
        stopMediaObserve = LockScreenSpotify.observe(this) { snap ->
            if (!::mediaPanel.isInitialized) return@observe
            bindMedia(snap)
        }
    }

    private fun stopMediaObserve() {
        stopMediaObserve?.invoke()
        stopMediaObserve = null
    }

    private fun startNotifObserve() {
        if (stopNotifObserve != null) return
        stopNotifObserve = LockScreenNotifications.observe(this) { snap ->
            if (!::actionsRow.isInitialized) return@observe
            bindNotif(snap)
            // Refresh calm assistant status line when pushes arrive/clear while locked.
            if (::cueTitle.isInitialized) bindCopy()
        }
    }

    private fun stopNotifObserve() {
        stopNotifObserve?.invoke()
        stopNotifObserve = null
        notifSnap = null
    }

    private fun bindGrokCell() {
        if (!::grokMark.isInitialized) return
        val installed = InstalledApps.resolveDock(this, InstalledApps.GROK_APP) != null
        val stroke = LauncherPalette.dp(root, 1).toFloat().coerceAtLeast(2f)
        grokMark.setImageDrawable(
            com.pos.mobile.launcher.DockMarks.drawable(
                DockMark.GROK,
                if (installed) LauncherPalette.accent else LauncherPalette.faint,
                stroke,
            ),
        )
        grokLabel.setTextColor(if (installed) LauncherPalette.muted else LauncherPalette.faint)
        grokLabel.text = if (installed) "Grok" else "Grok · off"
        val grokCol = grokMark.parent as? View
        grokCol?.isClickable = installed
        grokCol?.isFocusable = installed
        grokCol?.contentDescription = if (installed) "Open Grok" else "Grok isn’t installed"
        grokCol?.setOnClickListener(
            if (installed) View.OnClickListener { openGrokFromLock() } else null,
        )
    }

    private fun bindNotif(snap: LockNotifSnapshot) {
        notifSnap = snap
        if (!::notifMark.isInitialized) return
        val markColor = when {
            snap.muted -> LauncherPalette.accent
            snap.count > 0 -> LauncherPalette.text
            else -> LauncherPalette.faint
        }
        notifMark.setImageDrawable(
            com.pos.mobile.launcher.DockMarks.drawable(
                DockMark.CHAT,
                markColor,
                LauncherPalette.dp(root, 1).toFloat().coerceAtLeast(2f),
            ),
        )
        val badge = snap.badge
        if (badge.isNullOrBlank() || snap.muted) {
            notifBadge.visibility = View.GONE
        } else {
            notifBadge.visibility = View.VISIBLE
            notifBadge.text = badge
        }
        val notifCol = notifMark.parent as? View
        notifCol?.contentDescription = when {
            snap.muted -> "Notifications muted. Tap to unmute."
            badge != null -> "Notifications on, $badge pending. Tap to mute."
            else -> "Notifications on. Tap to mute."
        }
    }

    private fun bindCall(snap: CallLockSnapshot?) {
        activeCall = snap
        if (snap == null) {
            callPanel.visibility = View.GONE
            // Restore Spotify strip if a session is still active.
            bindMedia(LockScreenSpotify.snapshot(this))
            applyQuoteDensity()
            return
        }
        callPanel.visibility = View.VISIBLE
        mediaPanel.visibility = View.GONE
        applyQuoteDensity()
        callEyebrow.text = LockScreenCallLogic.eyebrow(snap.phase).uppercase()
        callLine.text = snap.caller
        callLine.contentDescription = "Open call. ${snap.caller}"
        when (snap.phase) {
            LockScreenCallLogic.Phase.Incoming -> {
                callAnswer.visibility = if (snap.answer != null) View.VISIBLE else View.GONE
                callDecline.text = "Decline"
                callDecline.contentDescription = "Decline call"
                callDecline.visibility = if (snap.declineOrHangUp != null) View.VISIBLE else View.GONE
            }
            LockScreenCallLogic.Phase.Active -> {
                callAnswer.visibility = View.GONE
                callDecline.text = "Hang up"
                callDecline.contentDescription = "Hang up"
                callDecline.visibility = if (snap.declineOrHangUp != null) View.VISIBLE else View.GONE
            }
        }
    }

    private fun bindMedia(snap: SpotifyLockSnapshot?) {
        // Call strip wins — keep Spotify hidden while a call is showing.
        if (activeCall != null) {
            mediaPanel.visibility = View.GONE
            applyQuoteDensity()
            return
        }
        if (snap == null) {
            mediaPanel.visibility = View.GONE
            applyQuoteDensity()
            return
        }
        mediaPanel.visibility = View.VISIBLE
        applyQuoteDensity()
        mediaLine.text = snap.line
        mediaLine.contentDescription = "Open Spotify. ${snap.line}"
        mediaPlay.text = if (snap.playing) "Ⅱ" else "▶"
        mediaPlay.contentDescription = if (snap.playing) "Pause" else "Play"
    }

    private fun openCallFromLock() {
        runCallAction(dismissLock = true) { LockScreenCall.openCallUi(this, activeCall) }
    }

    /**
     * Fire a dialer PendingIntent. Real answer / open-call UI usually needs the keyguard
     * down first; background-activity starts are allowed inside [LockScreenCall.send].
     */
    private fun runCallAction(dismissLock: Boolean, action: () -> Boolean) {
        val keyguard = getSystemService(KeyguardManager::class.java)
        if (dismissLock && keyguard?.isKeyguardLocked == true && Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            keyguard.requestDismissKeyguard(this, object : KeyguardManager.KeyguardDismissCallback() {
                override fun onDismissSucceeded() {
                    action()
                    LockScreenHost.dismiss()
                }
            })
        } else {
            action()
            if (dismissLock) {
                LockScreenHost.dismiss()
            }
        }
    }

    private fun openSpotifyFromLock() {
        val keyguard = getSystemService(KeyguardManager::class.java)
        if (keyguard?.isKeyguardLocked == true && Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            keyguard.requestDismissKeyguard(this, object : KeyguardManager.KeyguardDismissCallback() {
                override fun onDismissSucceeded() {
                    LockScreenSpotify.openSpotify(this@LockScreenActivity)
                }
            })
        } else {
            LockScreenSpotify.openSpotify(this)
        }
    }

    /**
     * Launch Grok (`ai.x.grok`) via a show-when-locked trampoline that dismisses keyguard.
     * PIN/pattern/biometric may still appear — Android will not show Grok *over* a secure lock.
     */
    private fun openGrokFromLock() {
        startActivity(GrokUnlockTrampolineActivity.intent(this))
        LockScreenHost.dismiss()
    }

    /** Urge Rescue — in-app, show-when-locked (same path as Motivation). */
    private fun openUrgeRescueFromLock() {
        com.pos.mobile.launcher.LauncherIntents.openUrgeRescue(this, "lock")
        LockScreenHost.dismiss()
    }

    /** Motivation playlist — in-app, show-when-locked (lock allowlist path). */
    private fun openMotivationFromLock() {
        com.pos.mobile.launcher.LauncherIntents.openMotivation(this)
        LockScreenHost.dismiss()
    }

    private fun openMotivationRandomFromLock() {
        com.pos.mobile.launcher.LauncherIntents.openMotivationRandom(this)
        LockScreenHost.dismiss()
    }

    /**
     * Tap: toggle hard mute (DND NONE ↔ ALL). If policy access is missing, dismiss keyguard
     * and open the system “Do Not Disturb access” screen so Chris can grant it once.
     */
    private fun toggleNotificationsFromLock() {
        if (LockScreenNotifications.toggleMute(this)) {
            bindNotif(LockScreenNotifications.snapshot(this))
            return
        }
        val keyguard = getSystemService(KeyguardManager::class.java)
        if (keyguard?.isKeyguardLocked == true && Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            keyguard.requestDismissKeyguard(this, object : KeyguardManager.KeyguardDismissCallback() {
                override fun onDismissSucceeded() {
                    LockScreenNotifications.openPolicyAccessSettings(this@LockScreenActivity)
                    LockScreenHost.dismiss()
                }
            })
        } else {
            LockScreenNotifications.openPolicyAccessSettings(this)
            LockScreenHost.dismiss()
        }
    }

    private fun applyLockWindowBeforeContent() {
        // Never turn the screen on from this activity — arming on SCREEN_OFF must not wake.
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O_MR1) {
            setShowWhenLocked(true)
            setTurnScreenOn(false)
        }
        WindowCompat.setDecorFitsSystemWindows(window, false)
        window.statusBarColor = Color.TRANSPARENT
        window.navigationBarColor = Color.TRANSPARENT
        if (Build.VERSION.SDK_INT >= 29) {
            window.isNavigationBarContrastEnforced = false
        }
        @Suppress("DEPRECATION")
        window.addFlags(
            WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED or
                WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN or
                WindowManager.LayoutParams.FLAG_LAYOUT_NO_LIMITS,
        )
        // Lock face must never hold the panel awake — system timeout owns sleep.
        @Suppress("DEPRECATION")
        window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        // Explicitly clear turn-on so arming cannot wake the panel.
        @Suppress("DEPRECATION")
        window.clearFlags(WindowManager.LayoutParams.FLAG_TURN_SCREEN_ON)
    }

    /** Prefer owning edge swipes so gesture-nav cannot open the stock keyguard shade. */
    private fun bindSystemGestureExclusion() {
        if (Build.VERSION.SDK_INT < 29 || !::root.isInitialized) return
        root.addOnLayoutChangeListener { view, _, _, _, _, _, _, _, _ ->
            if (view.width <= 0 || view.height <= 0) {
                ViewCompat.setSystemGestureExclusionRects(view, emptyList())
                return@addOnLayoutChangeListener
            }
            // Full face — swipe-up on lock must stay inside Anchor, not the OEM keyguard.
            ViewCompat.setSystemGestureExclusionRects(
                view,
                listOf(Rect(0, 0, view.width, view.height)),
            )
        }
        root.requestLayout()
    }

    private fun isUpwardSwipe(x: Float, y: Float): Boolean {
        val climb = edgeStartY - y
        val sideways = abs(x - edgeStartX)
        return climb > touchSlop * 2 && climb > sideways * 1.05f
    }

    private fun paintTaskDescription() {
        val color = LauncherPalette.charcoal
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            setTaskDescription(
                ActivityManager.TaskDescription.Builder()
                    .setLabel("Anchor")
                    .setPrimaryColor(color)
                    .setBackgroundColor(color)
                    .build(),
            )
        } else {
            @Suppress("DEPRECATION")
            setTaskDescription(ActivityManager.TaskDescription("Anchor", null as android.graphics.Bitmap?, color))
        }
    }

    private fun bindCopy() {
        dateView.text = SimpleDateFormat("EEEE  d MMMM", Locale.getDefault())
            .format(Date())
            .uppercase(Locale.getDefault())
        dateView.contentDescription = dateView.text

        val lines = LockScreenContent.resolve(
            next = NextActionResolver.resolve(this),
            widgets = OsWidgetStore.read(this),
            assistantCue = notifSnap?.assistantCue
                ?: LockScreenNotifications.latestAssistantTitle(this),
        )
        cueEyebrow.text = lines.cueEyebrow
        cueTitle.text = lines.cueTitle
        if (lines.cueDetail.isBlank()) {
            cueDetail.visibility = View.GONE
        } else {
            cueDetail.visibility = View.VISIBLE
            cueDetail.text = lines.cueDetail
        }
        if (lines.statusLine.isNullOrBlank()) {
            statusLine.visibility = View.GONE
        } else {
            statusLine.visibility = View.VISIBLE
            statusLine.text = lines.statusLine
        }
    }

    private fun requestUnlock() {
        val keyguard = getSystemService(KeyguardManager::class.java) ?: return
        if (!keyguard.isKeyguardLocked) {
            finish()
            return
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            keyguard.requestDismissKeyguard(this, object : KeyguardManager.KeyguardDismissCallback() {
                override fun onDismissSucceeded() {
                    // USER_PRESENT path finishes this activity and runs Answer.
                }
            })
        } else {
            @Suppress("DEPRECATION")
            window.addFlags(WindowManager.LayoutParams.FLAG_DISMISS_KEYGUARD)
        }
    }

    private fun isKeyguardLocked(): Boolean {
        val keyguard = getSystemService(KeyguardManager::class.java)
        return keyguard?.isKeyguardLocked == true
    }

    /** Power manager screen-off while we are arming for the next wake. */
    private fun isScreenOffLikely(): Boolean {
        val pm = applicationContext.getSystemService(android.os.PowerManager::class.java) ?: return false
        return !pm.isInteractive
    }

    companion object {
        @Volatile
        private var showing: WeakReference<LockScreenActivity>? = null

        fun isShowing(): Boolean {
            val activity = showing?.get()
            return activity != null && !activity.isFinishing && !activity.isDestroyed
        }

        fun intent(context: Context): Intent {
            return Intent(context, LockScreenActivity::class.java).apply {
                flags = LockScreenHost.intentFlags()
            }
        }

        fun finishIfShowing() {
            showing?.get()?.let { activity ->
                if (!activity.isFinishing) {
                    // Remove the lock task so unlock does not leave a zombie lock face.
                    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.LOLLIPOP) {
                        activity.finishAndRemoveTask()
                    } else {
                        activity.finish()
                    }
                }
            }
            showing = null
        }
    }
}
