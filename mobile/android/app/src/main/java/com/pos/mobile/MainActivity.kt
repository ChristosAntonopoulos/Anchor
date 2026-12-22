package com.pos.mobile

import android.content.Intent
import android.os.Build
import android.os.Bundle

import com.facebook.react.ReactActivity
import com.facebook.react.ReactActivityDelegate
import com.facebook.react.defaults.DefaultNewArchitectureEntryPoint.fabricEnabled
import com.facebook.react.defaults.DefaultReactActivityDelegate

import expo.modules.ReactActivityDelegateWrapper

class MainActivity : ReactActivity() {
  override fun onCreate(savedInstanceState: Bundle?) {
    // Set the theme to AppTheme BEFORE onCreate to support
    // coloring the background, status bar, and navigation bar.
    // This is required for expo-splash-screen.
    setTheme(R.style.AppTheme);

    // Only Morning/Night full-screen intents may cover the keyguard.
    // Assistant / OS pushes must not wake or overlay LockScreenActivity.
    applyLockPresentation(intent)
    handleUnlockIntent(intent)
    super.onCreate(null)
    if (isMorningIntent(intent)) {
      MorningModeStore.markPending(this, true)
      MorningModeLauncher.cancelNotification(this)
    }
    if (isNightIntent(intent)) {
      NightModeStore.markPending(this, true)
      NightModeLauncher.cancelNotification(this)
    }
  }

  override fun onNewIntent(intent: Intent) {
    super.onNewIntent(intent)
    setIntent(intent)
    applyLockPresentation(intent)
    handleUnlockIntent(intent)
    if (isMorningIntent(intent)) {
      MorningModeStore.markPending(this, true)
      MorningModeLauncher.cancelNotification(this)
      MorningModeModule.emitOpened()
    }
    if (isNightIntent(intent)) {
      NightModeStore.markPending(this, true)
      NightModeLauncher.cancelNotification(this)
      NightModeModule.emitOpened()
    }
  }

  /**
   * Enable show-when-locked / turn-screen-on for Morning/Night takeover
   * and Motivation (lock-allowlist path while phone-lock is active).
   * Default (assistant push taps, other deep links, cold start) stays behind keyguard
   * so LockScreenActivity remains the lock face.
   */
  private fun applyLockPresentation(intent: Intent?) {
    val takeover = isMorningIntent(intent) || isNightIntent(intent) || isMotivationIntent(intent) || isUrgeRescueIntent(intent)
    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O_MR1) {
      setShowWhenLocked(takeover)
      setTurnScreenOn(takeover)
    }
  }

  private fun isMorningIntent(intent: Intent?): Boolean {
    if (intent == null) return false
    return intent.getBooleanExtra(MorningModeLauncher.EXTRA, false) ||
      intent.dataString?.contains("os/morning") == true
  }

  private fun isNightIntent(intent: Intent?): Boolean {
    if (intent == null) return false
    return intent.getBooleanExtra(NightModeLauncher.EXTRA, false) ||
      intent.dataString?.contains("os/night") == true
  }

  private fun isMotivationIntent(intent: Intent?): Boolean {
    if (intent == null) return false
    return intent.getBooleanExtra(EXTRA_MOTIVATION, false) ||
      intent.dataString?.contains("os/motivation") == true
  }

  private fun isUrgeRescueIntent(intent: Intent?): Boolean {
    if (intent == null) return false
    return intent.getBooleanExtra(EXTRA_URGE_RESCUE, false) ||
      intent.dataString?.contains("os/urge-rescue") == true
  }

  companion object {
    const val EXTRA_MOTIVATION = "pos_motivation"
    const val EXTRA_URGE_RESCUE = "pos_urge_rescue"
  }

  private fun handleUnlockIntent(intent: Intent?) {
    if (intent == null) {
      return
    }
    if (intent.hasExtra("unlockTime") && intent.getBooleanExtra("showUnlockModal", false)) {
      val unlockTime = intent.getLongExtra("unlockTime", 0L)
      if (unlockTime > 0) {
        android.util.Log.d("MainActivity", "Unlock intent with unlockTime: $unlockTime")
        PhoneUnlockPresenter.onPhoneUnlocked(this, unlockTime, fromUserPresent = true)
      }
    }
  }

  /**
   * Returns the name of the main component registered from JavaScript. This is used to schedule
   * rendering of the component.
   */
  override fun getMainComponentName(): String = "main"

  /**
   * Returns the instance of the [ReactActivityDelegate]. We use [DefaultReactActivityDelegate]
   * which allows you to enable New Architecture with a single boolean flags [fabricEnabled]
   */
  override fun createReactActivityDelegate(): ReactActivityDelegate {
    return ReactActivityDelegateWrapper(
          this,
          BuildConfig.IS_NEW_ARCHITECTURE_ENABLED,
          object : DefaultReactActivityDelegate(
              this,
              mainComponentName,
              fabricEnabled
          ){})
  }

  /**
    * Align the back button behavior with Android S
    * where moving root activities to background instead of finishing activities.
    * @see <a href="https://developer.android.com/reference/android/app/Activity#onBackPressed()">onBackPressed</a>
    */
  override fun invokeDefaultOnBackPressed() {
      if (Build.VERSION.SDK_INT <= Build.VERSION_CODES.R) {
          if (!moveTaskToBack(false)) {
              // For non-root activities, use the default implementation to finish them.
              super.invokeDefaultOnBackPressed()
          }
          return
      }

      // Use the default back button implementation on Android S
      // because it's doing more than [Activity.moveTaskToBack] in fact.
      super.invokeDefaultOnBackPressed()
  }
}
