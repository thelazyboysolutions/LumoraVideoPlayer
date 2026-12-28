package com.videoplayer.mobile

import android.app.Activity
import android.content.Intent
import android.net.Uri
import android.os.Bundle
import android.widget.ArrayAdapter
import android.widget.Toast
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.appcompat.app.AppCompatDelegate
import com.videoplayer.mobile.databinding.ActivitySettingsBinding

class SettingsActivity : AppCompatActivity() {

    private lateinit var binding: ActivitySettingsBinding

    private val directoryPicker = registerForActivityResult(
        ActivityResultContracts.OpenDocumentTree()
    ) { uri: Uri? ->
        uri?.let {
            contentResolver.takePersistableUriPermission(
                it,
                Intent.FLAG_GRANT_READ_URI_PERMISSION
            )
            AppPreferences.setScanDirectory(this, it.toString())
            updateDirectoryDisplay()
            Toast.makeText(this, "Directory updated", Toast.LENGTH_SHORT).show()
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        // Apply theme before setContentView
        applyTheme()
        
        super.onCreate(savedInstanceState)
        binding = ActivitySettingsBinding.inflate(layoutInflater)
        setContentView(binding.root)

        setupToolbar()
        setupAppearanceSettings()
        setupPlaybackSettings()
        setupGestureSettings()
        setupDirectorySettings()
    }

    private fun applyTheme() {
        if (AppPreferences.isDarkMode(this)) {
            AppCompatDelegate.setDefaultNightMode(AppCompatDelegate.MODE_NIGHT_YES)
        } else {
            AppCompatDelegate.setDefaultNightMode(AppCompatDelegate.MODE_NIGHT_NO)
        }
    }

    private fun setupToolbar() {
        binding.toolbar.setNavigationOnClickListener {
            onBackPressedDispatcher.onBackPressed()
        }
    }

    private fun setupAppearanceSettings() {
        // Dark Mode Switch
        binding.switchDarkMode.isChecked = AppPreferences.isDarkMode(this)
        binding.switchDarkMode.setOnCheckedChangeListener { _, isChecked ->
            AppPreferences.setDarkMode(this, isChecked)
            if (isChecked) {
                AppCompatDelegate.setDefaultNightMode(AppCompatDelegate.MODE_NIGHT_YES)
            } else {
                AppCompatDelegate.setDefaultNightMode(AppCompatDelegate.MODE_NIGHT_NO)
            }
        }
    }

    private fun setupPlaybackSettings() {
        // Fast Forward Time Spinner
        val fastForwardOptions = arrayOf("5 seconds", "10 seconds", "15 seconds", "30 seconds")
        val fastForwardValues = intArrayOf(5, 10, 15, 30)
        
        val adapter = ArrayAdapter(this, android.R.layout.simple_spinner_item, fastForwardOptions)
        adapter.setDropDownViewResource(android.R.layout.simple_spinner_dropdown_item)
        binding.spinnerFastForward.adapter = adapter
        
        val currentFfTime = AppPreferences.getFastForwardTime(this)
        val currentIndex = fastForwardValues.indexOf(currentFfTime).takeIf { it >= 0 } ?: 1
        binding.spinnerFastForward.setSelection(currentIndex)
        
        binding.spinnerFastForward.setOnItemSelectedListener(object : android.widget.AdapterView.OnItemSelectedListener {
            override fun onItemSelected(parent: android.widget.AdapterView<*>?, view: android.view.View?, position: Int, id: Long) {
                AppPreferences.setFastForwardTime(this@SettingsActivity, fastForwardValues[position])
            }
            override fun onNothingSelected(parent: android.widget.AdapterView<*>?) {}
        })

        // Playback Speed Spinner
        val speedOptions = arrayOf("0.5x", "0.75x", "1.0x (Normal)", "1.25x", "1.5x", "2.0x")
        val speedValues = floatArrayOf(0.5f, 0.75f, 1.0f, 1.25f, 1.5f, 2.0f)
        
        val speedAdapter = ArrayAdapter(this, android.R.layout.simple_spinner_item, speedOptions)
        speedAdapter.setDropDownViewResource(android.R.layout.simple_spinner_dropdown_item)
        binding.spinnerPlaybackSpeed.adapter = speedAdapter
        
        val currentSpeed = AppPreferences.getDefaultPlaybackSpeed(this)
        val speedIndex = speedValues.indexOfFirst { it == currentSpeed }.takeIf { it >= 0 } ?: 2
        binding.spinnerPlaybackSpeed.setSelection(speedIndex)
        
        binding.spinnerPlaybackSpeed.setOnItemSelectedListener(object : android.widget.AdapterView.OnItemSelectedListener {
            override fun onItemSelected(parent: android.widget.AdapterView<*>?, view: android.view.View?, position: Int, id: Long) {
                AppPreferences.setDefaultPlaybackSpeed(this@SettingsActivity, speedValues[position])
            }
            override fun onNothingSelected(parent: android.widget.AdapterView<*>?) {}
        })

        // PIP Mode
        binding.switchPipMode.isChecked = AppPreferences.isPipEnabled(this)
        binding.switchPipMode.setOnCheckedChangeListener { _, isChecked ->
            AppPreferences.setPipEnabled(this, isChecked)
            updatePipSubOptions(isChecked)
        }
        
        // Auto PIP on Close
        binding.switchAutoPipOnClose.isChecked = AppPreferences.isAutoPipOnCloseEnabled(this)
        binding.switchAutoPipOnClose.setOnCheckedChangeListener { _, isChecked ->
            AppPreferences.setAutoPipOnCloseEnabled(this, isChecked)
        }
        
        updatePipSubOptions(AppPreferences.isPipEnabled(this))

        // Auto Play Next
        binding.switchAutoPlayNext.isChecked = AppPreferences.isAutoPlayNextEnabled(this)
        binding.switchAutoPlayNext.setOnCheckedChangeListener { _, isChecked ->
            AppPreferences.setAutoPlayNextEnabled(this, isChecked)
        }

        // Remember Position
        binding.switchRememberPosition.isChecked = AppPreferences.isRememberPositionEnabled(this)
        binding.switchRememberPosition.setOnCheckedChangeListener { _, isChecked ->
            AppPreferences.setRememberPositionEnabled(this, isChecked)
        }
        
        // Default Landscape
        binding.switchDefaultLandscape.isChecked = AppPreferences.isDefaultLandscapeEnabled(this)
        binding.switchDefaultLandscape.setOnCheckedChangeListener { _, isChecked ->
            AppPreferences.setDefaultLandscapeEnabled(this, isChecked)
        }
        
        // Video Scale Mode Spinner
        val scaleModeOptions = arrayOf("Fit Screen", "Fill Screen", "Zoom / Crop")
        val scaleModeAdapter = ArrayAdapter(this, android.R.layout.simple_spinner_item, scaleModeOptions)
        scaleModeAdapter.setDropDownViewResource(android.R.layout.simple_spinner_dropdown_item)
        binding.spinnerScaleMode.adapter = scaleModeAdapter
        binding.spinnerScaleMode.setSelection(
            AppPreferences.getVideoScaleMode(this).coerceIn(0, scaleModeOptions.lastIndex)
        )
        
        binding.spinnerScaleMode.setOnItemSelectedListener(object : android.widget.AdapterView.OnItemSelectedListener {
            override fun onItemSelected(parent: android.widget.AdapterView<*>?, view: android.view.View?, position: Int, id: Long) {
                AppPreferences.setVideoScaleMode(this@SettingsActivity, position)
            }
            override fun onNothingSelected(parent: android.widget.AdapterView<*>?) {}
        })
    }
    
    private fun updatePipSubOptions(enabled: Boolean) {
        binding.switchAutoPipOnClose.isEnabled = enabled
        binding.layoutAutoPipOnClose.alpha = if (enabled) 1.0f else 0.5f
    }

    private fun setupGestureSettings() {
        // Gesture Control Master Switch
        binding.switchGestureControl.isChecked = AppPreferences.isGestureControlEnabled(this)
        binding.switchGestureControl.setOnCheckedChangeListener { _, isChecked ->
            AppPreferences.setGestureControlEnabled(this, isChecked)
            updateGestureSubOptions(isChecked)
        }

        // Double Tap Seek
        binding.switchDoubleTapSeek.isChecked = AppPreferences.isDoubleTapSeekEnabled(this)
        binding.switchDoubleTapSeek.setOnCheckedChangeListener { _, isChecked ->
            AppPreferences.setDoubleTapSeekEnabled(this, isChecked)
        }

        // Swipe Brightness
        binding.switchSwipeBrightness.isChecked = AppPreferences.isSwipeBrightnessEnabled(this)
        binding.switchSwipeBrightness.setOnCheckedChangeListener { _, isChecked ->
            AppPreferences.setSwipeBrightnessEnabled(this, isChecked)
        }

        // Swipe Volume
        binding.switchSwipeVolume.isChecked = AppPreferences.isSwipeVolumeEnabled(this)
        binding.switchSwipeVolume.setOnCheckedChangeListener { _, isChecked ->
            AppPreferences.setSwipeVolumeEnabled(this, isChecked)
        }
        
        // Pinch to Fit/Fill
        binding.switchPinchToFit.isChecked = AppPreferences.isPinchToFitEnabled(this)
        binding.switchPinchToFit.setOnCheckedChangeListener { _, isChecked ->
            AppPreferences.setPinchToFitEnabled(this, isChecked)
        }

        updateGestureSubOptions(AppPreferences.isGestureControlEnabled(this))
    }

    private fun updateGestureSubOptions(enabled: Boolean) {
        binding.switchDoubleTapSeek.isEnabled = enabled
        binding.switchSwipeBrightness.isEnabled = enabled
        binding.switchSwipeVolume.isEnabled = enabled
        binding.switchPinchToFit.isEnabled = enabled
        
        val alpha = if (enabled) 1.0f else 0.5f
        binding.layoutDoubleTapSeek.alpha = alpha
        binding.layoutSwipeBrightness.alpha = alpha
        binding.layoutSwipeVolume.alpha = alpha
        binding.layoutPinchToFit.alpha = alpha
    }

    private fun setupDirectorySettings() {
        updateDirectoryDisplay()
        
        binding.btnChooseDirectory.setOnClickListener {
            directoryPicker.launch(null)
        }

        binding.btnResetDirectory.setOnClickListener {
            AppPreferences.setScanDirectory(this, "")
            updateDirectoryDisplay()
            Toast.makeText(this, "Reset to scan all videos", Toast.LENGTH_SHORT).show()
        }
    }

    private fun updateDirectoryDisplay() {
        val directory = AppPreferences.getScanDirectory(this)
        binding.textCurrentDirectory.text = if (directory.isEmpty()) {
            "All Videos (Default)"
        } else {
            Uri.parse(directory).lastPathSegment ?: directory
        }
    }

    @Deprecated("Deprecated in Java")
    override fun onBackPressed() {
        setResult(Activity.RESULT_OK)
        super.onBackPressed()
    }

    companion object {
        const val REQUEST_CODE = 1001
    }
}
