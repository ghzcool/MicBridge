package com.micbridge.app.video

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Test

class YuvConverterTest {

    @Test
    fun convertsTightlyPackedYuvToNv21() {
        // 4x4 image: Y = 0..15, U = 100, 101, 102, 103 (2x2), V = 200, 201, 202, 203 (2x2)
        val width = 4
        val height = 4
        val y = ByteArray(width * height) { i -> (i + 1).toByte() }
        val u = byteArrayOf(100, 101, 102, 103)
        val v = byteArrayOf(200.toByte(), 201.toByte(), 202.toByte(), 203.toByte())
        val nv21 = YuvConverter.yuv420ToNv21(
            width, height,
            y, width, 1,
            u, 2, 1,
            v, 2, 1
        )
        assertEquals(width * height * 3 / 2, nv21.size)
        assertArrayEquals(y, nv21.copyOfRange(0, 16))
        // VU interleaved in row-major order.
        assertArrayEquals(
            byteArrayOf(200.toByte(), 100, 201.toByte(), 101, 202.toByte(), 102, 203.toByte(), 103),
            nv21.copyOfRange(16, 24)
        )
    }

    @Test
    fun respectsRowStridesWithPadding() {
        // 4x4 Y with rowStride 6 (2 padding bytes per row)
        val y = ByteArray(4 * 6) { 0x7F }
        val values = listOf(
            listOf(1, 2, 3, 4),
            listOf(5, 6, 7, 8),
            listOf(9, 10, 11, 12),
            listOf(13, 14, 15, 16)
        )
        for (row in 0 until 4) {
            for (col in 0 until 4) {
                y[row * 6 + col] = values[row][col].toByte()
            }
        }
        // U/V with rowStride 4 (2 padding bytes per UV row), 2 UV rows
        val u = byteArrayOf(100, 101, 0, 0, 102, 103, 0, 0)
        val v = byteArrayOf(200.toByte(), 201.toByte(), 0, 0, 202.toByte(), 203.toByte(), 0, 0)
        val nv21 = YuvConverter.yuv420ToNv21(
            4, 4,
            y, 6, 1,
            u, 4, 1,
            v, 4, 1
        )
        assertArrayEquals(
            byteArrayOf(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16),
            nv21.copyOfRange(0, 16)
        )
        assertArrayEquals(
            byteArrayOf(200.toByte(), 100, 201.toByte(), 101, 202.toByte(), 102, 203.toByte(), 103),
            nv21.copyOfRange(16, 24)
        )
    }

    @Test
    fun respectsInterleavedPixelStrideTwo() {
        // 4x4: Y pixelStride 2 (every second byte), UV pixelStride 2 (semi-planar NV12-like planes)
        val y = ByteArray(4 * 8)
        var value = 1
        for (row in 0 until 4) {
            for (col in 0 until 4) {
                y[row * 8 + col * 2] = value.toByte()
                value++
            }
        }
        // U plane has U at even indexes, V at odd indexes of the shared buffer; rowStride 4 for 2 UV cols.
        val u = byteArrayOf(100, 200.toByte(), 101, 201.toByte(), 102, 202.toByte(), 103, 203.toByte())
        val v = byteArrayOf(200.toByte(), 100, 201.toByte(), 101, 202.toByte(), 102, 203.toByte(), 103)
        val nv21 = YuvConverter.yuv420ToNv21(
            4, 4,
            y, 8, 2,
            u, 4, 2,
            v, 4, 2
        )
        assertArrayEquals(
            byteArrayOf(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16),
            nv21.copyOfRange(0, 16)
        )
        assertArrayEquals(
            byteArrayOf(200.toByte(), 100, 201.toByte(), 101, 202.toByte(), 102, 203.toByte(), 103),
            nv21.copyOfRange(16, 24)
        )
    }

    @Test
    fun oddDimensionsAreRoundedDownToEven() {
        val y = ByteArray(5 * 5) { 1 }
        val u = ByteArray(3 * 3) { 2 }
        val v = ByteArray(3 * 3) { 3 }
        val nv21 = YuvConverter.yuv420ToNv21(
            5, 5,
            y, 5, 1,
            u, 3, 1,
            v, 3, 1
        )
        assertEquals(4 * 4 * 3 / 2, nv21.size)
    }

    @Test
    fun toNv21ReturnsDimensionsMatchingBufferSize() {
        val y = ByteArray(5 * 5) { 1 }
        val u = ByteArray(3 * 3) { 2 }
        val v = ByteArray(3 * 3) { 3 }
        val frame = YuvConverter.toNv21(
            5, 5,
            y, 5, 1,
            u, 3, 1,
            v, 3, 1
        )
        assertEquals(4, frame.width)
        assertEquals(4, frame.height)
        assertEquals(frame.width * frame.height * 3 / 2, frame.data.size)
        // The returned dimensions must be accepted by the rotator without size mismatch.
        val rotated = Nv21Rotator.rotate(frame.data, frame.width, frame.height, 90)
        assertEquals(4, rotated.width)
        assertEquals(4, rotated.height)
    }
}
