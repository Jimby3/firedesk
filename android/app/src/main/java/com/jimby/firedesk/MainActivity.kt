package com.jimby.firedesk

import android.app.Activity
import android.content.Intent
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.View
import android.view.WindowManager
import android.webkit.CookieManager
import android.webkit.JavascriptInterface
import android.webkit.WebResourceError
import android.webkit.WebResourceRequest
import android.webkit.WebResourceResponse
import android.webkit.WebView
import android.webkit.WebChromeClient
import android.webkit.WebViewClient

/** Fullscreen WebView on the companion UI. Native offline screen until the first load works. */
class MainActivity : Activity() {
    private lateinit var web: WebView
    private lateinit var offline: View
    private val ui = Handler(Looper.getMainLooper())
    private var failed = false
    private var retries = 0
    private var retryPending = false
    private val retry = Runnable { retryPending = false; load() }
    // Windows drops packets to a closed port, so a load can hang with no error event.
    private val timeout = Runnable { failed = true; web.stopLoading(); showOffline() }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        // Stay full bright while FireDesk shows, plugged in or not. Fire OS dims despite stay_on_while_plugged_in.
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        CookieManager.getInstance().setAcceptCookie(true)
        offline = layoutInflater.inflate(R.layout.offline, null)
        web = WebView(this).apply {
            setBackgroundColor(0xFF0E1013.toInt())
            settings.javaScriptEnabled = true
            settings.domStorageEnabled = true
            addJavascriptInterface(Bridge(), "FireDesk")
            webChromeClient = WebChromeClient() // Without one, the WebView drops JS confirm() and it returns false.
            webViewClient = object : WebViewClient() {
                override fun onReceivedError(v: WebView, req: WebResourceRequest, err: WebResourceError) {
                    if (req.isForMainFrame) failed = true
                }

                override fun onReceivedHttpError(v: WebView, req: WebResourceRequest, res: WebResourceResponse) {
                    if (req.isForMainFrame) failed = true
                }

                override fun onPageFinished(v: WebView, url: String) {
                    ui.removeCallbacks(timeout)
                    if (failed) showOffline() else { retries = 0; setContentView(web) }
                }
            }
        }
        setContentView(web)
        load()
    }

    private fun load() {
        failed = false
        ui.postDelayed(timeout, 5_000)
        web.loadUrl(BuildConfig.PC_URL)
    }

    private fun showOffline() {
        if (offline.parent == null) setContentView(offline)
        ui.removeCallbacks(timeout)
        if (retryPending) return // stopLoading may also fire onPageFinished
        retryPending = true
        val delays = longArrayOf(2_000, 4_000, 8_000, 15_000)
        ui.postDelayed(retry, delays[minOf(retries++, delays.size - 1)])
    }

    override fun onResume() {
        super.onResume()
        Kiosk.setPaused(this, false)
    }

    override fun onPause() {
        super.onPause()
        CookieManager.getInstance().flush()
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        @Suppress("DEPRECATION")
        if (hasFocus) window.decorView.systemUiVisibility = (View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY
            or View.SYSTEM_UI_FLAG_FULLSCREEN or View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
            or View.SYSTEM_UI_FLAG_LAYOUT_STABLE or View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
            or View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION)
    }

    @Deprecated("Back does nothing in kiosk mode.")
    override fun onBackPressed() {}

    /** The only native call web content gets. */
    inner class Bridge {
        @JavascriptInterface
        fun exit() = runOnUiThread {
            Kiosk.setPaused(this@MainActivity, true)
            CookieManager.getInstance().flush()
            startActivity(Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_HOME)
                .setPackage("com.amazon.firelauncher").addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        }
    }
}
