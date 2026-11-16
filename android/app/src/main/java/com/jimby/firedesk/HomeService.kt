package com.jimby.firedesk

import android.accessibilityservice.AccessibilityService
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.os.UserManager
import android.graphics.Color
import android.graphics.PixelFormat
import android.os.Handler
import android.view.Gravity
import android.view.WindowManager
import android.view.accessibility.AccessibilityEvent
import android.widget.TextView

/** Fire OS will not let another app be Home. When the Fire launcher shows, bring FireDesk back. */
class HomeService : AccessibilityService() {
    private val ui = Handler()
    private var cover: TextView? = null
    private val uncover = Runnable { hideCover() }

    // Connects at boot too: a reboot clears an exit and opens FireDesk, so no boot receiver is needed.
    // Before the first unlock MainActivity does not exist yet (only this service is direct-boot aware), so wait for unlock.
    override fun onServiceConnected() {
        Kiosk.setPaused(this, false)
        if (getSystemService(UserManager::class.java).isUserUnlocked) open()
        else registerReceiver(object : BroadcastReceiver() {
            override fun onReceive(c: Context, i: Intent) { unregisterReceiver(this); open() }
        }, IntentFilter(Intent.ACTION_USER_UNLOCKED))
    }

    override fun onAccessibilityEvent(e: AccessibilityEvent) {
        if (e.eventType != AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED) return
        // Match the activity, not the package: the cover's own window also fires an event for this package.
        if (e.className == MainActivity::class.java.name) hideCover()
        else if (e.packageName == LAUNCHER && !Kiosk.paused(this)) { showCover(); open() }
    }

    override fun onInterrupt() {}

    // Android 9 holds any app start for 5 s after Home. An accessibility overlay is not an app start, so it hides the launcher meanwhile.
    private fun showCover() {
        if (cover == null) cover = TextView(this).apply {
            text = "FireDesk"; textSize = 30f; gravity = Gravity.CENTER
            setTextColor(Color.parseColor("#9AA1AB")); setBackgroundColor(Color.parseColor("#0E1013"))
            val wm = getSystemService(WindowManager::class.java)
            // Real size, not MATCH_PARENT: MATCH_PARENT stops above the nav bar, and the launcher dock shows through it.
            val size = android.graphics.Point().also { wm.defaultDisplay.getRealSize(it) }
            wm.addView(this, WindowManager.LayoutParams(size.x, size.y,
                WindowManager.LayoutParams.TYPE_ACCESSIBILITY_OVERLAY,
                WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN or WindowManager.LayoutParams.FLAG_FULLSCREEN or WindowManager.LayoutParams.FLAG_LAYOUT_NO_LIMITS,
                PixelFormat.OPAQUE).apply { gravity = Gravity.TOP or Gravity.START })
        }
        ui.removeCallbacks(uncover)
        ui.postDelayed(uncover, 8000) // Fallback if FireDesk never comes back.
    }

    private fun hideCover() {
        cover?.let { getSystemService(WindowManager::class.java).removeView(it) }
        cover = null
    }

    private fun open() = startActivity(Intent(this, MainActivity::class.java)
        .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_REORDER_TO_FRONT))

    companion object { const val LAUNCHER = "com.amazon.firelauncher" }
}
