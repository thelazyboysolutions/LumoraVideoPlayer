package com.videoplayer.mobile

import android.content.Context
import android.content.SharedPreferences

object AppPreferences {
    private const val PREFS_NAME = "video_player_prefs"
    
    // Keys
    const val KEY_DARK_MODE = "dark_mode"
    const val KEY_SCAN_DIRECTORY = "scan_directory"
    const val KEY_FAST_FORWARD_TIME = "fast_forward_time"
    const val KEY_PIP_ENABLED = "pip_enabled"
    const val KEY_GESTURE_CONTROL = "gesture_control"
    const val KEY_DOUBLE_TAP_SEEK = "double_tap_seek"
    const val KEY_SWIPE_BRIGHTNESS = "swipe_brightness"
    const val KEY_SWIPE_VOLUME = "swipe_volume"
    const val KEY_AUTO_PLAY_NEXT = "auto_play_next"
    const val KEY_REMEMBER_POSITION = "remember_position"
    const val KEY_DEFAULT_PLAYBACK_SPEED = "default_playback_speed"
    const val KEY_DEFAULT_LANDSCAPE = "default_landscape"
    const val KEY_AUTO_PIP_ON_CLOSE = "auto_pip_on_close"
    const val KEY_PINCH_TO_FIT = "pinch_to_fit"
    const val KEY_VIDEO_SCALE_MODE = "video_scale_mode" // 0 = fit, 1 = fill, 2 = zoom/crop
    const val KEY_LAST_VIDEO_PATH = "last_video_path"
    const val KEY_LAST_VIDEO_TITLE = "last_video_title"
    const val KEY_LAST_VIDEO_POSITION = "last_video_position"
    private const val KEY_PLAYBACK_POSITION_PREFIX = "playback_position_"
    
