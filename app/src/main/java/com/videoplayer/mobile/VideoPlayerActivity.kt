package com.videoplayer.mobile

import android.app.PictureInPictureParams
import android.app.Dialog
import android.content.Context
import android.content.Intent
import android.content.pm.ActivityInfo
import android.content.res.Configuration
import android.content.res.ColorStateList
import android.graphics.Color
import android.graphics.drawable.ColorDrawable
import android.media.AudioManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.text.TextUtils
import android.view.Gravity
import android.util.Rational
import android.view.GestureDetector
import android.view.MotionEvent
import android.view.ScaleGestureDetector
import android.view.View
import android.view.ViewGroup
import android.view.Window
import android.view.WindowManager
import android.widget.ImageButton
import android.widget.LinearLayout
import android.widget.TextView
import android.widget.PopupMenu
import android.widget.RadioButton
import android.widget.RadioGroup
import android.widget.ScrollView
import android.widget.Toast
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.ContextCompat
import androidx.core.view.GestureDetectorCompat
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import androidx.core.widget.CompoundButtonCompat
import androidx.media3.common.C
import androidx.media3.common.MediaItem
import androidx.media3.common.PlaybackException
import androidx.media3.common.Player
import androidx.media3.common.TrackSelectionOverride
import androidx.media3.common.Tracks
import androidx.media3.exoplayer.DefaultRenderersFactory
import androidx.media3.exoplayer.ExoPlayer
import androidx.media3.ui.AspectRatioFrameLayout
import com.google.android.material.card.MaterialCardView
import com.videoplayer.mobile.databinding.ActivityVideoPlayerBinding
import java.util.Locale
import kotlin.math.abs
import kotlin.math.roundToInt

@androidx.annotation.OptIn(androidx.media3.common.util.UnstableApi::class)
class VideoPlayerActivity : AppCompatActivity() {

    companion object {
        const val EXTRA_VIDEO_PATH = "extra_video_path"
        const val EXTRA_VIDEO_TITLE = "extra_video_title"
        const val SCALE_MODE_FIT = 0
        const val SCALE_MODE_FILL = 1
        const val SCALE_MODE_ZOOM = 2
        private const val HORIZONTAL_SEEK_RANGE_MS = 120_000L
        private const val RESUME_MIN_POSITION_MS = 1_500L
        private const val RESUME_END_CLEAR_THRESHOLD_MS = 5_000L
    }

    private enum class GestureMode {
        NONE,
        VOLUME,
        BRIGHTNESS,
        SEEK
    }

    private lateinit var binding: ActivityVideoPlayerBinding
    private var player: ExoPlayer? = null
    private var videoPath: String? = null
    private var videoTitle: String? = null
    private var playWhenReady = true
    private var playbackPosition = 0L
    private var isFullscreen = true
    private var openingSettings = false
    private var currentScaleMode = SCALE_MODE_FIT
    
    // Gesture control
    private lateinit var gestureDetector: GestureDetectorCompat
    private lateinit var scaleGestureDetector: ScaleGestureDetector
    private lateinit var audioManager: AudioManager
    private var maxVolume = 0
    private var currentVolume = 0
    private var screenBrightness = 0.5f
    private var activeGestureMode = GestureMode.NONE
    private var gestureStartVolume = 0
    private var gestureStartBrightness = 0.5f
    private var gestureStartPosition = 0L

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        binding = ActivityVideoPlayerBinding.inflate(layoutInflater)
        setContentView(binding.root)
        setupPlayerWindow()

        videoPath = intent.getStringExtra(EXTRA_VIDEO_PATH)
        videoTitle = intent.getStringExtra(EXTRA_VIDEO_TITLE)
        restorePlaybackState(savedInstanceState)

        audioManager = getSystemService(Context.AUDIO_SERVICE) as AudioManager
        maxVolume = audioManager.getStreamMaxVolume(AudioManager.STREAM_MUSIC)
        currentVolume = audioManager.getStreamVolume(AudioManager.STREAM_MUSIC)
        
        // Set default orientation to landscape if enabled
        if (AppPreferences.isDefaultLandscapeEnabled(this)) {
            requestedOrientation = ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE
        }
        
        // Load saved scale mode
        currentScaleMode = AppPreferences.getVideoScaleMode(this)

