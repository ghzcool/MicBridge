package com.micbridge.app.ui

import android.os.Handler
import android.os.Looper
import androidx.activity.compose.BackHandler
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.Preview
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.view.PreviewView
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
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
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.systemBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Close
import androidx.compose.material.icons.rounded.ErrorOutline
import androidx.compose.material.icons.rounded.VideocamOff
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.core.content.ContextCompat
import androidx.lifecycle.compose.LocalLifecycleOwner
import com.micbridge.app.MicBridgeViewModel
import com.micbridge.app.R
import com.micbridge.app.UiState
import com.micbridge.app.scanner.QrCodeAnalyzer
import java.util.concurrent.Executors
import kotlin.math.min

private sealed interface CameraProblem {
    data object NotFound : CameraProblem
    data class OpenFailed(val detail: String?) : CameraProblem
}

@Composable
fun ScannerScreen(state: UiState, viewModel: MicBridgeViewModel) {
    BackHandler { viewModel.cancelScanner() }

    val context = LocalContext.current
    val lifecycleOwner = LocalLifecycleOwner.current
    val mainHandler = remember { Handler(Looper.getMainLooper()) }
    var cameraProblem by remember { mutableStateOf<CameraProblem?>(null) }
    var cameraBound by remember { mutableStateOf(false) }

    val previewView = remember {
        PreviewView(context).apply {
            implementationMode = PreviewView.ImplementationMode.COMPATIBLE
            scaleType = PreviewView.ScaleType.FILL_CENTER
        }
    }
    val analysisExecutor = remember { Executors.newSingleThreadExecutor() }
    val analyzer = remember {
        QrCodeAnalyzer { raw ->
            mainHandler.post { viewModel.onQrScanned(raw) }
        }
    }

    DisposableEffect(lifecycleOwner) {
        val cameraProviderFuture = ProcessCameraProvider.getInstance(context)
        val bindListener = Runnable {
            try {
                val cameraProvider = cameraProviderFuture.get()
                val selector = when {
                    cameraProvider.hasCamera(CameraSelector.DEFAULT_BACK_CAMERA) -> CameraSelector.DEFAULT_BACK_CAMERA
                    cameraProvider.hasCamera(CameraSelector.DEFAULT_FRONT_CAMERA) -> CameraSelector.DEFAULT_FRONT_CAMERA
                    else -> null
                }
                if (selector == null) {
                    cameraProblem = CameraProblem.NotFound
                    return@Runnable
                }
                val preview = Preview.Builder().build().also {
                    it.setSurfaceProvider(previewView.surfaceProvider)
                }
                val analysis = ImageAnalysis.Builder()
                    .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
                    .setOutputImageFormat(ImageAnalysis.OUTPUT_IMAGE_FORMAT_YUV_420_888)
                    .build()
                analysis.setAnalyzer(analysisExecutor, analyzer)
                cameraProvider.unbindAll()
                cameraProvider.bindToLifecycle(lifecycleOwner, selector, preview, analysis)
                cameraBound = true
                cameraProblem = null
            } catch (e: Exception) {
                cameraProblem = CameraProblem.OpenFailed(e.message?.takeIf { it.isNotBlank() })
            }
        }
        cameraProviderFuture.addListener(bindListener, ContextCompat.getMainExecutor(context))

        onDispose {
            analyzer.close()
            try {
                if (cameraProviderFuture.isDone) {
                    cameraProviderFuture.get().unbindAll()
                }
            } catch (_: Exception) {
            }
            try {
                analysisExecutor.shutdown()
            } catch (_: Exception) {
            }
        }
    }

    Box(
        modifier = Modifier
            .fillMaxSize()
            .background(Color.Black)
    ) {
        AndroidView(
            factory = { previewView },
            modifier = Modifier.fillMaxSize()
        )

        // Scrim around the scanning frame
        Canvas(modifier = Modifier.fillMaxSize()) {
            val holeSize = min(size.width * 0.72f, 300.dp.toPx())
            val left = (size.width - holeSize) / 2f
            val top = (size.height * 0.42f - holeSize / 2f).coerceAtLeast(0f)
            val right = left + holeSize
            val bottom = top + holeSize
            val scrim = Color(0xA6000000)
            drawRect(scrim, Offset(0f, 0f), Size(size.width, top))
            drawRect(scrim, Offset(0f, bottom), Size(size.width, size.height - bottom))
            drawRect(scrim, Offset(0f, top), Size(left, holeSize))
            drawRect(scrim, Offset(right, top), Size(size.width - right, holeSize))

            val corner = 28.dp.toPx()
            drawRoundRect(
                color = Color.White,
                topLeft = Offset(left, top),
                size = Size(holeSize, holeSize),
                cornerRadius = CornerRadius(corner, corner),
                style = Stroke(width = 3.dp.toPx())
            )
            // Frame corner accents
            val accent = AccentBlue
            val stroke = 5.dp.toPx()
            val arm = 34.dp.toPx()
            drawLine(accent, Offset(left, top + corner + arm * 0.2f), Offset(left, top + corner), strokeWidth = stroke)
            drawLine(accent, Offset(left, top + corner), Offset(left + corner, top), strokeWidth = stroke)
            drawLine(accent, Offset(right - corner, top), Offset(right, top + corner), strokeWidth = stroke)
            drawLine(accent, Offset(right, top + corner), Offset(right, top + corner + arm * 0.2f), strokeWidth = stroke)
            drawLine(accent, Offset(left, bottom - corner - arm * 0.2f), Offset(left, bottom - corner), strokeWidth = stroke)
            drawLine(accent, Offset(left, bottom - corner), Offset(left + corner, bottom), strokeWidth = stroke)
            drawLine(accent, Offset(right - corner, bottom), Offset(right, bottom - corner), strokeWidth = stroke)
            drawLine(accent, Offset(right, bottom - corner), Offset(right, bottom - corner - arm * 0.2f), strokeWidth = stroke)
        }

        Column(
            modifier = Modifier
                .fillMaxSize()
                .systemBarsPadding()
                .padding(horizontal = 20.dp, vertical = 14.dp),
            horizontalAlignment = Alignment.CenterHorizontally
        ) {
            Text(
                text = stringResource(R.string.scanner_title),
                style = MaterialTheme.typography.titleLarge,
                color = Color.White,
                fontWeight = FontWeight.Bold
            )
            Spacer(Modifier.height(6.dp))
            Text(
                text = stringResource(R.string.scanner_hint),
                style = MaterialTheme.typography.bodyMedium,
                color = Color.White.copy(alpha = 0.85f),
                textAlign = TextAlign.Center
            )

            val scannerMessage = state.scannerMessage
            if (scannerMessage != null) {
                Spacer(Modifier.height(14.dp))
                Surface(
                    shape = RoundedCornerShape(16.dp),
                    color = MaterialTheme.colorScheme.errorContainer.copy(alpha = 0.96f)
                ) {
                    Row(
                        modifier = Modifier.padding(horizontal = 14.dp, vertical = 12.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Icon(
                            imageVector = Icons.Rounded.ErrorOutline,
                            contentDescription = null,
                            tint = MaterialTheme.colorScheme.error,
                            modifier = Modifier.size(22.dp)
                        )
                        Spacer(Modifier.width(10.dp))
                        Text(
                            text = uiMessageText(scannerMessage),
                            style = MaterialTheme.typography.bodyMedium,
                            color = MaterialTheme.colorScheme.onErrorContainer
                        )
                    }
                }
            }

            Spacer(Modifier.weight(1f))

            val problem = cameraProblem
            if (problem != null) {
                val reasonText = when (problem) {
                    CameraProblem.NotFound -> stringResource(R.string.scanner_camera_not_found)
                    is CameraProblem.OpenFailed -> if (problem.detail != null) {
                        stringResource(R.string.scanner_camera_open_failed_detail, problem.detail)
                    } else {
                        stringResource(R.string.scanner_camera_open_failed)
                    }
                }
                Surface(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(bottom = 14.dp),
                    shape = RoundedCornerShape(22.dp),
                    color = MaterialTheme.colorScheme.surfaceContainer.copy(alpha = 0.95f),
                    border = BorderStroke(1.dp, MaterialTheme.colorScheme.outlineVariant)
                ) {
                    Column(
                        modifier = Modifier.padding(18.dp),
                        horizontalAlignment = Alignment.CenterHorizontally,
                        verticalArrangement = Arrangement.spacedBy(8.dp)
                    ) {
                        Icon(
                            imageVector = Icons.Rounded.VideocamOff,
                            contentDescription = null,
                            tint = MaterialTheme.colorScheme.onSurfaceVariant,
                            modifier = Modifier.size(40.dp)
                        )
                        Text(
                            text = stringResource(R.string.scanner_camera_unavailable_title),
                            style = MaterialTheme.typography.titleMedium,
                            color = MaterialTheme.colorScheme.onSurface
                        )
                        Text(
                            text = stringResource(R.string.scanner_camera_unavailable_body, reasonText),
                            style = MaterialTheme.typography.bodyMedium,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                            textAlign = TextAlign.Center
                        )
                    }
                }
            } else if (!cameraBound) {
                Surface(
                    modifier = Modifier.padding(bottom = 14.dp),
                    shape = RoundedCornerShape(50),
                    color = Color.Black.copy(alpha = 0.55f)
                ) {
                    Row(
                        modifier = Modifier.padding(horizontal = 16.dp, vertical = 10.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        androidx.compose.material3.CircularProgressIndicator(
                            modifier = Modifier.size(18.dp),
                            strokeWidth = 2.dp,
                            color = Color.White
                        )
                        Spacer(Modifier.width(10.dp))
                        Text(
                            text = stringResource(R.string.scanner_camera_starting),
                            style = MaterialTheme.typography.bodyMedium,
                            color = Color.White
                        )
                    }
                }
            }

            Button(
                onClick = viewModel::cancelScanner,
                modifier = Modifier
                    .fillMaxWidth()
                    .height(56.dp),
                shape = RoundedCornerShape(18.dp),
                contentPadding = PaddingValues(horizontal = 20.dp),
                colors = ButtonDefaults.buttonColors(
                    containerColor = if (problem != null) AccentBlue else Color.White.copy(alpha = 0.18f),
                    contentColor = if (problem != null) Color(0xFF04203F) else Color.White
                )
            ) {
                Icon(Icons.Rounded.Close, contentDescription = null, modifier = Modifier.size(22.dp))
                Spacer(Modifier.width(8.dp))
                Text(
                    text = stringResource(
                        if (problem != null) R.string.scanner_back_to_manual else R.string.scanner_cancel
                    ),
                    style = MaterialTheme.typography.titleMedium,
                    fontWeight = FontWeight.SemiBold
                )
            }
            Spacer(Modifier.height(6.dp))
        }
    }
}
