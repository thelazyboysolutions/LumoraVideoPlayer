package com.videoplayer.mobile

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.MediaStore
import android.provider.OpenableColumns
import android.view.View
import android.view.inputmethod.InputMethodManager
import android.widget.EditText
import android.widget.Toast
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.appcompat.app.AppCompatDelegate
import androidx.appcompat.widget.SearchView
import androidx.core.content.ContextCompat
import androidx.documentfile.provider.DocumentFile
import androidx.recyclerview.widget.LinearLayoutManager
import com.videoplayer.mobile.adapter.VideoAdapter
import com.videoplayer.mobile.databinding.ActivityMainBinding
import com.videoplayer.mobile.model.VideoItem

class MainActivity : AppCompatActivity() {

    private lateinit var binding: ActivityMainBinding
    private lateinit var videoAdapter: VideoAdapter
    private val allVideos = mutableListOf<VideoItem>()
    private val videoList = mutableListOf<VideoItem>()
    private var currentQuery = ""

    private val requestPermissionLauncher = registerForActivityResult(
        ActivityResultContracts.RequestPermission()
    ) { isGranted ->
        if (isGranted) {
            loadVideos()
        } else {
            Toast.makeText(this, "Permission required to access videos", Toast.LENGTH_LONG).show()
        }
    }

    private val settingsLauncher = registerForActivityResult(
        ActivityResultContracts.StartActivityForResult()
    ) { result ->
        // Reload videos if settings changed (directory might have changed)
        loadVideos()
    }
    
    // File picker for browsing and selecting videos
    private val videoFilePicker = registerForActivityResult(
        ActivityResultContracts.OpenDocument()
    ) { uri: Uri? ->
        uri?.let { videoUri ->
            // Take persistent permission
            contentResolver.takePersistableUriPermission(
                videoUri,
                Intent.FLAG_GRANT_READ_URI_PERMISSION
            )
            
            // Get video name from URI
            val videoName = getFileNameFromUri(videoUri) ?: "Video"
            
            // Play the selected video
            openVideoPlayerWithUri(videoUri.toString(), videoName)
        }
    }
    
    // Folder picker for browsing folders
    private val folderPicker = registerForActivityResult(
        ActivityResultContracts.OpenDocumentTree()
    ) { uri: Uri? ->
        uri?.let { folderUri ->
            contentResolver.takePersistableUriPermission(
                folderUri,
                Intent.FLAG_GRANT_READ_URI_PERMISSION
            )
            
            // Load videos from the selected folder
            loadVideosFromFolder(folderUri)
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        applyTheme()
        super.onCreate(savedInstanceState)
        binding = ActivityMainBinding.inflate(layoutInflater)
        setContentView(binding.root)

        setupToolbar()
        setupRecyclerView()
        setupSearch()
        setupClickListeners()
        setupBottomNavigation()
        checkPermissionAndLoadVideos()
    }

    private fun applyTheme() {
        if (AppPreferences.isDarkMode(this)) {
            AppCompatDelegate.setDefaultNightMode(AppCompatDelegate.MODE_NIGHT_YES)
        } else {
            AppCompatDelegate.setDefaultNightMode(AppCompatDelegate.MODE_NIGHT_NO)
        }
    }

    private fun setupToolbar() {
        binding.btnSettings.setOnClickListener {
            val intent = Intent(this, SettingsActivity::class.java)
            settingsLauncher.launch(intent)
        }
    }

    private fun setupRecyclerView() {
        videoAdapter = VideoAdapter(videoList) { video ->
            openVideoPlayer(video)
        }
        binding.recyclerViewVideos.apply {
            layoutManager = LinearLayoutManager(this@MainActivity)
            adapter = videoAdapter
        }
    }

    private fun setupSearch() {
        val searchEditText = binding.searchViewVideos
            .findViewById<EditText>(androidx.appcompat.R.id.search_src_text)
        searchEditText.setTextColor(ContextCompat.getColor(this, R.color.text_primary))
        searchEditText.setHintTextColor(ContextCompat.getColor(this, R.color.text_muted))

        binding.searchViewVideos.setOnQueryTextListener(object : SearchView.OnQueryTextListener {
            override fun onQueryTextSubmit(query: String?): Boolean {
                applyVideoFilter(query.orEmpty())
                binding.searchViewVideos.clearFocus()
                hideKeyboard()
                return true
            }

            override fun onQueryTextChange(newText: String?): Boolean {
                applyVideoFilter(newText.orEmpty())
                return true
            }
        })
    }

    private fun setupClickListeners() {
        binding.fabPlaySample.setOnClickListener {
            playRecentVideo()
        }
    }

    private fun playRecentVideo() {
        val lastPath = AppPreferences.getLastVideoPath(this)
        if (lastPath.isNotBlank()) {
            val listTitle = allVideos.firstOrNull { it.path == lastPath }?.title
            val title = listTitle ?: AppPreferences.getLastVideoTitle(this).ifBlank { "Video" }
            openVideoPlayerWithUri(lastPath, title)
            return
        }

        val firstVideo = allVideos.firstOrNull() ?: videoList.firstOrNull()
        if (firstVideo != null) {
            openVideoPlayer(firstVideo)
        } else {
            Toast.makeText(this, "Play a video once to create recent history", Toast.LENGTH_SHORT).show()
        }
    }

    private fun checkPermissionAndLoadVideos() {
        val permission = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            Manifest.permission.READ_MEDIA_VIDEO
        } else {
            Manifest.permission.READ_EXTERNAL_STORAGE
        }

        when {
            ContextCompat.checkSelfPermission(this, permission) == PackageManager.PERMISSION_GRANTED -> {
                loadVideos()
            }
            shouldShowRequestPermissionRationale(permission) -> {
                Toast.makeText(this, "Video access permission is needed to show your videos", Toast.LENGTH_LONG).show()
                requestPermissionLauncher.launch(permission)
            }
            else -> {
                requestPermissionLauncher.launch(permission)
            }
        }
    }

