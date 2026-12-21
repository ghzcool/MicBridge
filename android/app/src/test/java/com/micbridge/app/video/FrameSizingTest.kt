package com.micbridge.app.video

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Test

class FrameSizingTest {

    @Test
    fun framesWithinLimitsDoNotNeedDownscale() {
        assertFalse(FrameSizing.needsDownscale(1280, 720, 120_000))
        assertFalse(FrameSizing.needsDownscale(720, 1280, 120_000))
        assertFalse(FrameSizing.needsDownscale(1920, 1080, 3_000_000))
    }

    @Test
    fun oversizedDimensionsOrJpegNeedDownscale() {
        assertTrue(FrameSizing.needsDownscale(2560, 1440, 120_000))
        assertTrue(FrameSizing.needsDownscale(1080, 2400, 120_000))
        assertTrue(FrameSizing.needsDownscale(1280, 720, 3_000_001))
        assertTrue(FrameSizing.needsDownscale(2000, 100, 120_000))
    }

    @Test
    fun boundsPreserveOrientation() {
        assertEquals(FrameSize(1280, 720), FrameSizing.boundsFor(2560, 1440))
        assertEquals(FrameSize(720, 1280), FrameSizing.boundsFor(1080, 2400))
        assertEquals(FrameSize(1280, 720), FrameSizing.boundsFor(1000, 1000))
    }

    @Test
    fun fitWithinScalesOversizedFrames() {
        assertEquals(FrameSize(1280, 720), FrameSizing.fitWithin(2560, 1440, 1280, 720))
        assertEquals(FrameSize(576, 1280), FrameSizing.fitWithin(1080, 2400, 720, 1280))
        assertEquals(FrameSize(1280, 426), FrameSizing.fitWithin(3000, 1000, 1280, 720))
        assertEquals(FrameSize(960, 720), FrameSizing.fitWithin(2048, 1536, 1280, 720))
    }

    @Test
    fun fitWithinNeverUpscalesAndKeepsEvenDimensions() {
        assertEquals(FrameSize(1280, 720), FrameSizing.fitWithin(1280, 720, 1280, 720))
        assertEquals(FrameSize(720, 1280), FrameSizing.fitWithin(720, 1280, 720, 1280))
        assertEquals(FrameSize(640, 480), FrameSizing.fitWithin(640, 480, 1280, 720))
        assertEquals(FrameSize(640, 480), FrameSizing.fitWithin(641, 481, 1280, 720))
    }

    @Test
    fun fitWithinClampsToMinimumDimension() {
        assertEquals(FrameSize(1280, 16), FrameSizing.fitWithin(10000, 20, 1280, 720))
        assertEquals(FrameSize(16, 16), FrameSizing.fitWithin(10, 10, 1280, 720))
    }

    @Test
    fun fitWithinRejectsInvalidArguments() {
        try {
            FrameSizing.fitWithin(0, 720, 1280, 720)
            fail("Expected IllegalArgumentException")
        } catch (_: IllegalArgumentException) {
        }
        try {
            FrameSizing.fitWithin(1280, 720, 8, 720)
            fail("Expected IllegalArgumentException")
        } catch (_: IllegalArgumentException) {
        }
        assertTrue(true)
    }
}
