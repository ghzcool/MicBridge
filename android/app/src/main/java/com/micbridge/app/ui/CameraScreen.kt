package com.micbridge.app.ui

import android.Manifest
import android.content.pm.PackageManager
import android.util.Log
import android.util.Size
import android.view.Surface
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.Preview
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.view.PreviewView
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.ArrowBack
import androidx.compose.material.icons.rounded.ErrorOutline
import androidx.compose.material.icons.rounded.Refresh
import androidx.compose.material.icons.rounded.Rotate90DegreesCw
import androidx.compose.material.icons.rounded.SwitchCamera
import androidx.compose.material.icons.rounded.Videocam
import androidx.compose.material.icons.rounded.VideocamOff
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.core.content.ContextCompat
import androidx.lifecycle.compose.LocalLifecycleOwner
import com.micbridge.app.Localization
import com.micbridge.app.MicBridgeViewModel
import com.micbridge.app.R
import com.micbridge.app.UiState
import com.micbridge.app.video.VideoFrameAnalyzer
import com.micbridge.app.video.VideoState
import kotlinx.coroutines.delay
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicInteger
import java.util.concurrent.atomic.AtomicLong

private const val TAG = "MicBridge"
private const val FIRST_FRAME_TIMEOUT_MS = 6000L

@Composable
fun CameraScreen(state: UiState, viewModel: MicBridgeViewModel) {
    BackHandler { viewModel.closeCameraScreen() }

    val context = LocalContext.current
    val lifecycleOwner = LocalLifecycleOwner.current
    val supported = state.videoSupported && state.video != VideoState.Unsupported
    val videoState = state.video
    val active = supported && (videoState is VideoState.Connecting || videoState is VideoState.Streaming)
    val error = (videoState as? VideoState.Error)?.error
    val hasCameraPermission = ContextCompat.checkSelfPermission(
        context, Manifest.permission.CAMERA
    ) == PackageManager.PERMISSION_GRANTED

    // Front camera and 0° rotation are the defaults on every screen open.
    var useFrontCamera by remember { mutableStateOf(true) }
    var manualRotation by remember { mutableStateOf(0) }
    // Thread-safe holder read by the analyzer thread (never read Compose state off the main thread).
    val rotationRef = remember { AtomicInteger(0) }
    val frameCount = remember { AtomicLong(0) }

    var startAfterGrant by remember { mutableStateOf(false) }
    val permissionLauncher = rememberLauncherForActivityResult(
        contract = ActivityResultContracts.RequestPermission()
    ) { granted ->
        if (granted) {
            if (startAfterGrant) {
                startAfterGrant = false
                viewModel.startCamera()
            }
        } else {
            startAfterGrant = false
            viewModel.onVideoCameraPermissionDenied()
        }
    }

    fun requestPermissionAndStart() {
        if (!supported) return
        if (ContextCompat.checkSelfPermission(context, Manifest.permission.CAMERA) ==
            PackageManager.PERMISSION_GRANTED
        ) {
            viewModel.startCamera()
        } else {
            startAfterGrant = true
            permissionLauncher.launch(Manifest.permission.CAMERA)
        }
    }

    LaunchedEffect(Unit) {
        if (supported && ContextCompat.checkSelfPermission(context, Manifest.permission.CAMERA) !=
            PackageManager.PERMISSION_GRANTED
        ) {
            startAfterGrant = false
            permissionLauncher.launch(Manifest.permission.CAMERA)
        }
    }

    DisposableEffect(Unit) {
        onDispose { viewModel.onCameraScreenLeft() }
    }

    val previewView = remember {
        PreviewView(context).apply {
            implementationMode = PreviewView.ImplementationMode.COMPATIBLE
            scaleType = PreviewView.ScaleType.FILL_CENTER
        }
    }

    val cameraActive = active && hasCameraPermission
    if (cameraActive) {
        val selector = if (useFrontCamera) {
            CameraSelector.DEFAULT_FRONT_CAMERA
        } else {
            CameraSelector.DEFAULT_BACK_CAMERA
        }
        DisposableEffect(lifecycleOwner, useFrontCamera) {
            var disposed = false
            val executor = Executors.newSingleThreadExecutor()
            val providerFuture = ProcessCameraProvider.getInstance(context)
            val bindListener = Runnable {
                if (disposed) return@Runnable
                try {
                    val provider = providerFuture.get()
                    if (!provider.hasCamera(selector)) {
                        Log.w(TAG, "selected camera is unavailable (front=$useFrontCamera)")
                        viewModel.onVideoCameraUnavailable()
                        return@Runnable
                    }
                    val preview = Preview.Builder()
                        .setTargetRotation(Surface.ROTATION_0)
                        .build()
                        .also { it.setSurfaceProvider(previewView.surfaceProvider) }
                    val analysis = ImageAnalysis.Builder()
                        .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
                        .setOutputImageFormat(ImageAnalysis.OUTPUT_IMAGE_FORMAT_YUV_420_888)
                        .setTargetResolution(Size(1280, 720))
                        .setTargetRotation(Surface.ROTATION_0)
                        .build()
                    val analyzer = VideoFrameAnalyzer(
                        rotationProvider = { rotationRef.get() },
                        onFrame = { jpeg, width, height, ptsMs ->
                            frameCount.incrementAndGet()
                            viewModel.onVideoFrame(jpeg, width, height, ptsMs)
                        }
                    )
                    analysis.setAnalyzer(executor, analyzer)
                    provider.unbindAll()
                    provider.bindToLifecycle(
                        lifecycleOwner,
                        selector,
                        preview,
                        analysis
                    )
                    Log.i(TAG, "CameraX bound: ${if (useFrontCamera) "front" else "back"} camera")
                } catch (e: Exception) {
                    Log.w(TAG, "CameraX bind failed (front=$useFrontCamera)", e)
                    if (!disposed) viewModel.onVideoCameraUnavailable()
                }
            }
            providerFuture.addListener(bindListener, ContextCompat.getMainExecutor(context))
            onDispose {
                disposed = true
                try {
                    if (providerFuture.isDone) providerFuture.get().unbindAll()
                } catch (_: Exception) {
                }
                try {
                    executor.shutdown()
                } catch (_: Exception) {
                }
            }
        }
    }

    // Watchdog: if CameraX never delivers an ImageAnalysis frame, surface an error instead of
    // silently staying in Connecting/Streaming.
    LaunchedEffect(cameraActive, useFrontCamera) {
        if (!cameraActive) return@LaunchedEffect
        val baseline = frameCount.get()
        delay(FIRST_FRAME_TIMEOUT_MS)
        if (frameCount.get() == baseline) {
            Log.w(TAG, "CameraX produced no frames within $FIRST_FRAME_TIMEOUT_MS ms (front=$useFrontCamera)")
            viewModel.onVideoCameraFailed()
        }
    }

    val statusText = when {
        !supported -> stringResource(R.string.camera_unsupported)
        videoState is VideoState.Connecting -> stringResource(R.string.camera_status_connecting)
        videoState is VideoState.Streaming -> stringResource(R.string.camera_status_streaming)
        else -> stringResource(R.string.camera_status_off)
    }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .background(
                Brush.verticalGradient(listOf(Color(0xFF0D1628), BgDark, BgDark))
            )
            .safeDrawingPadding()
            .padding(horizontal = 18.dp, vertical = 10.dp),
        horizontalAlignment = Alignment.CenterHorizontally
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Text(
                text = stringResource(R.string.camera_title),
                style = MaterialTheme.typography.headlineSmall,
                color = MaterialTheme.colorScheme.onBackground,
                fontWeight = FontWeight.Bold,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
                modifier = Modifier.weight(1f)
            )
            Button(
                onClick = { viewModel.closeCameraScreen() },
                shape = RoundedCornerShape(14.dp),
                contentPadding = PaddingValues(horizontal = 12.dp, vertical = 6.dp),
                colors = ButtonDefaults.buttonColors(
                    containerColor = MaterialTheme.colorScheme.surfaceContainerHigh,
                    contentColor = MaterialTheme.colorScheme.onSurface
                )
            ) {
                Icon(
                    imageVector = Icons.AutoMirrored.Rounded.ArrowBack,
                    contentDescription = null,
                    modifier = Modifier.size(18.dp)
                )
                Spacer(Modifier.width(6.dp))
                Text(
                    text = stringResource(R.string.camera_back),
                    style = MaterialTheme.typography.labelLarge,
                    fontWeight = FontWeight.SemiBold,
                    maxLines = 1
                )
            }
        }

        Spacer(Modifier.height(10.dp))

        Box(
            modifier = Modifier
                .fillMaxWidth()
                .weight(1f)
                .clip(RoundedCornerShape(24.dp))
                .background(Color(0xFF070C15))
                .border(1.dp, MaterialTheme.colorScheme.outlineVariant, RoundedCornerShape(24.dp)),
            contentAlignment = Alignment.Center
        ) {
            if (cameraActive) {
                AndroidView(
                    factory = { previewView },
                    modifier = Modifier.fillMaxSize()
                )
            } else {
                Column(
                    modifier = Modifier.padding(16.dp),
                    horizontalAlignment = Alignment.CenterHorizontally
                ) {
                    Icon(
                        imageVector = Icons.Rounded.VideocamOff,
                        contentDescription = null,
                        tint = MaterialTheme.colorScheme.onSurfaceVariant,
                        modifier = Modifier.size(48.dp)
                    )
                    Spacer(Modifier.height(8.dp))
                    Text(
                        text = statusText,
                        style = MaterialTheme.typography.titleMedium,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                        textAlign = TextAlign.Center
                    )
                }
            }
        }

        Spacer(Modifier.height(8.dp))

        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            CameraToolButton(
                icon = Icons.Rounded.SwitchCamera,
                text = stringResource(
                    if (useFrontCamera) R.string.camera_switch_to_back else R.string.camera_switch_to_front
                ),
                enabled = supported,
                modifier = Modifier.weight(1f),
                onClick = { useFrontCamera = !useFrontCamera }
            )
            CameraToolButton(
                icon = Icons.Rounded.Rotate90DegreesCw,
                text = stringResource(R.string.camera_rotate_degrees, manualRotation),
                enabled = supported,
                modifier = Modifier.weight(1f),
                onClick = {
                    val next = (manualRotation + 90) % 360
                    manualRotation = next
                    rotationRef.set(next)
                }
            )
        }

        Spacer(Modifier.height(8.dp))

        if (error != null) {
            Surface(
                modifier = Modifier.fillMaxWidth(),
                shape = RoundedCornerShape(16.dp),
                color = MaterialTheme.colorScheme.errorContainer
            ) {
                Row(
                    modifier = Modifier.padding(horizontal = 12.dp, vertical = 10.dp),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Icon(
                        imageVector = Icons.Rounded.ErrorOutline,
                        contentDescription = null,
                        tint = MaterialTheme.colorScheme.error,
                        modifier = Modifier.size(20.dp)
                    )
                    Spacer(Modifier.width(8.dp))
                    Text(
                        text = uiMessageText(Localization.videoErrorMessage(error)),
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onErrorContainer,
                        modifier = Modifier.weight(1f)
                    )
                    if (supported) {
                        Spacer(Modifier.width(8.dp))
                        Button(
                            onClick = { requestPermissionAndStart() },
                            shape = RoundedCornerShape(12.dp),
                            contentPadding = PaddingValues(horizontal = 10.dp, vertical = 4.dp),
                            colors = ButtonDefaults.buttonColors(
                                containerColor = MaterialTheme.colorScheme.error,
                                contentColor = MaterialTheme.colorScheme.onError
                            )
                        ) {
                            Icon(
                                imageVector = Icons.Rounded.Refresh,
                                contentDescription = null,
                                modifier = Modifier.size(16.dp)
                            )
                            Spacer(Modifier.width(4.dp))
                            Text(
                                text = stringResource(R.string.camera_retry),
                                style = MaterialTheme.typography.labelMedium,
                                fontWeight = FontWeight.SemiBold,
                                maxLines = 1
                            )
                        }
                    }
                }
            }
            Spacer(Modifier.height(8.dp))
        } else {
            Surface(
                shape = RoundedCornerShape(50),
                color = when {
                    videoState is VideoState.Streaming -> MaterialTheme.colorScheme.secondaryContainer
                    videoState is VideoState.Connecting -> MaterialTheme.colorScheme.primaryContainer
                    else -> MaterialTheme.colorScheme.surfaceContainerHigh
                }
            ) {
                Row(
                    modifier = Modifier.padding(horizontal = 14.dp, vertical = 7.dp),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Box(
                        modifier = Modifier
                            .size(9.dp)
                            .clip(CircleShape)
                            .background(
                                when {
                                    videoState is VideoState.Streaming -> AccentGreen
                                    videoState is VideoState.Connecting -> AccentBlue
                                    else -> MaterialTheme.colorScheme.outline
                                }
                            )
                    )
                    Spacer(Modifier.width(8.dp))
                    Text(
                        text = statusText,
                        style = MaterialTheme.typography.labelLarge,
                        color = when {
                            videoState is VideoState.Streaming -> MaterialTheme.colorScheme.onSecondaryContainer
                            videoState is VideoState.Connecting -> MaterialTheme.colorScheme.onPrimaryContainer
                            else -> MaterialTheme.colorScheme.onSurfaceVariant
                        }
                    )
                }
            }
            Spacer(Modifier.height(8.dp))
        }

        Button(
            onClick = {
                if (active) viewModel.stopCamera() else requestPermissionAndStart()
            },
            enabled = supported,
            modifier = Modifier
                .fillMaxWidth()
                .height(56.dp),
            shape = RoundedCornerShape(18.dp),
            contentPadding = PaddingValues(horizontal = 20.dp),
            colors = ButtonDefaults.buttonColors(
                containerColor = if (active) {
                    MaterialTheme.colorScheme.errorContainer
                } else {
                    MaterialTheme.colorScheme.primary
                },
                contentColor = if (active) {
                    MaterialTheme.colorScheme.onErrorContainer
                } else {
                    MaterialTheme.colorScheme.onPrimary
                }
            )
        ) {
            Icon(
                imageVector = if (active) Icons.Rounded.VideocamOff else Icons.Rounded.Videocam,
                contentDescription = null,
                modifier = Modifier.size(22.dp)
            )
            Spacer(Modifier.width(8.dp))
            Text(
                text = stringResource(
                    if (active) R.string.camera_button_disable else R.string.camera_button_enable
                ),
                style = MaterialTheme.typography.titleMedium,
                fontWeight = FontWeight.SemiBold,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
        }

        Spacer(Modifier.height(8.dp))
        Text(
            text = stringResource(R.string.camera_hint),
            style = MaterialTheme.typography.bodySmall,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            textAlign = TextAlign.Center
        )
        Spacer(Modifier.height(2.dp))
    }
}

@Composable
private fun CameraToolButton(
    icon: ImageVector,
    text: String,
    enabled: Boolean,
    modifier: Modifier = Modifier,
    onClick: () -> Unit
) {
    Button(
        onClick = onClick,
        enabled = enabled,
        modifier = modifier.height(48.dp),
        shape = RoundedCornerShape(14.dp),
        contentPadding = PaddingValues(horizontal = 8.dp, vertical = 4.dp),
        colors = ButtonDefaults.buttonColors(
            containerColor = MaterialTheme.colorScheme.surfaceContainerHigh,
            contentColor = MaterialTheme.colorScheme.onSurface,
            disabledContainerColor = MaterialTheme.colorScheme.surfaceContainer,
            disabledContentColor = MaterialTheme.colorScheme.onSurfaceVariant.copy(alpha = 0.6f)
        )
    ) {
        Icon(
            imageVector = icon,
            contentDescription = null,
            modifier = Modifier.size(18.dp)
        )
        Spacer(Modifier.width(6.dp))
        Text(
            text = text,
            style = MaterialTheme.typography.labelMedium,
            fontWeight = FontWeight.SemiBold,
            textAlign = TextAlign.Center,
            maxLines = 2,
            overflow = TextOverflow.Ellipsis
        )
    }
}