    private fun loadVideos() {
        allVideos.clear()
        
        val projection = arrayOf(
            MediaStore.Video.Media._ID,
            MediaStore.Video.Media.DISPLAY_NAME,
            MediaStore.Video.Media.DATA,
            MediaStore.Video.Media.DURATION,
            MediaStore.Video.Media.SIZE,
            MediaStore.Video.Media.DATE_ADDED
        )

        val sortOrder = "${MediaStore.Video.Media.DATE_ADDED} DESC"

        contentResolver.query(
            MediaStore.Video.Media.EXTERNAL_CONTENT_URI,
            projection,
            null,
            null,
            sortOrder
        )?.use { cursor ->
            val idColumn = cursor.getColumnIndexOrThrow(MediaStore.Video.Media._ID)
            val nameColumn = cursor.getColumnIndexOrThrow(MediaStore.Video.Media.DISPLAY_NAME)
            val pathColumn = cursor.getColumnIndexOrThrow(MediaStore.Video.Media.DATA)
            val durationColumn = cursor.getColumnIndexOrThrow(MediaStore.Video.Media.DURATION)
            val sizeColumn = cursor.getColumnIndexOrThrow(MediaStore.Video.Media.SIZE)
            val dateColumn = cursor.getColumnIndexOrThrow(MediaStore.Video.Media.DATE_ADDED)

            while (cursor.moveToNext()) {
                val video = VideoItem(
                    id = cursor.getLong(idColumn),
                    title = cursor.getString(nameColumn),
                    path = cursor.getString(pathColumn),
                    duration = cursor.getLong(durationColumn),
                    size = cursor.getLong(sizeColumn),
                    dateAdded = cursor.getLong(dateColumn)
                )
                allVideos.add(video)
            }
        }

        applyVideoFilter(currentQuery)
    }

    private fun applyVideoFilter(query: String) {
        currentQuery = query.trim()
        videoList.clear()
        if (currentQuery.isEmpty()) {
            videoList.addAll(allVideos)
        } else {
            val normalizedQuery = currentQuery.lowercase()
            videoList.addAll(
                allVideos.filter { video ->
                    video.title.lowercase().contains(normalizedQuery) ||
                            video.path.lowercase().contains(normalizedQuery)
                }
            )
        }
        videoAdapter.notifyDataSetChanged()
        updateEmptyState()
    }