    private fun getPrefs(context: Context): SharedPreferences {
        return context.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)
    }
    
    // Dark Mode
    fun isDarkMode(context: Context): Boolean {
        return getPrefs(context).getBoolean(KEY_DARK_MODE, true)
    }
    
    fun setDarkMode(context: Context, enabled: Boolean) {
        getPrefs(context).edit().putBoolean(KEY_DARK_MODE, enabled).apply()
    }
    
    // Scan Directory
    fun getScanDirectory(context: Context): String {
        return getPrefs(context).getString(KEY_SCAN_DIRECTORY, "") ?: ""
    }
    
    fun setScanDirectory(context: Context, path: String) {
        getPrefs(context).edit().putString(KEY_SCAN_DIRECTORY, path).apply()
    }
    
    // Fast Forward Time (in seconds)
    fun getFastForwardTime(context: Context): Int {
        return getPrefs(context).getInt(KEY_FAST_FORWARD_TIME, 10)
    }
    
    fun setFastForwardTime(context: Context, seconds: Int) {
        getPrefs(context).edit().putInt(KEY_FAST_FORWARD_TIME, seconds).apply()
    }
    
    // PIP Mode
    fun isPipEnabled(context: Context): Boolean {
        return getPrefs(context).getBoolean(KEY_PIP_ENABLED, true)
    }
    
    fun setPipEnabled(context: Context, enabled: Boolean) {
        getPrefs(context).edit().putBoolean(KEY_PIP_ENABLED, enabled).apply()
    }
    
    // Gesture Control
    fun isGestureControlEnabled(context: Context): Boolean {
        return getPrefs(context).getBoolean(KEY_GESTURE_CONTROL, true)
    }
    
    fun setGestureControlEnabled(context: Context, enabled: Boolean) {
        getPrefs(context).edit().putBoolean(KEY_GESTURE_CONTROL, enabled).apply()
    }
    
    // Double Tap Seek
    fun isDoubleTapSeekEnabled(context: Context): Boolean {
        return getPrefs(context).getBoolean(KEY_DOUBLE_TAP_SEEK, true)
    }
    
    fun setDoubleTapSeekEnabled(context: Context, enabled: Boolean) {
        getPrefs(context).edit().putBoolean(KEY_DOUBLE_TAP_SEEK, enabled).apply()
    }
    
    // Swipe Brightness
    fun isSwipeBrightnessEnabled(context: Context): Boolean {
        return getPrefs(context).getBoolean(KEY_SWIPE_BRIGHTNESS, true)
    }
    
    fun setSwipeBrightnessEnabled(context: Context, enabled: Boolean) {
        getPrefs(context).edit().putBoolean(KEY_SWIPE_BRIGHTNESS, enabled).apply()
    }
    
    // Swipe Volume
    fun isSwipeVolumeEnabled(context: Context): Boolean {
        return getPrefs(context).getBoolean(KEY_SWIPE_VOLUME, true)
    }
    
    fun setSwipeVolumeEnabled(context: Context, enabled: Boolean) {
        getPrefs(context).edit().putBoolean(KEY_SWIPE_VOLUME, enabled).apply()
    }
    
    // Auto Play Next
    fun isAutoPlayNextEnabled(context: Context): Boolean {
        return getPrefs(context).getBoolean(KEY_AUTO_PLAY_NEXT, false)
    }
    
    fun setAutoPlayNextEnabled(context: Context, enabled: Boolean) {
        getPrefs(context).edit().putBoolean(KEY_AUTO_PLAY_NEXT, enabled).apply()
    }
    
    // Remember Playback Position
    fun isRememberPositionEnabled(context: Context): Boolean {
        return getPrefs(context).getBoolean(KEY_REMEMBER_POSITION, true)
    }
    
    fun setRememberPositionEnabled(context: Context, enabled: Boolean) {
        getPrefs(context).edit().putBoolean(KEY_REMEMBER_POSITION, enabled).apply()
    }
    
    // Default Playback Speed
    fun getDefaultPlaybackSpeed(context: Context): Float {
        return getPrefs(context).getFloat(KEY_DEFAULT_PLAYBACK_SPEED, 1.0f)
    }
    
    fun setDefaultPlaybackSpeed(context: Context, speed: Float) {
        getPrefs(context).edit().putFloat(KEY_DEFAULT_PLAYBACK_SPEED, speed).apply()
    }
    
    // Default Landscape Mode
    fun isDefaultLandscapeEnabled(context: Context): Boolean {
        return getPrefs(context).getBoolean(KEY_DEFAULT_LANDSCAPE, true)
    }
    
    fun setDefaultLandscapeEnabled(context: Context, enabled: Boolean) {
        getPrefs(context).edit().putBoolean(KEY_DEFAULT_LANDSCAPE, enabled).apply()
    }
    
    // Auto PIP on Close
    fun isAutoPipOnCloseEnabled(context: Context): Boolean {
        return getPrefs(context).getBoolean(KEY_AUTO_PIP_ON_CLOSE, false)
    }
    
    fun setAutoPipOnCloseEnabled(context: Context, enabled: Boolean) {
        getPrefs(context).edit().putBoolean(KEY_AUTO_PIP_ON_CLOSE, enabled).apply()
    }
    
    // Pinch to Fit/Fill
    fun isPinchToFitEnabled(context: Context): Boolean {
        return getPrefs(context).getBoolean(KEY_PINCH_TO_FIT, true)
    }
    
    fun setPinchToFitEnabled(context: Context, enabled: Boolean) {
        getPrefs(context).edit().putBoolean(KEY_PINCH_TO_FIT, enabled).apply()
    }
    
    // Video Scale Mode (0 = fit, 1 = fill/crop, 2 = zoom/crop)
    fun getVideoScaleMode(context: Context): Int {
        return getPrefs(context).getInt(KEY_VIDEO_SCALE_MODE, 0)
    }
    
    fun setVideoScaleMode(context: Context, mode: Int) {
        getPrefs(context).edit().putInt(KEY_VIDEO_SCALE_MODE, mode).apply()
    }

    // Recent Video / Resume
    fun getLastVideoPath(context: Context): String {
        return getPrefs(context).getString(KEY_LAST_VIDEO_PATH, "") ?: ""
    }

    fun getLastVideoTitle(context: Context): String {
        return getPrefs(context).getString(KEY_LAST_VIDEO_TITLE, "") ?: ""
    }

    fun getLastVideoPosition(context: Context): Long {
        return getPrefs(context).getLong(KEY_LAST_VIDEO_POSITION, 0L)
    }

    fun setLastVideo(context: Context, path: String, title: String, position: Long) {
        getPrefs(context).edit()
            .putString(KEY_LAST_VIDEO_PATH, path)
            .putString(KEY_LAST_VIDEO_TITLE, title)
            .putLong(KEY_LAST_VIDEO_POSITION, position.coerceAtLeast(0L))
            .apply()
    }

    fun getPlaybackPosition(context: Context, path: String): Long {
        return getPrefs(context).getLong(playbackPositionKey(path), 0L)
    }

    fun setPlaybackPosition(context: Context, path: String, position: Long) {
        getPrefs(context).edit()
            .putLong(playbackPositionKey(path), position.coerceAtLeast(0L))
            .apply()
    }

    fun clearPlaybackPosition(context: Context, path: String) {
        getPrefs(context).edit()
            .remove(playbackPositionKey(path))
            .apply()
    }

    private fun playbackPositionKey(path: String): String {
        return "$KEY_PLAYBACK_POSITION_PREFIX$path"
    }
}