        setupUI()
        setupPinchGesture()
        setupGestureControls()
    }

    private fun restorePlaybackState(savedInstanceState: Bundle?) {
        if (savedInstanceState != null) {
            playbackPosition = savedInstanceState.getLong("playback_position", 0L)
            playWhenReady = savedInstanceState.getBoolean("play_when_ready", true)
            return
        }

        val path = videoPath ?: return
        playbackPosition = if (AppPreferences.isRememberPositionEnabled(this)) {
            AppPreferences.getPlaybackPosition(this, path)
        } else {
            0L
        }
        AppPreferences.setLastVideo(this, path, videoTitle ?: "Video", playbackPosition)
    }

    private fun setupPlayerWindow() {
        window.statusBarColor = Color.TRANSPARENT
        window.navigationBarColor = Color.TRANSPARENT
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
            window.attributes = window.attributes.apply {
                layoutInDisplayCutoutMode =
                    WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
            }
        }
        hideSystemUI()
        binding.root.post { hideSystemUI() }
    }

    private fun setupUI() {
        // Set video title
        binding.playerView.findViewById<TextView>(R.id.video_title)?.text = videoTitle ?: "Video"

        // Back button
        binding.playerView.findViewById<ImageButton>(R.id.btn_back)?.setOnClickListener {
            finish()
        }

        // Fullscreen toggle
        binding.playerView.findViewById<ImageButton>(R.id.btn_fullscreen)?.setOnClickListener {
            toggleFullscreen()
        }

        // Audio and Subtitle track selection (Stubs for implementation)
        binding.playerView.findViewById<ImageButton>(R.id.btn_audio)?.setOnClickListener {
            showTrackSelectionMenu(it, C.TRACK_TYPE_AUDIO)
        }
        binding.playerView.findViewById<ImageButton>(R.id.btn_subtitle)?.setOnClickListener {
            showTrackSelectionMenu(it, C.TRACK_TYPE_TEXT)
        }

        // Settings button in player
        binding.playerView.findViewById<ImageButton>(R.id.btn_settings_player)?.setOnClickListener {
            openSettings()
        }

        // Playback Speed Selection
        val btnSpeed = binding.playerView.findViewById<TextView>(R.id.btn_speed)
        btnSpeed?.text = "${AppPreferences.getDefaultPlaybackSpeed(this)}x"
        btnSpeed?.setOnClickListener {
            showSpeedSelectionMenu(it)
        }

        // Scale Mode cycling
        binding.playerView.findViewById<ImageButton>(R.id.btn_scale_mode)?.setOnClickListener {
            cycleScaleMode()
        }

        // PIP button: manual PiP stays visible on supported devices; auto-PiP is controlled separately in settings.
        binding.playerView.findViewById<ImageButton>(R.id.btn_pip)?.apply {
            if (isPipSupported()) {
                visibility = View.VISIBLE
                setOnClickListener { enterPipMode() }
            } else {
                visibility = View.GONE
            }
        }
    }

    private fun setupGestureControls() {
        if (!AppPreferences.isGestureControlEnabled(this)) return

        gestureDetector = GestureDetectorCompat(this, object : GestureDetector.SimpleOnGestureListener() {
            override fun onDown(e: MotionEvent): Boolean {
                val screenWidth = binding.playerView.width
                activeGestureMode = GestureMode.NONE
                gestureStartVolume = audioManager.getStreamVolume(AudioManager.STREAM_MUSIC)
                currentVolume = gestureStartVolume
                gestureStartBrightness = window.attributes.screenBrightness
                    .takeIf { it >= 0f }
                    ?: screenBrightness
                gestureStartPosition = player?.currentPosition ?: 0L

                val isRightSide = e.x > screenWidth / 2
                if (isRightSide && !AppPreferences.isSwipeVolumeEnabled(this@VideoPlayerActivity)) {
                    activeGestureMode = GestureMode.NONE
                }
                return true
            }

            override fun onScroll(e1: MotionEvent?, e2: MotionEvent, distanceX: Float, distanceY: Float): Boolean {
                if (e1 == null) return false
                
                val deltaX = e2.x - e1.x
                val deltaY = e1.y - e2.y
                val screenWidth = binding.playerView.width.coerceAtLeast(1)
                val screenHeight = binding.playerView.height

                if (activeGestureMode == GestureMode.NONE) {
                    if (abs(deltaX) < gestureThresholdPx() && abs(deltaY) < gestureThresholdPx()) {
                        return false
                    }

                    activeGestureMode = if (abs(deltaX) > abs(deltaY)) {
                        GestureMode.SEEK
                    } else if (e1.x > screenWidth / 2 && AppPreferences.isSwipeVolumeEnabled(this@VideoPlayerActivity)) {
                        GestureMode.VOLUME
                    } else if (AppPreferences.isSwipeBrightnessEnabled(this@VideoPlayerActivity)) {
                        GestureMode.BRIGHTNESS
                    } else {
                        GestureMode.NONE
                    }
                }

                when (activeGestureMode) {
                    GestureMode.SEEK -> seekByHorizontalSwipe(deltaX / screenWidth)
                    GestureMode.VOLUME -> adjustVolumeFromGesture(deltaY / screenHeight)
                    GestureMode.BRIGHTNESS -> adjustBrightnessFromGesture(deltaY / screenHeight)
                    GestureMode.NONE -> return false
                }

                if (activeGestureMode == GestureMode.SEEK) {
                    binding.playerView.hideController()
                }
                return true
            }

            override fun onFling(e1: MotionEvent?, e2: MotionEvent, velocityX: Float, velocityY: Float): Boolean {
                if (activeGestureMode == GestureMode.SEEK) {
                    return true
                }
                return false
            }

            override fun onDoubleTap(e: MotionEvent): Boolean {
                if (!AppPreferences.isDoubleTapSeekEnabled(this@VideoPlayerActivity)) return false
                
                val screenWidth = binding.playerView.width
                val seekTime = AppPreferences.getFastForwardTime(this@VideoPlayerActivity) * 1000L
                
                player?.let { exoPlayer ->
                    if (e.x > screenWidth / 2) {
                        // Forward
                        exoPlayer.seekTo(exoPlayer.currentPosition + seekTime)
                        showSeekIndicator("+${seekTime / 1000}s")
                    } else {
                        // Rewind
                        exoPlayer.seekTo(maxOf(0, exoPlayer.currentPosition - seekTime))
                        showSeekIndicator("-${seekTime / 1000}s")
                    }
                }
                return true
            }

            override fun onSingleTapConfirmed(e: MotionEvent): Boolean {
                // Toggle controls visibility
                return false
            }
        })

        binding.playerView.setOnTouchListener { _, event ->
            scaleGestureDetector.onTouchEvent(event)
            val handled = if (!scaleGestureDetector.isInProgress) {
                gestureDetector.onTouchEvent(event)
            } else {
                false
            }

            if (event.actionMasked == MotionEvent.ACTION_UP || event.actionMasked == MotionEvent.ACTION_CANCEL) {
                activeGestureMode = GestureMode.NONE
            }

            handled && activeGestureMode != GestureMode.NONE
        }
    }

    private fun gestureThresholdPx(): Float {
        return 24f * resources.displayMetrics.density
    }

    private fun openSettings() {
        openingSettings = true
        binding.playerView.hideController()
        startActivity(Intent(this, SettingsActivity::class.java))
    }

    private fun seekByHorizontalSwipe(deltaFraction: Float) {
        player?.let { exoPlayer ->
            val duration = exoPlayer.duration.takeIf { it > 0 }
            val seekOffset = (deltaFraction * HORIZONTAL_SEEK_RANGE_MS).toLong()
            val targetPosition = if (duration != null) {
                (gestureStartPosition + seekOffset).coerceIn(0L, duration)
            } else {
                maxOf(0L, gestureStartPosition + seekOffset)
            }

            exoPlayer.seekTo(targetPosition)
            showSeekPreview(targetPosition, targetPosition - gestureStartPosition)
        }
    }

    private fun showSeekPreview(positionMs: Long, offsetMs: Long) {
        val direction = if (offsetMs >= 0L) "+" else "-"
        val text = "$direction${formatDuration(abs(offsetMs))}  ${formatDuration(positionMs)}"
        showSeekIndicator(text)
    }

    private fun formatDuration(durationMs: Long): String {
        val totalSeconds = (durationMs / 1000).coerceAtLeast(0L)
        val hours = totalSeconds / 3600
        val minutes = (totalSeconds % 3600) / 60
        val seconds = totalSeconds % 60
        return if (hours > 0) {
            "$hours:${minutes.toString().padStart(2, '0')}:${seconds.toString().padStart(2, '0')}"
        } else {
            "$minutes:${seconds.toString().padStart(2, '0')}"
        }
    }
    
    private fun setupPinchGesture() {
        scaleGestureDetector = ScaleGestureDetector(this, object : ScaleGestureDetector.SimpleOnScaleGestureListener() {
            private var scaleFactor = 1f
            
            override fun onScaleBegin(detector: ScaleGestureDetector): Boolean {
                if (!AppPreferences.isPinchToFitEnabled(this@VideoPlayerActivity)) return false
                scaleFactor = 1f
                return true
            }
            
            override fun onScale(detector: ScaleGestureDetector): Boolean {
                scaleFactor *= detector.scaleFactor
                return true
            }
            
            override fun onScaleEnd(detector: ScaleGestureDetector) {
                // Pinch in (zoom out) = fit, Pinch out (zoom in) = fill
                if (scaleFactor < 0.9f) {
                    // Pinch in - fit mode
                    setScaleMode(SCALE_MODE_FIT)
                } else if (scaleFactor > 1.1f) {
                    // Pinch out - fill mode
                    setScaleMode(SCALE_MODE_FILL)
                }
            }
        })
    }

    private data class TrackOption(
        val group: Tracks.Group,
        val trackIndex: Int,
        val title: String
    )

    private data class TrackDialogOption(
        val id: Int,
        val title: String,
        val group: Tracks.Group? = null,
        val trackIndex: Int = -1,
        val isOffOption: Boolean = false,
        val isSelected: Boolean = false
    )

    private fun showTrackSelectionMenu(anchor: View, trackType: Int) {
        val exoPlayer = player ?: return

        val title = if (trackType == C.TRACK_TYPE_AUDIO) "Audio track" else "Subtitles"
        val options = buildTrackDialogOptions(exoPlayer, trackType)
        showTrackSelectionDialog(title, options, trackType, exoPlayer)
    }

    private fun buildTrackDialogOptions(exoPlayer: ExoPlayer, trackType: Int): List<TrackDialogOption> {
        val trackOptions = getTrackOptions(exoPlayer.currentTracks, trackType)
        val options = mutableListOf<TrackDialogOption>()
        val hasSelectedTrack = trackOptions.any { it.group.isTrackSelected(it.trackIndex) }

        if (trackType == C.TRACK_TYPE_TEXT) {
            options.add(
                TrackDialogOption(
                    id = View.generateViewId(),
                    title = "Subtitles off",
                    isOffOption = true,
                    isSelected = !hasSelectedTrack
                )
            )
        }

        trackOptions.forEach { option ->
            options.add(
                TrackDialogOption(
                    id = View.generateViewId(),
                    title = option.title,
                    group = option.group,
                    trackIndex = option.trackIndex,
                    isSelected = option.group.isTrackSelected(option.trackIndex)
                )
            )
        }

        return options
    }

    private fun showTrackSelectionDialog(
        title: String,
        options: List<TrackDialogOption>,
        trackType: Int,
        exoPlayer: ExoPlayer
    ) {
        val dialog = Dialog(this)
        dialog.requestWindowFeature(Window.FEATURE_NO_TITLE)
        dialog.setCanceledOnTouchOutside(true)
        dialog.setContentView(createTrackSelectionDialogContent(title, options, trackType, exoPlayer, dialog))
        dialog.setOnDismissListener { hideSystemUI() }
        dialog.show()

        dialog.window?.let { window ->
            window.setBackgroundDrawable(ColorDrawable(Color.TRANSPARENT))
            window.addFlags(WindowManager.LayoutParams.FLAG_DIM_BEHIND)
            window.setGravity(Gravity.BOTTOM or Gravity.CENTER_HORIZONTAL)
            window.setLayout(trackDialogWidthPx(), ViewGroup.LayoutParams.WRAP_CONTENT)

            val attributes = window.attributes
            attributes.dimAmount = 0.28f
            attributes.y = dp(64)
            window.attributes = attributes
        }
    }

    private fun createTrackSelectionDialogContent(
        title: String,
        options: List<TrackDialogOption>,
        trackType: Int,
        exoPlayer: ExoPlayer,
        dialog: Dialog
    ): View {
        val card = MaterialCardView(this).apply {
            radius = dp(24).toFloat()
            cardElevation = dp(10).toFloat()
            setCardBackgroundColor(ContextCompat.getColor(this@VideoPlayerActivity, R.color.card))
            layoutParams = ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            )
        }

        val container = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(20), dp(16), dp(20), dp(16))
        }

        container.addView(TextView(this).apply {
            text = title
            setTextColor(ContextCompat.getColor(this@VideoPlayerActivity, R.color.text_primary))
            textSize = 18f
            typeface = android.graphics.Typeface.DEFAULT_BOLD
            layoutParams = LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            ).apply {
                bottomMargin = dp(8)
            }
        })

        if (options.isEmpty()) {
            container.addView(TextView(this).apply {
                text = if (trackType == C.TRACK_TYPE_AUDIO) {
                    "No selectable audio tracks"
                } else {
                    "No subtitle tracks"
                }
                setTextColor(ContextCompat.getColor(this@VideoPlayerActivity, R.color.text_secondary))
                textSize = 15f
                setPadding(0, dp(8), 0, dp(8))
            })
        } else {
            val radioGroup = RadioGroup(this).apply {
                orientation = RadioGroup.VERTICAL
            }

            options.forEach { option ->
                radioGroup.addView(RadioButton(this).apply {
                    id = option.id
                    text = option.title
                    setTextColor(ContextCompat.getColor(this@VideoPlayerActivity, R.color.text_primary))
                    textSize = 15f
                    maxLines = 2
                    ellipsize = TextUtils.TruncateAt.END
                    gravity = Gravity.CENTER_VERTICAL
                    minHeight = dp(48)
                    setPadding(0, 0, 0, 0)
                    CompoundButtonCompat.setButtonTintList(this, trackRadioTint())
                    layoutParams = RadioGroup.LayoutParams(
                        ViewGroup.LayoutParams.MATCH_PARENT,
                        ViewGroup.LayoutParams.WRAP_CONTENT
                    )
                })
            }

            options.firstOrNull { it.isSelected }?.let { selected ->
                radioGroup.check(selected.id)
            }

            radioGroup.setOnCheckedChangeListener { _, checkedId ->
                val selectedOption = options.firstOrNull { it.id == checkedId } ?: return@setOnCheckedChangeListener
                applyTrackSelection(exoPlayer, trackType, selectedOption)
                dialog.dismiss()
            }

            val scrollView = ScrollView(this).apply {
                isFillViewport = false
                addView(radioGroup)
                layoutParams = LinearLayout.LayoutParams(
                    ViewGroup.LayoutParams.MATCH_PARENT,
                    ViewGroup.LayoutParams.WRAP_CONTENT
                )
            }
            container.addView(scrollView)
        }

        card.addView(container)
        return card
    }

    private fun applyTrackSelection(exoPlayer: ExoPlayer, trackType: Int, option: TrackDialogOption) {
        exoPlayer.trackSelectionParameters = if (option.isOffOption) {
            exoPlayer.trackSelectionParameters
                .buildUpon()
                .clearOverridesOfType(C.TRACK_TYPE_TEXT)
                .setTrackTypeDisabled(C.TRACK_TYPE_TEXT, true)
                .build()
        } else {
            val group = option.group ?: return
            exoPlayer.trackSelectionParameters
                .buildUpon()
                .clearOverridesOfType(trackType)
                .setTrackTypeDisabled(trackType, false)
                .setOverrideForType(
                    TrackSelectionOverride(group.mediaTrackGroup, option.trackIndex)
                )
                .build()
        }
    }

    private fun trackRadioTint(): ColorStateList {
        return ColorStateList(
            arrayOf(
                intArrayOf(android.R.attr.state_checked),
                intArrayOf(-android.R.attr.state_checked)
            ),
            intArrayOf(
                ContextCompat.getColor(this, R.color.primary),
                ContextCompat.getColor(this, R.color.text_secondary)
            )
        )
    }

    private fun trackDialogWidthPx(): Int {
        return minOf(resources.displayMetrics.widthPixels - dp(48), dp(460)).coerceAtLeast(dp(280))
    }

    private fun dp(value: Int): Int {
        return (value * resources.displayMetrics.density).roundToInt()
    }

    private fun getTrackOptions(tracks: Tracks, trackType: Int): List<TrackOption> {
        return tracks.groups
            .filter { group -> group.type == trackType && group.isSupported }
            .flatMap { group ->
                (0 until group.length)
                    .filter { trackIndex -> group.isTrackSupported(trackIndex) }
                    .map { trackIndex ->
                        TrackOption(group, trackIndex, buildTrackLabel(group, trackIndex, trackType))
                    }
            }
    }

    private fun buildTrackLabel(group: Tracks.Group, trackIndex: Int, trackType: Int): String {
        val format = group.getTrackFormat(trackIndex)
        val parts = mutableListOf<String>()

        format.label?.takeIf { it.isNotBlank() }?.let { parts.add(it) }
        format.language?.takeIf { it.isNotBlank() && it != C.LANGUAGE_UNDETERMINED }?.let {
            parts.add(it.uppercase(Locale.US))
        }

        if (trackType == C.TRACK_TYPE_AUDIO && format.channelCount > 0) {
            parts.add("${format.channelCount}ch")
        }

        if (parts.isEmpty()) {
            parts.add(if (trackType == C.TRACK_TYPE_AUDIO) "Audio" else "Subtitle")
            parts.add("Track ${trackIndex + 1}")
        }

        return parts.joinToString(" - ")
    }
    
    private fun showSpeedSelectionMenu(view: View) {
        val popup = PopupMenu(this, view)
        val speeds = listOf(0.5f, 0.75f, 1.0f, 1.25f, 1.5f, 2.0f)
        
        speeds.forEach { speed ->
            popup.menu.add("${speed}x").setOnMenuItemClickListener {
                player?.setPlaybackSpeed(speed)
                (view as? TextView)?.text = "${speed}x"
                true
            }
        }
        popup.show()
    }

    private fun cycleScaleMode() {
        val nextMode = (currentScaleMode + 1) % 3
        setScaleMode(nextMode)
    }

    private fun setScaleMode(mode: Int) {
        currentScaleMode = mode
        AppPreferences.setVideoScaleMode(this, mode)
        
        binding.playerView.resizeMode = when (mode) {
            SCALE_MODE_FILL -> AspectRatioFrameLayout.RESIZE_MODE_ZOOM
            SCALE_MODE_ZOOM -> AspectRatioFrameLayout.RESIZE_MODE_ZOOM
            else -> AspectRatioFrameLayout.RESIZE_MODE_FIT
        }
        
        val modeText = when(mode) {
            SCALE_MODE_FILL -> "Fill Screen"
            SCALE_MODE_ZOOM -> "Zoom / Crop"
            else -> "Fit Screen"
        }
        showScaleModeIndicator(modeText)
    }
    
    private fun showScaleModeIndicator(text: String) {
        binding.gestureIndicator.text = text
        binding.gestureIndicator.visibility = View.VISIBLE
        binding.gestureIndicator.alpha = 1f
        binding.gestureIndicator.removeCallbacks(hideIndicatorRunnable)
        binding.gestureIndicator.postDelayed(hideIndicatorRunnable, 1000)
    }

    private fun adjustVolumeFromGesture(deltaFraction: Float) {
        currentVolume = (gestureStartVolume + (deltaFraction * maxVolume).roundToInt()).coerceIn(0, maxVolume)
        audioManager.setStreamVolume(AudioManager.STREAM_MUSIC, currentVolume, 0)
        showVolumeIndicator(currentVolume * 100 / maxVolume)
    }

    private fun adjustBrightnessFromGesture(deltaFraction: Float) {
        screenBrightness = (gestureStartBrightness + deltaFraction).coerceIn(0.01f, 1f)
        val layoutParams = window.attributes
        layoutParams.screenBrightness = screenBrightness
        window.attributes = layoutParams
        showBrightnessIndicator((screenBrightness * 100).toInt())
    }

    private val hideSeekIndicatorRunnable = Runnable {
        binding.seekIndicator.animate()
            .alpha(0f)
            .setDuration(200)
            .withEndAction { binding.seekIndicator.visibility = View.GONE }
    }

    private fun showSeekIndicator(text: String) {
        binding.seekIndicator.animate().cancel()
        binding.seekIndicator.text = text
        binding.seekIndicator.visibility = View.VISIBLE
        binding.seekIndicator.alpha = 1f
        binding.seekIndicator.removeCallbacks(hideSeekIndicatorRunnable)
        binding.seekIndicator.postDelayed(hideSeekIndicatorRunnable, 700)
    }

    private fun showVolumeIndicator(percent: Int) {
        binding.gestureIndicator.text = "Volume: $percent%"
        binding.gestureIndicator.visibility = View.VISIBLE
        binding.gestureIndicator.alpha = 1f
        binding.gestureIndicator.removeCallbacks(hideIndicatorRunnable)
        binding.gestureIndicator.postDelayed(hideIndicatorRunnable, 1000)
    }

    private fun showBrightnessIndicator(percent: Int) {
        binding.gestureIndicator.text = "Brightness: $percent%"
        binding.gestureIndicator.visibility = View.VISIBLE
        binding.gestureIndicator.alpha = 1f
        binding.gestureIndicator.removeCallbacks(hideIndicatorRunnable)
        binding.gestureIndicator.postDelayed(hideIndicatorRunnable, 1000)
    }

    private val hideIndicatorRunnable = Runnable {
        binding.gestureIndicator.animate()
            .alpha(0f)
            .setDuration(200)
            .withEndAction { binding.gestureIndicator.visibility = View.GONE }
    }

    private fun enterPipMode() {
        if (isPipSupported()) {
            val aspectRatio = Rational(16, 9)
            val pipParams = PictureInPictureParams.Builder()
                .setAspectRatio(aspectRatio)
                .build()
            enterPictureInPictureMode(pipParams)
        } else {
            Toast.makeText(this, "Picture-in-Picture is not supported on this device", Toast.LENGTH_SHORT).show()
        }
    }

    private fun isPipSupported(): Boolean {
        return Build.VERSION.SDK_INT >= Build.VERSION_CODES.O &&
            packageManager.hasSystemFeature(android.content.pm.PackageManager.FEATURE_PICTURE_IN_PICTURE)
    }

    override fun onUserLeaveHint() {
        super.onUserLeaveHint()
        // Enter PIP when user presses home button while video is playing.
        if (!openingSettings && shouldEnterPipMode()) {
            enterPipMode()
        }
    }
    
    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        // Enter PIP when back is pressed if enabled.
        if (shouldEnterPipMode() && AppPreferences.isAutoPipOnCloseEnabled(this)) {
            enterPipMode()
        } else {
            super.onBackPressed()
        }
    }
    
    private fun shouldEnterPipMode(): Boolean {
        return AppPreferences.isPipEnabled(this) && 
               AppPreferences.isAutoPipOnCloseEnabled(this) && 
               player?.isPlaying == true &&
               isPipSupported()
    }

    override fun onPictureInPictureModeChanged(isInPictureInPictureMode: Boolean, newConfig: Configuration) {
        super.onPictureInPictureModeChanged(isInPictureInPictureMode, newConfig)
        if (isInPictureInPictureMode) {
            // Hide controls in PIP mode
            binding.playerView.useController = false
        } else {
            binding.playerView.useController = true
        }
    }

    private fun toggleFullscreen() {
        isFullscreen = !isFullscreen
        if (isFullscreen) {
            hideSystemUI()
        } else {
            showSystemUI()
        }
    }

    private fun toggleRotation() {
        requestedOrientation = if (requestedOrientation == ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE) {
            ActivityInfo.SCREEN_ORIENTATION_PORTRAIT
        } else {
            ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE
        }
    }

    private fun hideSystemUI() {
        WindowCompat.setDecorFitsSystemWindows(window, false)
        WindowInsetsControllerCompat(window, binding.root).let { controller ->
            controller.hide(WindowInsetsCompat.Type.systemBars())
            controller.systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        }
    }

    private fun showSystemUI() {
        WindowCompat.setDecorFitsSystemWindows(window, true)
        WindowInsetsControllerCompat(window, binding.root).show(WindowInsetsCompat.Type.systemBars())
    }

    override fun onStart() {
        super.onStart()
        initializePlayer()
    }

    override fun onResume() {
        super.onResume()
        openingSettings = false
        if (!isInPictureInPictureMode) {
            hideSystemUI()
        }
        if (player == null) {
            initializePlayer()
        }
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus && !isInPictureInPictureMode) {
            hideSystemUI()
        }
    }

    override fun onPause() {
        super.onPause()
        if (!isInPictureInPictureMode) {
            releasePlayer()
        }
    }

    override fun onStop() {
        super.onStop()
        releasePlayer()
    }

    private fun initializePlayer() {
        if (videoPath == null) {
            finish()
            return
        }

        // Use DefaultRenderersFactory with extension renderer mode for better codec support
        val renderersFactory = DefaultRenderersFactory(this)
            .setExtensionRendererMode(DefaultRenderersFactory.EXTENSION_RENDERER_MODE_PREFER)

        player = ExoPlayer.Builder(this, renderersFactory)
            .build()
            .also { exoPlayer ->
                binding.playerView.player = exoPlayer
                
                // Apply saved scale mode
                binding.playerView.resizeMode = when (currentScaleMode) {
                    SCALE_MODE_FILL -> AspectRatioFrameLayout.RESIZE_MODE_ZOOM
                    else -> AspectRatioFrameLayout.RESIZE_MODE_FIT
                }

                val mediaItem = MediaItem.fromUri(Uri.parse(videoPath))
                exoPlayer.setMediaItem(mediaItem)
                
                // Apply default playback speed
                val defaultSpeed = AppPreferences.getDefaultPlaybackSpeed(this)
                exoPlayer.setPlaybackSpeed(defaultSpeed)

                exoPlayer.playWhenReady = playWhenReady
                exoPlayer.seekTo(playbackPosition)
                exoPlayer.prepare()

                exoPlayer.addListener(object : Player.Listener {
                    override fun onPlaybackStateChanged(playbackState: Int) {
                        when (playbackState) {
                            Player.STATE_BUFFERING -> {
                                binding.progressBar.visibility = View.VISIBLE
                            }
                            Player.STATE_READY -> {
                                binding.progressBar.visibility = View.GONE
                            }
                            Player.STATE_ENDED -> {
                                clearSavedPlaybackPosition()
                            }
                            Player.STATE_IDLE -> {
                                // Player idle
                            }
                        }
                    }

                    override fun onPlayerError(error: PlaybackException) {
                        binding.errorText.visibility = View.VISIBLE
                        binding.errorText.text = "Error: ${error.message}"
                    }
                })
            }
    }

    private fun releasePlayer() {
        player?.let { exoPlayer ->
            playbackPosition = exoPlayer.currentPosition
            playWhenReady = exoPlayer.playWhenReady
            savePlaybackProgress(playbackPosition, exoPlayer.duration)
            exoPlayer.release()
        }
        player = null
    }

    private fun savePlaybackProgress(position: Long, duration: Long) {
        val path = videoPath ?: return
        val title = videoTitle ?: "Video"
        val shouldRemember = AppPreferences.isRememberPositionEnabled(this)
        val resumePosition = if (shouldRemember && shouldKeepResumePosition(position, duration)) {
            position
        } else {
            0L
        }

        AppPreferences.setLastVideo(this, path, title, resumePosition)
        if (resumePosition > 0L) {
            AppPreferences.setPlaybackPosition(this, path, resumePosition)
        } else {
            AppPreferences.clearPlaybackPosition(this, path)
        }
    }

    private fun shouldKeepResumePosition(position: Long, duration: Long): Boolean {
        if (position < RESUME_MIN_POSITION_MS) return false
        return duration == C.TIME_UNSET ||
                duration <= 0L ||
                duration - position > RESUME_END_CLEAR_THRESHOLD_MS
    }

    private fun clearSavedPlaybackPosition() {
        val path = videoPath ?: return
        playbackPosition = 0L
        AppPreferences.setLastVideo(this, path, videoTitle ?: "Video", 0L)
        AppPreferences.clearPlaybackPosition(this, path)
    }

    override fun onSaveInstanceState(outState: Bundle) {
        super.onSaveInstanceState(outState)
        player?.let { exoPlayer ->
            playbackPosition = exoPlayer.currentPosition
            playWhenReady = exoPlayer.playWhenReady
        }
        outState.putLong("playback_position", playbackPosition)
        outState.putBoolean("play_when_ready", playWhenReady)
    }

    override fun onRestoreInstanceState(savedInstanceState: Bundle) {
        super.onRestoreInstanceState(savedInstanceState)
        playbackPosition = savedInstanceState.getLong("playback_position", 0L)
        playWhenReady = savedInstanceState.getBoolean("play_when_ready", true)
    }
}
