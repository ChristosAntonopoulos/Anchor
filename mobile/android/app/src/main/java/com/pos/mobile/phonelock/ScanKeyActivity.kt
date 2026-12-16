package com.pos.mobile.phonelock

import android.Manifest
import android.app.Activity
import android.app.PendingIntent
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.PackageManager
import android.nfc.NfcAdapter
import android.nfc.Tag
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.WindowManager
import android.widget.Button
import android.widget.TextView
import android.widget.Toast
import com.google.zxing.integration.android.IntentIntegrator
import com.pos.mobile.PosApiClient
import com.pos.mobile.R

/**
 * Scans a registered physical key via QR/barcode (ZXing) or NFC tag UID.
 * On success POSTs unlock-with-key (or mission-alarm/ack when purpose=mission_ack).
 */
class ScanKeyActivity : Activity() {
    private val mainHandler = Handler(Looper.getMainLooper())
    private var nfcAdapter: NfcAdapter? = null
    private var purpose: String = PURPOSE_UNLOCK
    private var submitting = false
    private var statusView: TextView? = null

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(
            WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON
                or WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED
                or WindowManager.LayoutParams.FLAG_DISMISS_KEYGUARD
        )
        setContentView(R.layout.scan_key_screen)
        purpose = intent.getStringExtra(EXTRA_PURPOSE)?.takeIf { it.isNotBlank() } ?: PURPOSE_UNLOCK
        statusView = findViewById(R.id.scanKeyStatus)
        findViewById<TextView>(R.id.scanKeyTitle).text = when (purpose) {
            PURPOSE_MISSION_ACK -> getString(R.string.mission_alarm_scan_title)
            else -> getString(R.string.scan_key_title)
        }
        findViewById<TextView>(R.id.scanKeyHint).text = getString(R.string.scan_key_hint)
        statusView?.text = getString(R.string.scan_key_waiting)

        findViewById<Button>(R.id.scanKeyQr).setOnClickListener { startQrScan() }
        findViewById<Button>(R.id.scanKeyCancel).setOnClickListener {
            setResult(RESULT_CANCELED)
            finish()
        }

