package com.micbridge.app.scanner

import android.os.SystemClock
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.ImageProxy
import com.google.zxing.BarcodeFormat
import com.google.zxing.BinaryBitmap
import com.google.zxing.ChecksumException
import com.google.zxing.DecodeHintType
import com.google.zxing.FormatException
import com.google.zxing.NotFoundException
import com.google.zxing.PlanarYUVLuminanceSource
import com.google.zxing.common.HybridBinarizer
import com.google.zxing.qrcode.QRCodeReader

/**
 * CameraX analyzer: takes the Y plane of YUV_420_888 and decodes a QR code via ZXing core.
 * Decoding runs at most once per DECODE_INTERVAL_MS; the same code is not reported
 * again more often than SAME_CODE_INTERVAL_MS.
 */
class QrCodeAnalyzer(private val onDecoded: (String) -> Unit) : ImageAnalysis.Analyzer {

    private val reader = QRCodeReader()
    private val hints: Map<DecodeHintType, Any> = mapOf(
        DecodeHintType.TRY_HARDER to true,
        DecodeHintType.CHARACTER_SET to "UTF-8",
        DecodeHintType.POSSIBLE_FORMATS to listOf(BarcodeFormat.QR_CODE)
    )

    @Volatile
    private var closed = false
    private var lastAttemptAt = 0L
    private var lastRaw: String? = null
    private var lastRawAt = 0L

    fun close() {
        closed = true
    }

    override fun analyze(image: ImageProxy) {
        try {
            if (closed) return
            val now = SystemClock.elapsedRealtime()
            if (now - lastAttemptAt < DECODE_INTERVAL_MS) return
            lastAttemptAt = now
            val raw = decode(image) ?: return
            if (raw == lastRaw && now - lastRawAt < SAME_CODE_INTERVAL_MS) return
            lastRaw = raw
            lastRawAt = now
            onDecoded(raw)
        } catch (_: Throwable) {
            // Any decode/frame error must not crash the analyzer.
        } finally {
            try {
                image.close()
            } catch (_: Exception) {
            }
        }
    }

    private fun decode(image: ImageProxy): String? {
        val plane = image.planes.firstOrNull() ?: return null
        val width = image.width
        val height = image.height
        if (width <= 0 || height <= 0) return null
        val buffer = plane.buffer
        val rowStride = plane.rowStride
        val luminance = ByteArray(width * height)
        val dup = buffer.duplicate()
        if (rowStride == width && dup.capacity() >= width * height) {
            dup.rewind()
            dup.get(luminance, 0, width * height)
        } else {
            for (row in 0 until height) {
                val rowStart = row * rowStride
                if (rowStart + width > dup.capacity()) break
                dup.position(rowStart)
                dup.get(luminance, row * width, width)
            }
        }
        val source = PlanarYUVLuminanceSource(luminance, width, height, 0, 0, width, height, false)
        val bitmap = BinaryBitmap(HybridBinarizer(source))
        return try {
            reader.decode(bitmap, hints).text
        } catch (_: NotFoundException) {
            null
        } catch (_: FormatException) {
            null
        } catch (_: ChecksumException) {
            null
        } catch (_: IllegalArgumentException) {
            null
        }
    }

    private companion object {
        const val DECODE_INTERVAL_MS = 140L
        const val SAME_CODE_INTERVAL_MS = 1500L
    }
}
