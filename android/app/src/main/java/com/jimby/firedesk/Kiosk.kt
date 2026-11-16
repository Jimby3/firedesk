package com.jimby.firedesk

import android.content.Context

/** Kiosk pause flag. While paused, the Home hijack leaves the Fire launcher alone. */
object Kiosk {
    private const val PREFS = "kiosk"
    private const val PAUSED = "paused"

    fun paused(ctx: Context) = ctx.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getBoolean(PAUSED, false)

    fun setPaused(ctx: Context, value: Boolean) =
        ctx.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit().putBoolean(PAUSED, value).apply()
}
