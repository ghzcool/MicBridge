package com.micbridge.app.video

/** Pure YUV_420_888 (planar, with arbitrary row/pixel strides) to NV21 converter. */
object YuvConverter {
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
    ): ByteArray {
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
        return out
    }
}