        nfcAdapter = NfcAdapter.getDefaultAdapter(this)
        if (nfcAdapter == null) {
            statusView?.text = getString(R.string.scan_key_nfc_unavailable)
        }
        // Cold-start NFC dispatch
        handleNfcIntent(intent)
    }

    override fun onResume() {
        super.onResume()
        enableNfcForeground()
    }

    override fun onPause() {
        disableNfcForeground()
        super.onPause()
    }

    override fun onNewIntent(intent: Intent?) {
        super.onNewIntent(intent)
        if (intent != null) handleNfcIntent(intent)
    }

    @Deprecated("Deprecated in Java")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        val result = IntentIntegrator.parseActivityResult(requestCode, resultCode, data)
        if (result != null) {
            if (result.contents != null) {
                submitToken(result.contents.trim(), "qr")
            } else {
                statusView?.text = getString(R.string.scan_key_waiting)
            }
            return
        }
        super.onActivityResult(requestCode, resultCode, data)
    }

    private fun startQrScan() {
        if (Build.VERSION.SDK_INT >= 23
            && checkSelfPermission(Manifest.permission.CAMERA) != PackageManager.PERMISSION_GRANTED
        ) {
            requestPermissions(arrayOf(Manifest.permission.CAMERA), REQ_CAMERA)
            return
        }
        launchQrIntegrator()
    }

    override fun onRequestPermissionsResult(
        requestCode: Int,
        permissions: Array<out String>,
        grantResults: IntArray,
    ) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults)
        if (requestCode == REQ_CAMERA
            && grantResults.isNotEmpty()
            && grantResults[0] == PackageManager.PERMISSION_GRANTED
        ) {
            launchQrIntegrator()
        } else if (requestCode == REQ_CAMERA) {
            Toast.makeText(this, R.string.scan_key_camera_denied, Toast.LENGTH_SHORT).show()
        }
    }

    private fun launchQrIntegrator() {
        IntentIntegrator(this).apply {
            setDesiredBarcodeFormats(IntentIntegrator.ALL_CODE_TYPES)
            setPrompt(getString(R.string.scan_key_qr_prompt))
            setBeepEnabled(false)
            setOrientationLocked(true)
            setBarcodeImageEnabled(false)
            initiateScan()
        }
    }

    private fun enableNfcForeground() {
        val adapter = nfcAdapter ?: return
        try {
            val intent = Intent(this, javaClass).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP)
            val flags = if (Build.VERSION.SDK_INT >= 31) {
                PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_MUTABLE
            } else {
                PendingIntent.FLAG_UPDATE_CURRENT
            }
            val pending = PendingIntent.getActivity(this, 0, intent, flags)
            val filters = arrayOf(IntentFilter(NfcAdapter.ACTION_TAG_DISCOVERED))
            adapter.enableForegroundDispatch(this, pending, filters, null)
        } catch (error: Exception) {
            android.util.Log.w(TAG, "NFC foreground dispatch failed", error)
        }
    }

    private fun disableNfcForeground() {
        try {
            nfcAdapter?.disableForegroundDispatch(this)
        } catch (_: Exception) {
        }
    }

    private fun handleNfcIntent(intent: Intent) {
        val action = intent.action ?: return
        if (action != NfcAdapter.ACTION_TAG_DISCOVERED
            && action != NfcAdapter.ACTION_TECH_DISCOVERED
            && action != NfcAdapter.ACTION_NDEF_DISCOVERED
        ) {
            return
        }
        val tag: Tag? = if (Build.VERSION.SDK_INT >= 33) {
            intent.getParcelableExtra(NfcAdapter.EXTRA_TAG, Tag::class.java)
        } else {
            @Suppress("DEPRECATION")
            intent.getParcelableExtra(NfcAdapter.EXTRA_TAG)
        }
        val id = tag?.id ?: return
        val uid = id.joinToString("") { b -> "%02X".format(b) }
        submitToken(uid, "nfc")
    }

    private fun submitToken(token: String, kind: String) {
        if (submitting || token.isBlank()) return
        submitting = true
        statusView?.text = getString(R.string.scan_key_checking)
        PosApiClient.enqueue {
            val ok = try {
                when (purpose) {
                    PURPOSE_REGISTER -> {
                        HardcoreLockApi.registerKey(
                            applicationContext,
                            kind = if (kind == "nfc") "nfc" else "qr",
                            token = token,
                            label = if (kind == "nfc") "NFC tag" else "Scanned QR"
                        ) != null
                    }
                    PURPOSE_MISSION_ACK -> {
                        val ack = HardcoreLockApi.ackMissionAlarm(applicationContext, token, "scan_$kind")
                        if (ack != null) {
                            true
                        } else {
                            HardcoreLockApi.unlockWithKey(
                                applicationContext,
                                token,
                                PURPOSE_MISSION_ACK,
                                "scan_$kind"
                            ) != null
                        }
                    }
                    else -> {
                        HardcoreLockApi.unlockWithKey(
                            applicationContext,
                            token,
                            purpose,
                            "scan_$kind"
                        ) != null
                    }
                }
            } catch (error: Exception) {
                android.util.Log.e(TAG, "key submit failed", error)
                false
            }
            mainHandler.post {
                submitting = false
                if (ok) {
                    Toast.makeText(this, R.string.scan_key_success, Toast.LENGTH_SHORT).show()
                    setResult(RESULT_OK, Intent().putExtra(EXTRA_PURPOSE, purpose))
                    finish()
                } else {
                    statusView?.text = getString(R.string.scan_key_rejected)
                    Toast.makeText(this, R.string.scan_key_rejected, Toast.LENGTH_SHORT).show()
                }
            }
        }
    }

    companion object {
        private const val TAG = "ScanKeyActivity"
        const val EXTRA_PURPOSE = "purpose"
        const val PURPOSE_UNLOCK = "unlock"
        const val PURPOSE_MISSION_ACK = "mission_ack"
        const val PURPOSE_LOOSEN = "loosen"
        const val PURPOSE_REGISTER = "register"
        const val REQUEST_SCAN = 5401
        private const val REQ_CAMERA = 5402
    }
}
