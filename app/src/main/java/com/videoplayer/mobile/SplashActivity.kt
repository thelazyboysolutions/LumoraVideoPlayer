package com.videoplayer.mobile

import android.annotation.SuppressLint
import android.content.Intent
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.animation.DecelerateInterpolator
import androidx.appcompat.app.AppCompatActivity
import androidx.appcompat.app.AppCompatDelegate
import com.videoplayer.mobile.databinding.ActivitySplashBinding

@SuppressLint("CustomSplashScreen")
class SplashActivity : AppCompatActivity() {
    
    companion object {
        private const val SPLASH_HOLD = 850L
        private const val ENTER_DURATION = 520L
        private const val EXIT_DURATION = 360L
    }

    private lateinit var binding: ActivitySplashBinding
    
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        
        // Apply theme based on preferences
        AppCompatDelegate.setDefaultNightMode(
            if (AppPreferences.isDarkMode(this)) AppCompatDelegate.MODE_NIGHT_YES
            else AppCompatDelegate.MODE_NIGHT_NO
        )
        
        binding = ActivitySplashBinding.inflate(layoutInflater)
        setContentView(binding.root)
        playSplashAnimation()
    }

    private fun playSplashAnimation() {
        val interpolator = DecelerateInterpolator()

        binding.splashLogo.apply {
            scaleX = 0.82f
            scaleY = 0.82f
            alpha = 0f
            animate()
                .alpha(1f)
                .scaleX(1f)
                .scaleY(1f)
                .setDuration(ENTER_DURATION)
                .setInterpolator(interpolator)
                .start()
        }

        binding.splashTitle.apply {
            translationY = 20f
            alpha = 0f
            animate()
                .alpha(1f)
                .translationY(0f)
                .setStartDelay(120L)
                .setDuration(ENTER_DURATION)
                .setInterpolator(interpolator)
                .start()
        }

        Handler(Looper.getMainLooper()).postDelayed({
            binding.root.animate()
                .alpha(0f)
                .scaleX(1.03f)
                .scaleY(1.03f)
                .setDuration(EXIT_DURATION)
                .setInterpolator(interpolator)
                .withEndAction { navigateToMain() }
                .start()
        }, SPLASH_HOLD + ENTER_DURATION)
    }
    
    private fun navigateToMain() {
        val intent = Intent(this, MainActivity::class.java)
        startActivity(intent)
        overridePendingTransition(android.R.anim.fade_in, android.R.anim.fade_out)
        finish()
    }
}
