package com.micbridge.app.video

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertSame
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Test

class Nv21RotatorTest {

    /**
     * Synthetic 4x2 NV21 frame:
     * Y rows: [1, 2, 3, 4], [5, 6, 7, 8]
     * VU blocks (left to right): V=10,U=20 and V=30,U=40
     */
    private val width = 4
    private val height = 2
    private val source = byteArrayOf(
        1, 2, 3, 4,
        5, 6, 7, 8,
        10, 20, 30, 40
    )

    private fun expectIllegalArgument(block: () -> Unit) {
        try {
            block()
        } catch (_: IllegalArgumentException) {
            return
        }
        fail("Expected IllegalArgumentException")
    }

    @Test
    fun zeroDegreesReturnsSameFrame() {
        val result = Nv21Rotator.rotate(source, width, height, 0)
        assertEquals(width, result.width)
        assertEquals(height, result.height)
        assertArrayEquals(source, result.data)
        assertSame(source, result.data)
    }

    @Test
    fun rotate90SwapsDimensionsAndRotatesYAndVu() {
        val result = Nv21Rotator.rotate(source, width, height, 90)
        assertEquals(2, result.width)
        assertEquals(4, result.height)
        assertArrayEquals(
            byteArrayOf(
                5, 1,
                6, 2,
                7, 3,
                8, 4,
                10, 20, 30, 40
            ),
            result.data
        )
    }

    @Test
    fun rotate180FlipsYAndVu() {
        val result = Nv21Rotator.rotate(source, width, height, 180)
        assertEquals(4, result.width)
        assertEquals(2, result.height)
        assertArrayEquals(
            byteArrayOf(
                8, 7, 6, 5,
                4, 3, 2, 1,
                30, 40, 10, 20
            ),
            result.data
        )
    }

    @Test
    fun rotate270SwapsDimensionsAndRotatesOpposite() {
        val result = Nv21Rotator.rotate(source, width, height, 270)
        assertEquals(2, result.width)
        assertEquals(4, result.height)
        assertArrayEquals(
            byteArrayOf(
                4, 8,
                3, 7,
                2, 6,
                1, 5,
                30, 40, 10, 20
            ),
            result.data
        )
    }

    @Test
    fun fourRotationsBy90ReturnOriginal() {
        var current = Nv21Rotator.Rotated(source, width, height)
        repeat(4) {
            current = Nv21Rotator.rotate(current.data, current.width, current.height, 90)
        }
        assertEquals(width, current.width)
        assertEquals(height, current.height)
        assertArrayEquals(source, current.data)
    }

    @Test
    fun twoRotationsBy180ReturnOriginal() {
        val once = Nv21Rotator.rotate(source, width, height, 180)
        val twice = Nv21Rotator.rotate(once.data, once.width, once.height, 180)
        assertEquals(width, twice.width)
        assertEquals(height, twice.height)
        assertArrayEquals(source, twice.data)
    }

    @Test
    fun rotate90Then270ReturnsOriginal() {
        val rotated = Nv21Rotator.rotate(source, width, height, 90)
        val back = Nv21Rotator.rotate(rotated.data, rotated.width, rotated.height, 270)
        assertEquals(width, back.width)
        assertEquals(height, back.height)
        assertArrayEquals(source, back.data)
    }

    @Test
    fun degreesAreNormalizedAndNegativeAnglesWork() {
        assertEquals(0, Nv21Rotator.normalizeDegrees(0))
        assertEquals(90, Nv21Rotator.normalizeDegrees(90))
        assertEquals(180, Nv21Rotator.normalizeDegrees(-180))
        assertEquals(270, Nv21Rotator.normalizeDegrees(-90))
        assertEquals(90, Nv21Rotator.normalizeDegrees(450))
        assertEquals(0, Nv21Rotator.normalizeDegrees(720))

        val minus90 = Nv21Rotator.rotate(source, width, height, -90)
        val plus270 = Nv21Rotator.rotate(source, width, height, 270)
        assertEquals(plus270.width, minus90.width)
        assertEquals(plus270.height, minus90.height)
        assertArrayEquals(plus270.data, minus90.data)

        val plus450 = Nv21Rotator.rotate(source, width, height, 450)
        val plus90 = Nv21Rotator.rotate(source, width, height, 90)
        assertArrayEquals(plus90.data, plus450.data)
    }

    @Test
    fun rotatesChromaBlocksOnLargerFrame() {
        // 4x4 frame with distinct Y values and 4 distinct VU blocks.
        val w = 4
        val h = 4
        val y = ByteArray(16) { i -> (i + 1).toByte() }
        val vu = byteArrayOf(
            10, 20, 11, 21,
            12, 22, 13, 23
        )
        val nv21 = y + vu
        val result = Nv21Rotator.rotate(nv21, w, h, 90)
        assertEquals(4, result.width)
        assertEquals(4, result.height)
        // Clockwise 90: columns become rows from bottom to top.
        val expectedY = byteArrayOf(
            13, 9, 5, 1,
            14, 10, 6, 2,
            15, 11, 7, 3,
            16, 12, 8, 4
        )
        // Input VU blocks: (0,0)=[10,20], (1,0)=[11,21], (0,1)=[12,22], (1,1)=[13,23].
        // Rotated blocks: (0,0)=[12,22], (1,0)=[10,20], (0,1)=[13,23], (1,1)=[11,21].
        val expectedVu = byteArrayOf(
            12, 22, 10, 20,
            13, 23, 11, 21
        )
        assertArrayEquals(expectedY, result.data.copyOfRange(0, 16))
        assertArrayEquals(expectedVu, result.data.copyOfRange(16, 24))
    }

    @Test
    fun invalidArgumentsAreRejected() {
        expectIllegalArgument { Nv21Rotator.rotate(source, 3, 2, 90) }
        expectIllegalArgument { Nv21Rotator.rotate(source, 4, 1, 90) }
        expectIllegalArgument { Nv21Rotator.rotate(ByteArray(source.size - 1), width, height, 90) }
        expectIllegalArgument { Nv21Rotator.rotate(source, width, height, 45) }
        expectIllegalArgument { Nv21Rotator.normalizeDegrees(30) }
        assertTrue(source.isNotEmpty())
    }
}
