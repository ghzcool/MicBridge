package com.micbridge.app.video

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.fail
import org.junit.Test
import java.nio.ByteBuffer

class YuvConverterRotatedTest {

    /** 4x2 frame: Y rows [1..4], [5..8]; VU blocks [10,20] and [30,40]. */
    private val width = 4
    private val height = 2
    private val y = byteArrayOf(1, 2, 3, 4, 5, 6, 7, 8)
    private val u = byteArrayOf(20, 40)
    private val v = byteArrayOf(10, 30)

    private fun reference(rotation: Int): Nv21Frame {
        val nv21 = YuvConverter.toNv21(
            width, height,
            y, width, 1,
            u, 2, 1,
            v, 2, 1
        )
        val rotated = Nv21Rotator.rotate(nv21.data, nv21.width, nv21.height, rotation)
        return Nv21Frame(rotated.data, rotated.width, rotated.height)
    }

    private fun convert(
        rotation: Int,
        srcWidth: Int = width,
        srcHeight: Int = height,
        yBuf: ByteArray = y,
        yRowStride: Int = width,
        yPixelStride: Int = 1,
        uBuf: ByteArray = u,
        uRowStride: Int = 2,
        uPixelStride: Int = 1,
        vBuf: ByteArray = v,
        vRowStride: Int = 2,
        vPixelStride: Int = 1
    ): Nv21Frame {
        val w = srcWidth and 1.inv()
        val h = srcHeight and 1.inv()
        val out = ByteArray(w * h * 3 / 2)
        return YuvConverter.convertRotated(
            srcWidth, srcHeight,
            ByteBuffer.wrap(yBuf), yRowStride, yPixelStride,
            ByteBuffer.wrap(uBuf), uRowStride, uPixelStride,
            ByteBuffer.wrap(vBuf), vRowStride, vPixelStride,
            rotation, out
        )
    }

    @Test
    fun zeroRotationMatchesReferencePath() {
        val expected = reference(0)
        val actual = convert(0)
        assertEquals(expected.width, actual.width)
        assertEquals(expected.height, actual.height)
        assertArrayEquals(expected.data, actual.data)
    }

    @Test
    fun allRotationsMatchReferencePathOnSmallFrame() {
        for (rotation in listOf(0, 90, 180, 270)) {
            val expected = reference(rotation)
            val actual = convert(rotation)
            assertEquals("width for $rotation", expected.width, actual.width)
            assertEquals("height for $rotation", expected.height, actual.height)
            assertArrayEquals("data for $rotation", expected.data, actual.data)
        }
        val r90 = convert(90)
        assertEquals(2, r90.width)
        assertEquals(4, r90.height)
        assertArrayEquals(
            byteArrayOf(5, 1, 6, 2, 7, 3, 8, 4, 10, 20, 30, 40),
            r90.data
        )
        val r270 = convert(270)
        assertEquals(2, r270.width)
        assertEquals(4, r270.height)
        assertArrayEquals(
            byteArrayOf(4, 8, 3, 7, 2, 6, 1, 5, 30, 40, 10, 20),
            r270.data
        )
    }

    @Test
    fun paddedRowStrideMatchesReferenceForAllRotations() {
        val w = 4
        val h = 4
        val yStride = 6
        val yPadded = ByteArray(yStride * h) { 0x7F }
        for (row in 0 until h) {
            for (col in 0 until w) {
                yPadded[row * yStride + col] = (row * w + col + 1).toByte()
            }
        }
        // UV rowStride 4 (2 padding bytes per UV row), 2x2 blocks.
        val uStride = 4
        val uPadded = byteArrayOf(20, 22, 0, 0, 24, 26, 0, 0)
        val vPadded = byteArrayOf(10, 12, 0, 0, 14, 16, 0, 0)
        for (rotation in listOf(0, 90, 180, 270)) {
            val refNv21 = YuvConverter.toNv21(
                w, h,
                yPadded, yStride, 1,
                uPadded, uStride, 1,
                vPadded, uStride, 1
            )
            val refRotated = Nv21Rotator.rotate(refNv21.data, refNv21.width, refNv21.height, rotation)
            val actual = convert(
                rotation,
                srcWidth = w,
                srcHeight = h,
                yBuf = yPadded,
                yRowStride = yStride,
                yPixelStride = 1,
                uBuf = uPadded,
                uRowStride = uStride,
                uPixelStride = 1,
                vBuf = vPadded,
                vRowStride = uStride,
                vPixelStride = 1
            )
            assertEquals("width for $rotation", refRotated.width, actual.width)
            assertEquals("height for $rotation", refRotated.height, actual.height)
            assertArrayEquals("data for $rotation", refRotated.data, actual.data)
        }
    }

