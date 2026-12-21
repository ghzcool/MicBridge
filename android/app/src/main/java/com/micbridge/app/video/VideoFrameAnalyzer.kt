package com.micbridge.app.video

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.ImageFormat
import android.graphics.Matrix
import android.graphics.Rect
import android.graphics.YuvImage
import android.util.Log
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.ImageProxy
import java.io.ByteArrayOutputStream

/**
 * CameraX ImageAnalysis analyzer: throttles to ~30 fps, converts YUV_420_888 directly to rotated
 * NV21 in a single pass into a reusable buffer (no plane copies/intermediate buffers), and
 * compresses the frame to JPEG (quality 65).
 *
 * Defensive behavior: rotation/compression failures fall back to the unrotated 2.0.0 path
 * (and optionally a Bitmap rotation fallback), oversized frames are downscaled to fit the
 * MBV1 limits, and all errors are logged (rate-limited) with tag [TAG].
 */
class VideoFrameAnalyzer(
    private val rotationProvider: () -> Int = { 0 },
    private val onFrame: (jpeg: ByteArray, width: Int, height: Int, ptsMs: Long) -> Unit
) : ImageAnalysis.Analyzer {

    private val startNs = System.nanoTime()
    private var lastFrameNs = 0L
    private var lastErrorLogNs = 0L
    private var firstFrameLogged = false
    private var rotationFallbackLogged = false

    /** Reusable NV21 buffer (size always matches the even-cropped source frame). */
    private var nv21Buffer: ByteArray = ByteArray(0)

    /** Reusable JPEG sink; [ByteArrayOutputStream.toByteArray] still allocates the final JPEG. */
    private val jpegOut = ByteArrayOutputStream(256 * 1024)

    override fun analyze(image: ImageProxy) {
        try {
            val now = System.nanoTime()
            if (lastFrameNs != 0L && now - lastFrameNs < FRAME_INTERVAL_NS) return
            val srcWidth = image.width
            val srcHeight = image.height
            if (srcWidth <= 0 || srcHeight <= 0) return
            val w = srcWidth and 1.inv()
            val h = srcHeight and 1.inv()
            if (w < VideoProtocol.MIN_DIMENSION || h < VideoProtocol.MIN_DIMENSION) {
                logError("frame too small: ${srcWidth}x$srcHeight")
                return
            }
            val required = w * h * 3 / 2
            val buffer = bufferFor(required)

            val planes = image.planes
            val yPlane = planes[0]
            val uPlane = planes[1]
            val vPlane = planes[2]

            val rotation = readRotationDegrees(image)
            var effectiveRotation = rotation
            var frame: Nv21Frame? = try {
                YuvConverter.convertRotated(
                    srcWidth,
                    srcHeight,
                    yPlane.buffer,
                    yPlane.rowStride,
                    yPlane.pixelStride,
                    uPlane.buffer,
                    uPlane.rowStride,
                    uPlane.pixelStride,
                    vPlane.buffer,
                    vPlane.rowStride,
                    vPlane.pixelStride,
                    rotation,
                    buffer
                )
            } catch (t: Throwable) {
                logError(
                    "single-pass YUV conversion failed (${srcWidth}x$srcHeight, rotation=$rotation)",
                    t
                )
                null
            }

            if (frame == null && rotation != 0) {
                logRotationFallbackOnce("rotated YUV conversion failed, using unrotated frame")
                effectiveRotation = 0
                frame = tryConvertUnrotated(
                    srcWidth, srcHeight, yPlane, uPlane, vPlane, buffer
                )
            }
            if (frame == null) return

            var result: EncodedFrame? = compressNv21(
                buffer,
                frame.width,
                frame.height,
                effectiveRotation,
                rotated = effectiveRotation != 0
            )
            var usedUnrotatedFallback = false

            if (result == null && effectiveRotation != 0) {
                // Fallback: send the unrotated NV21 frame exactly like 2.0.0 did.
                logRotationFallbackOnce("rotated frame failed, sending unrotated frame")
                val unrotatedFrame = tryConvertUnrotated(
                    srcWidth, srcHeight, yPlane, uPlane, vPlane, buffer
                )
                if (unrotatedFrame != null) {
                    val unrotated = compressNv21(
                        buffer,
                        unrotatedFrame.width,
                        unrotatedFrame.height,
                        0,
                        rotated = false
                    )
                    if (unrotated != null) {
                        val bitmapRotated = tryRotateBitmap(unrotated, rotation)
                        if (bitmapRotated != null) {
                            result = bitmapRotated
                        } else {
                            result = unrotated
                            usedUnrotatedFallback = true
                        }
                    }
                }
            } else if (result == null) {
                logError("NV21 JPEG compression failed (${frame.width}x${frame.height})")
            }
            if (result == null) return

            val finalFrame = ensureWithinLimits(result)
            if (finalFrame == null) {
                logError(
                    "could not fit frame into MBV1 limits: ${result.width}x${result.height}, " +
                        "${result.jpeg.size} bytes"
                )
                return
            }
            if (finalFrame.width < VideoProtocol.MIN_DIMENSION || finalFrame.height < VideoProtocol.MIN_DIMENSION) {
                logError("final frame too small: ${finalFrame.width}x${finalFrame.height}")
                return
            }
            if (finalFrame.jpeg.size < VideoProtocol.MIN_JPEG_SIZE ||
                finalFrame.jpeg.size > VideoProtocol.MAX_JPEG_SIZE
            ) {
                logError("JPEG size out of range: ${finalFrame.jpeg.size} bytes")
                return
            }

            lastFrameNs = now
            val ptsMs = (now - startNs) / 1_000_000L
            if (!firstFrameLogged) {
                firstFrameLogged = true
                Log.i(
                    TAG,
                    "first video frame: ${finalFrame.width}x${finalFrame.height}, " +
                        "rotation=$rotation, jpeg=${finalFrame.jpeg.size} bytes, " +
                        "unrotatedFallback=$usedUnrotatedFallback"
                )
            }
            try {
                onFrame(finalFrame.jpeg, finalFrame.width, finalFrame.height, ptsMs)
            } catch (t: Throwable) {
                logError("onFrame callback failed", t)
            }
        } catch (t: Throwable) {
            logError("analyze failed", t)
        } finally {
            try {
                image.close()
            } catch (_: Throwable) {
            }
        }
    }

    private fun bufferFor(size: Int): ByteArray {
        if (nv21Buffer.size != size) {
            nv21Buffer = ByteArray(size)
        }
        return nv21Buffer
    }

    private fun tryConvertUnrotated(
        width: Int,
        height: Int,
        yPlane: ImageProxy.PlaneProxy,
        uPlane: ImageProxy.PlaneProxy,
        vPlane: ImageProxy.PlaneProxy,
        buffer: ByteArray
    ): Nv21Frame? = try {
        YuvConverter.convertRotated(
            width,
            height,
            yPlane.buffer,
            yPlane.rowStride,
            yPlane.pixelStride,
            uPlane.buffer,
            uPlane.rowStride,
            uPlane.pixelStride,
            vPlane.buffer,
            vPlane.rowStride,
            vPlane.pixelStride,
            0,
            buffer
        )
    } catch (t: Throwable) {
        logError("unrotated YUV conversion failed (${width}x$height)", t)
        null
    }

    private fun readRotationDegrees(image: ImageProxy): Int {
        val sensorDegrees = try {
            image.imageInfo.rotationDegrees
        } catch (t: Throwable) {
            logError("reading imageInfo.rotationDegrees failed", t)
            0
        }
        val manual = try {
            rotationProvider()
        } catch (t: Throwable) {
            logError("rotationProvider failed", t)
            0
        }
        return try {
            Nv21Rotator.normalizeDegrees(sensorDegrees + manual)
        } catch (t: Throwable) {
            logError("invalid rotation degrees: sensor=$sensorDegrees manual=$manual", t)
            0
        }
    }

    private fun compressNv21(
        data: ByteArray,
        width: Int,
        height: Int,
        rotation: Int,
        rotated: Boolean
    ): EncodedFrame? {
        return try {
            jpegOut.reset()
            val yuv = YuvImage(data, ImageFormat.NV21, width, height, null)
            val ok = yuv.compressToJpeg(Rect(0, 0, width, height), JPEG_QUALITY, jpegOut)
            if (!ok) {
                logError("compressToJpeg returned false (${width}x$height, rotation=$rotation, rotated=$rotated)")
                null
            } else {
                val jpeg = jpegOut.toByteArray()
                if (jpeg.isEmpty()) {
                    logError("compressToJpeg produced empty JPEG (${width}x$height, rotated=$rotated)")
                    null
                } else {
                    EncodedFrame(jpeg, width, height, rotation)
                }
            }
        } catch (t: Throwable) {
            logError("compressToJpeg failed (${width}x$height, rotation=$rotation, rotated=$rotated)", t)
            null
        }
    }

    private fun ensureWithinLimits(frame: EncodedFrame): EncodedFrame? {
        if (!FrameSizing.needsDownscale(frame.width, frame.height, frame.jpeg.size)) return frame
        return try {
            val bounds = FrameSizing.boundsFor(frame.width, frame.height)
            val target = FrameSizing.fitWithin(frame.width, frame.height, bounds.width, bounds.height)
            val bitmap = try {
                BitmapFactory.decodeByteArray(frame.jpeg, 0, frame.jpeg.size)
            } catch (t: Throwable) {
                logError("BitmapFactory.decodeByteArray failed (${frame.width}x${frame.height})", t)
                null
            } ?: run {
                logError("BitmapFactory.decodeByteArray returned null (${frame.width}x${frame.height})")
                return null
            }
            try {
                val scaled = if (bitmap.width != target.width || bitmap.height != target.height) {
                    Bitmap.createScaledBitmap(bitmap, target.width, target.height, true)
                } else {
                    bitmap
                }
                try {
                    for (quality in SCALE_QUALITIES) {
                        val out = ByteArrayOutputStream()
                        if (!scaled.compress(Bitmap.CompressFormat.JPEG, quality, out)) continue
                        val jpeg = out.toByteArray()
                        if (jpeg.size in VideoProtocol.MIN_JPEG_SIZE..VideoProtocol.MAX_JPEG_SIZE) {
                            return EncodedFrame(jpeg, scaled.width, scaled.height, frame.rotationDegrees)
                        }
                    }
                    logError("scaled JPEG still exceeds limits (${scaled.width}x${scaled.height})")
                    null
                } finally {
                    if (scaled !== bitmap) scaled.recycle()
                }
            } finally {
                bitmap.recycle()
            }
        } catch (t: Throwable) {
            logError("JPEG downscale failed (${frame.width}x${frame.height})", t)
            null
        }
    }

    /** Bitmap rotation fallback used only when the rotated NV21 path failed. */
    private fun tryRotateBitmap(frame: EncodedFrame, degrees: Int): EncodedFrame? {
        if (degrees % 360 == 0) return frame
        return try {
            val src = BitmapFactory.decodeByteArray(frame.jpeg, 0, frame.jpeg.size) ?: return null
            try {
                val matrix = Matrix().apply { postRotate(degrees.toFloat()) }
                val rotated = Bitmap.createBitmap(src, 0, 0, src.width, src.height, matrix, true)
                try {
                    val out = ByteArrayOutputStream()
                    if (!rotated.compress(Bitmap.CompressFormat.JPEG, JPEG_QUALITY, out)) return null
                    val jpeg = out.toByteArray()
                    if (jpeg.isEmpty()) null else EncodedFrame(jpeg, rotated.width, rotated.height, degrees)
                } finally {
                    if (rotated !== src) rotated.recycle()
                }
            } finally {
                src.recycle()
            }
        } catch (t: Throwable) {
            logError("Bitmap rotation fallback failed (rotation=$degrees)", t)
            null
        }
    }

    private fun logError(message: String, t: Throwable? = null) {
        val now = System.nanoTime()
        if (lastErrorLogNs != 0L && now - lastErrorLogNs < ERROR_LOG_INTERVAL_NS) return
        lastErrorLogNs = now
        try {
            if (t != null) Log.w(TAG, message, t) else Log.w(TAG, message)
        } catch (_: Throwable) {
        }
    }

    private fun logRotationFallbackOnce(message: String) {
        if (rotationFallbackLogged) return
        rotationFallbackLogged = true
        try {
            Log.w(TAG, message)
        } catch (_: Throwable) {
        }
    }

    private data class EncodedFrame(
        val jpeg: ByteArray,
        val width: Int,
        val height: Int,
        val rotationDegrees: Int
    )

    companion object {
        const val TAG = "MicBridge"
        const val JPEG_QUALITY = 65
        const val FRAME_INTERVAL_NS = 33_000_000L
        private const val ERROR_LOG_INTERVAL_NS = 2_000_000_000L
        private val SCALE_QUALITIES = intArrayOf(JPEG_QUALITY, 50, 40, 30)
    }
}
