package com.jimby.firedesk

import android.content.Context

/** Kiosk pause flag. While paused, the Home hijack leaves the Fire launcher alone. */
object Kiosk {
    private const val PREFS = "kiosk"
    private const val PAUSED = "paused"

    // Device-protected storage: HomeService is direct-boot aware, so it can run before the first unlock.
    private fun prefs(ctx: Context) = ctx.createDeviceProtectedStorageContext().getSharedPreferences(PREFS, Context.MODE_PRIVATE)

    fun paused(ctx: Context) = prefs(ctx).getBoolean(PAUSED, false)

    fun setPaused(ctx: Context, value: Boolean) = prefs(ctx).edit().putBoolean(PAUSED, value).apply()
}
