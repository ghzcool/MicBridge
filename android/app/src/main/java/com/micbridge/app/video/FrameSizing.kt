package com.micbridge.app.video

import kotlin.math.roundToInt

data class FrameSize(val width: Int, val height: Int)

/** Pure frame sizing helpers: decides when a JPEG must be downscaled and computes target bounds. */
object FrameSizing {
    fun needsDownscale(
        width: Int,
        height: Int,
        jpegSize: Int,
        maxDimension: Int = VideoProtocol.MAX_DIMENSION,
        maxJpegSize: Int = VideoProtocol.MAX_JPEG_SIZE
    ): Boolean = width > maxDimension || height > maxDimension || jpegSize > maxJpegSize

    /**
     * Bounds used when a frame exceeds the MBV1 limits: preserve orientation, fit into
     * 1280x720 for landscape (width >= height) or 720x1280 for portrait frames.
     */
    fun boundsFor(
        width: Int,
        height: Int,
        landscapeWidth: Int = VideoProtocol.VIDEO_WIDTH,
        landscapeHeight: Int = VideoProtocol.VIDEO_HEIGHT
    ): FrameSize = if (height > width) {
        FrameSize(landscapeHeight, landscapeWidth)
    } else {
        FrameSize(landscapeWidth, landscapeHeight)
    }

    /** Scales (width, height) down to fit within maxWidth x maxHeight; never upscales. */
    fun fitWithin(width: Int, height: Int, maxWidth: Int, maxHeight: Int): FrameSize {
        require(width > 0 && height > 0) { "invalid source dimensions" }
        require(maxWidth >= VideoProtocol.MIN_DIMENSION && maxHeight >= VideoProtocol.MIN_DIMENSION) {
            "invalid target bounds"
        }
        val scale = minOf(maxWidth.toDouble() / width, maxHeight.toDouble() / height, 1.0)
        var outW = (width * scale).roundToInt().coerceIn(VideoProtocol.MIN_DIMENSION, maxWidth)
        var outH = (height * scale).roundToInt().coerceIn(VideoProtocol.MIN_DIMENSION, maxHeight)
        outW = (outW and 1.inv()).coerceAtLeast(VideoProtocol.MIN_DIMENSION)
        outH = (outH and 1.inv()).coerceAtLeast(VideoProtocol.MIN_DIMENSION)
        return FrameSize(outW, outH)
    }
}
