package com.micbridge.app.video

import java.nio.ByteBuffer

data class Nv21Frame(val data: ByteArray, val width: Int, val height: Int)

/** Pure YUV_420_888 (planar, with arbitrary row/pixel strides) to NV21 converter. */
object YuvConverter {
    /**
     * Converts YUV_420_888 planes to NV21, cropping odd trailing row/column so the result has
     * even dimensions and the returned width/height always match the buffer size exactly.
     */
    fun toNv21(
        width: Int,
        height: Int,
        y: ByteArray,
        yRowStride: Int,
        yPixelStride: Int,
        u: ByteArray,
        uRowStride: Int,
        uPixelStride: Int,
        v: ByteArray,
        vRowStride: Int,
        vPixelStride: Int
    ): Nv21Frame {
        val w = width and 1.inv()
        val h = height and 1.inv()
        require(w > 0 && h > 0) { "invalid dimensions" }
        val out = ByteArray(w * h * 3 / 2)
        var pos = 0
        for (row in 0 until h) {
            val rowBase = row * yRowStride
            for (col in 0 until w) {
                out[pos++] = y[rowBase + col * yPixelStride]
            }
        }
        val uvWidth = w / 2
        val uvHeight = h / 2
        for (row in 0 until uvHeight) {
            val uRowBase = row * uRowStride
            val vRowBase = row * vRowStride
            for (col in 0 until uvWidth) {
                out[pos++] = v[vRowBase + col * vPixelStride]
                out[pos++] = u[uRowBase + col * uPixelStride]
            }
        }
        return Nv21Frame(out, w, h)
    }

    fun yuv420ToNv21(
        width: Int,
        height: Int,
        y: ByteArray,
        yRowStride: Int,
        yPixelStride: Int,
        u: ByteArray,
        uRowStride: Int,
        uPixelStride: Int,
        v: ByteArray,
        vRowStride: Int,
        vPixelStride: Int
    ): ByteArray = toNv21(
        width, height,
        y, yRowStride, yPixelStride,
        u, uRowStride, uPixelStride,
        v, vRowStride, vPixelStride
    ).data

    /**
     * Single-pass YUV_420_888 -> NV21 conversion with rotation (0/90/180/270 clockwise) written
     * directly into [out] (reusable buffer). Reads planes via absolute ByteBuffer indexing, so
     * no plane copies or intermediate NV21 buffer are needed. Returns the output dimensions and
     * buffer in [Nv21Frame]; [out] must be exactly w*h*3/2 bytes for the even-cropped source size.
     */
    fun convertRotated(
        width: Int,
        height: Int,
        y: ByteBuffer,
        yRowStride: Int,
        yPixelStride: Int,
        u: ByteBuffer,
        uRowStride: Int,
        uPixelStride: Int,
        v: ByteBuffer,
        vRowStride: Int,
        vPixelStride: Int,
        rotationDegrees: Int,
        out: ByteArray
    ): Nv21Frame {
        val w = width and 1.inv()
        val h = height and 1.inv()
        require(w > 0 && h > 0) { "invalid dimensions" }
        val rotation = Nv21Rotator.normalizeDegrees(rotationDegrees)
        val swap = rotation == 90 || rotation == 270
        val outW = if (swap) h else w
        val outH = if (swap) w else h
        val expected = w * h * 3 / 2
        require(out.size == expected) { "unexpected output buffer size" }
        val ySize = w * h
        val uvW = w / 2
        val uvH = h / 2
        val outUvW = outW / 2

        when (rotation) {
            0 -> {
                var pos = 0
                for (row in 0 until h) {
                    val base = row * yRowStride
                    for (col in 0 until w) {
                        out[pos++] = y.get(base + col * yPixelStride)
                    }
                }
                for (row in 0 until uvH) {
                    val uBase = row * uRowStride
                    val vBase = row * vRowStride
                    for (col in 0 until uvW) {
                        out[pos++] = v.get(vBase + col * vPixelStride)
                        out[pos++] = u.get(uBase + col * uPixelStride)
                    }
                }
            }
            90 -> {
                for (row in 0 until h) {
                    val base = row * yRowStride
                    val outX = h - 1 - row
                    for (col in 0 until w) {
                        out[col * outW + outX] = y.get(base + col * yPixelStride)
                    }
                }
                for (cy in 0 until uvH) {
                    val uBase = cy * uRowStride
                    val vBase = cy * vRowStride
                    val outCx = uvH - 1 - cy
                    for (cx in 0 until uvW) {
                        val outIndex = ySize + (cx * outUvW + outCx) * 2
                        out[outIndex] = v.get(vBase + cx * vPixelStride)
                        out[outIndex + 1] = u.get(uBase + cx * uPixelStride)
                    }
                }
            }
            180 -> {
                for (row in 0 until h) {
                    val base = row * yRowStride
                    val outRowBase = (h - 1 - row) * outW
                    for (col in 0 until w) {
                        out[outRowBase + (w - 1 - col)] = y.get(base + col * yPixelStride)
                    }
                }
                for (cy in 0 until uvH) {
                    val uBase = cy * uRowStride
                    val vBase = cy * vRowStride
                    val outRowBase = ySize + (uvH - 1 - cy) * outUvW * 2
                    for (cx in 0 until uvW) {
                        val outIndex = outRowBase + (uvW - 1 - cx) * 2
                        out[outIndex] = v.get(vBase + cx * vPixelStride)
                        out[outIndex + 1] = u.get(uBase + cx * uPixelStride)
                    }
                }
            }
            else -> { // 270 clockwise
                for (row in 0 until h) {
                    val base = row * yRowStride
                    for (col in 0 until w) {
                        out[(w - 1 - col) * outW + row] = y.get(base + col * yPixelStride)
                    }
                }
                for (cy in 0 until uvH) {
                    val uBase = cy * uRowStride
                    val vBase = cy * vRowStride
                    for (cx in 0 until uvW) {
                        val outIndex = ySize + ((uvW - 1 - cx) * outUvW + cy) * 2
                        out[outIndex] = v.get(vBase + cx * vPixelStride)
                        out[outIndex + 1] = u.get(uBase + cx * uPixelStride)
                    }
                }
            }
        }
        return Nv21Frame(out, outW, outH)
    }
}