    @Test
    fun interleavedUvPixelStrideTwoMatchesReferenceForAllRotations() {
        val w = 4
        val h = 4
        val yStride = 4
        val yTight = ByteArray(w * h) { i -> (i + 1).toByte() }
        // Semi-planar UV: pixelStride=2, rowStride=8 (4 bytes per row of 2 chroma samples).
        // U plane has U at even offsets, V plane has V at even offsets (CameraX layout).
        val uvRowStride = 8
        val uPlane = byteArrayOf(
            20, 0, 22, 0, 0, 0, 0, 0,
            24, 0, 26, 0, 0, 0, 0, 0
        )
        val vPlane = byteArrayOf(
            10, 0, 12, 0, 0, 0, 0, 0,
            14, 0, 16, 0, 0, 0, 0, 0
        )
        for (rotation in listOf(0, 90, 180, 270)) {
            val refNv21 = YuvConverter.toNv21(
                w, h,
                yTight, yStride, 1,
                uPlane, uvRowStride, 2,
                vPlane, uvRowStride, 2
            )
            val refRotated = Nv21Rotator.rotate(refNv21.data, refNv21.width, refNv21.height, rotation)
            val actual = convert(
                rotation,
                srcWidth = w,
                srcHeight = h,
                yBuf = yTight,
                yRowStride = yStride,
                yPixelStride = 1,
                uBuf = uPlane,
                uRowStride = uvRowStride,
                uPixelStride = 2,
                vBuf = vPlane,
                vRowStride = uvRowStride,
                vPixelStride = 2
            )
            assertEquals("width for $rotation", refRotated.width, actual.width)
            assertEquals("height for $rotation", refRotated.height, actual.height)
            assertArrayEquals("data for $rotation", refRotated.data, actual.data)
        }
    }

    @Test
    fun oddDimensionsAreCroppedLikeReferencePath() {
        val w = 5
        val h = 5
        val yOdd = ByteArray(w * h) { 1 }
        val uOdd = ByteArray(3 * 3) { 2 }
        val vOdd = ByteArray(3 * 3) { 3 }
        for (rotation in listOf(0, 90, 180, 270)) {
            val refNv21 = YuvConverter.toNv21(
                w, h,
                yOdd, w, 1,
                uOdd, 3, 1,
                vOdd, 3, 1
            )
            val refRotated = Nv21Rotator.rotate(refNv21.data, refNv21.width, refNv21.height, rotation)
            val actual = convert(
                rotation,
                srcWidth = w,
                srcHeight = h,
                yBuf = yOdd,
                yRowStride = w,
                yPixelStride = 1,
                uBuf = uOdd,
                uRowStride = 3,
                uPixelStride = 1,
                vBuf = vOdd,
                vRowStride = 3,
                vPixelStride = 1
            )
            assertEquals(4, refRotated.width)
            assertEquals(4, refRotated.height)
            assertEquals(4, actual.width)
            assertEquals(4, actual.height)
            assertArrayEquals("data for $rotation", refRotated.data, actual.data)
            assertEquals(actual.width * actual.height * 3 / 2, actual.data.size)
        }
    }

    @Test
    fun invalidOutputBufferSizeIsRejected() {
        try {
            YuvConverter.convertRotated(
                width, height,
                ByteBuffer.wrap(y), width, 1,
                ByteBuffer.wrap(u), 2, 1,
                ByteBuffer.wrap(v), 2, 1,
                90,
                ByteArray(width * height * 3 / 2 - 1)
            )
            fail("Expected IllegalArgumentException")
        } catch (_: IllegalArgumentException) {
        }
        try {
            YuvConverter.convertRotated(
                width, height,
                ByteBuffer.wrap(y), width, 1,
                ByteBuffer.wrap(u), 2, 1,
                ByteBuffer.wrap(v), 2, 1,
                45,
                ByteArray(width * height * 3 / 2)
            )
            fail("Expected IllegalArgumentException")
        } catch (_: IllegalArgumentException) {
        }
    }
}