    private fun updateEmptyState() {
        if (videoList.isEmpty()) {
            binding.emptyStateLayout.visibility = View.VISIBLE
            binding.recyclerViewVideos.visibility = View.GONE
            if (currentQuery.isEmpty()) {
                binding.textEmptyTitle.text = getString(R.string.no_videos)
                binding.textEmptyDescription.text = getString(R.string.no_videos_description)
            } else {
                binding.textEmptyTitle.text = getString(R.string.no_search_results)
                binding.textEmptyDescription.text = getString(R.string.no_search_results_description)
            }
        } else {
            binding.emptyStateLayout.visibility = View.GONE
            binding.recyclerViewVideos.visibility = View.VISIBLE
        }
    }

    private fun openVideoPlayer(video: VideoItem) {
        val intent = Intent(this, VideoPlayerActivity::class.java).apply {
            putExtra(VideoPlayerActivity.EXTRA_VIDEO_PATH, video.path)
            putExtra(VideoPlayerActivity.EXTRA_VIDEO_TITLE, video.title)
        }
        startActivity(intent)
    }
    
    private fun openVideoPlayerWithUri(uri: String, title: String) {
        val intent = Intent(this, VideoPlayerActivity::class.java).apply {
            putExtra(VideoPlayerActivity.EXTRA_VIDEO_PATH, uri)
            putExtra(VideoPlayerActivity.EXTRA_VIDEO_TITLE, title)
        }
        startActivity(intent)
    }
    
    private fun setupBottomNavigation() {
        binding.bottomNavigation.setOnItemSelectedListener { item ->
            when (item.itemId) {
                R.id.nav_home -> {
                    showSearch(false)
                    true
                }
                R.id.nav_search -> {
                    showSearch(true)
                    true
                }
                R.id.nav_browse -> {
                    showSearch(false)
                    // Open file picker to browse videos
                    openFilePicker()
                    true
                }
                else -> false
            }
        }
    }
    
    private fun openFilePicker() {
        // Launch file picker with video MIME types
        // Supports all video formats
        videoFilePicker.launch(arrayOf(
            "video/*"  // All video types
        ))
    }
    
    private fun getFileNameFromUri(uri: Uri): String? {
        var name: String? = null
        contentResolver.query(uri, null, null, null, null)?.use { cursor ->
            if (cursor.moveToFirst()) {
                val nameIndex = cursor.getColumnIndex(OpenableColumns.DISPLAY_NAME)
                if (nameIndex >= 0) {
                    name = cursor.getString(nameIndex)
                }
            }
        }
        return name ?: uri.lastPathSegment
    }
    
    private fun loadVideosFromFolder(folderUri: Uri) {
        videoList.clear()
        
        val documentFile = DocumentFile.fromTreeUri(this, folderUri)
        documentFile?.listFiles()?.forEach { file ->
            if (file.isFile && file.type?.startsWith("video/") == true) {
                val video = VideoItem(
                    id = file.uri.hashCode().toLong(),
                    title = file.name ?: "Unknown",
                    path = file.uri.toString(),
                    duration = 0,
                    size = file.length(),
                    dateAdded = file.lastModified()
                )
                videoList.add(video)
            }
        }
        
        videoAdapter.notifyDataSetChanged()
        allVideos.clear()
        allVideos.addAll(videoList)
        applyVideoFilter(currentQuery)
        updateEmptyState()
        
        if (videoList.isNotEmpty()) {
            Toast.makeText(this, "Found ${videoList.size} videos", Toast.LENGTH_SHORT).show()
        }
    }

    private fun showSearch(show: Boolean) {
        binding.searchContainer.visibility = if (show) View.VISIBLE else View.GONE
        if (show) {
            binding.searchViewVideos.requestFocus()
            binding.searchViewVideos.post {
                val inputMethodManager = getSystemService(INPUT_METHOD_SERVICE) as InputMethodManager
                inputMethodManager.showSoftInput(binding.searchViewVideos, InputMethodManager.SHOW_IMPLICIT)
            }
        } else {
            binding.searchViewVideos.setQuery("", false)
            applyVideoFilter("")
            hideKeyboard()
        }
    }

    private fun hideKeyboard() {
        val inputMethodManager = getSystemService(INPUT_METHOD_SERVICE) as InputMethodManager
        inputMethodManager.hideSoftInputFromWindow(binding.root.windowToken, 0)
    }
}
