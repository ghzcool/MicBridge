package com.micbridge.app.video

import android.graphics.ImageFormat
import android.graphics.Rect
import android.graphics.YuvImage
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.ImageProxy
import java.io.ByteArrayOutputStream
import java.nio.ByteBuffer

/**
 * CameraX ImageAnalysis analyzer: throttles to ~15 fps, converts YUV_420_888 to NV21
 * (respecting row/pixel strides) and compresses to JPEG (quality 70) on the analyzer executor.
 */
class VideoFrameAnalyzer(
    private val onFrame: (jpeg: ByteArray, width: Int, height: Int, ptsMs: Long) -> Unit
) : ImageAnalysis.Analyzer {

    private val startNs = System.nanoTime()
    private var lastFrameNs = 0L

    override fun analyze(image: ImageProxy) {
        try {
            val now = System.nanoTime()
            if (lastFrameNs != 0L && now - lastFrameNs < FRAME_INTERVAL_NS) return
            val width = image.width and 1.inv()
            val height = image.height and 1.inv()
            if (width < VideoProtocol.MIN_DIMENSION || height < VideoProtocol.MIN_DIMENSION) return
            val planes = image.planes
            val yPlane = planes[0]
            val uPlane = planes[1]
            val vPlane = planes[2]
            val yBytes = copyPlane(yPlane.buffer)
            val uBytes = copyPlane(uPlane.buffer)
            val vBytes = copyPlane(vPlane.buffer)
            val nv21 = YuvConverter.yuv420ToNv21(
                width,
                height,
                yBytes,
                yPlane.rowStride,
                yPlane.pixelStride,
                uBytes,
                uPlane.rowStride,
                uPlane.pixelStride,
                vBytes,
                vPlane.rowStride,
                vPlane.pixelStride
            )
            val out = ByteArrayOutputStream()
            val yuv = YuvImage(nv21, ImageFormat.NV21, width, height, null)
            if (!yuv.compressToJpeg(Rect(0, 0, width, height), JPEG_QUALITY, out)) return
            val jpeg = out.toByteArray()
            if (jpeg.size < VideoProtocol.MIN_JPEG_SIZE || jpeg.size > VideoProtocol.MAX_JPEG_SIZE) return
            lastFrameNs = now
            val ptsMs = (now - startNs) / 1_000_000L
            onFrame(jpeg, width, height, ptsMs)
        } catch (_: Exception) {
            // Drop the frame and keep analyzing.
        } finally {
            try {
                image.close()
            } catch (_: Exception) {
            }
        }
    }

    private fun copyPlane(buffer: ByteBuffer): ByteArray {
        val dup = buffer.duplicate()
        dup.rewind()
        val bytes = ByteArray(dup.remaining())
        dup.get(bytes)
        return bytes
    }

    companion object {
        const val JPEG_QUALITY = 70
        const val FRAME_INTERVAL_NS = 66_000_000L
    }
}
