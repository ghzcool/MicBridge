package com.micbridge.app.video

/**
 * Pure Kotlin rotator for NV21 frames (Y plane followed by interleaved VU plane).
 * Rotates clockwise by 0/90/180/270 degrees; 90 and 270 swap width and height.
 * Dimensions must be positive and even.
 */
object Nv21Rotator {
    data class Rotated(val data: ByteArray, val width: Int, val height: Int)

    /** Normalizes an angle to 0/90/180/270; throws for non-multiples of 90. */
    fun normalizeDegrees(degrees: Int): Int {
        val mod = ((degrees % 360) + 360) % 360
        require(mod % 90 == 0) { "rotation must be a multiple of 90 degrees" }
        return mod
    }

    fun rotate(nv21: ByteArray, width: Int, height: Int, degrees: Int): Rotated {
        require(width > 0 && height > 0 && width % 2 == 0 && height % 2 == 0) {
            "dimensions must be positive and even"
        }
        require(nv21.size == width * height * 3 / 2) { "unexpected NV21 size" }
        val normalized = normalizeDegrees(degrees)
        if (normalized == 0) return Rotated(nv21, width, height)

        val swap = normalized == 90 || normalized == 270
        val outWidth = if (swap) height else width
        val outHeight = if (swap) width else height
        val out = ByteArray(nv21.size)
        val ySize = width * height
        val outYSize = outWidth * outHeight
        val uvWidth = width / 2
        val uvHeight = height / 2
        val outUvWidth = outWidth / 2

        // Y plane: clockwise rotation.
        for (y in 0 until height) {
            val rowBase = y * width
            for (x in 0 until width) {
                val value = nv21[rowBase + x]
                val outX: Int
                val outY: Int
                when (normalized) {
                    90 -> {
                        outX = height - 1 - y
                        outY = x
                    }
                    180 -> {
                        outX = width - 1 - x
                        outY = height - 1 - y
                    }
                    else -> {
                        outX = y
                        outY = width - 1 - x
                    }
                }
                out[outY * outWidth + outX] = value
            }
        }

        // VU plane: each 2x2 chroma block rotates as a unit; V and U order is preserved.
        for (cy in 0 until uvHeight) {
            for (cx in 0 until uvWidth) {
                val inIndex = ySize + (cy * uvWidth + cx) * 2
                val outCx: Int
                val outCy: Int
                when (normalized) {
                    90 -> {
                        outCx = uvHeight - 1 - cy
                        outCy = cx
                    }
                    180 -> {
                        outCx = uvWidth - 1 - cx
                        outCy = uvHeight - 1 - cy
                    }
                    else -> {
                        outCx = cy
                        outCy = uvWidth - 1 - cx
                    }
                }
                val outIndex = outYSize + (outCy * outUvWidth + outCx) * 2
                out[outIndex] = nv21[inIndex]
                out[outIndex + 1] = nv21[inIndex + 1]
            }
        }
        return Rotated(out, outWidth, outHeight)
    }
}
