package com.micbridge.app.protocol

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Test

class ProtocolTest {

    private fun expectProtocolException(block: () -> Unit): ProtocolException {
        try {
            block()
        } catch (e: ProtocolException) {
            return e
        }
        fail("Expected ProtocolException")
        throw AssertionError("unreachable")
    }

    @Test
    fun headerLayoutIsLittleEndian() {
        val payload = "{}".toByteArray(Charsets.UTF_8)
        val frame = Protocol.encodeFrame(Protocol.TYPE_HELLO, 0L, payload)
        assertEquals(14, frame.size)
        assertEquals(0x4D.toByte(), frame[0])
        assertEquals(0x42.toByte(), frame[1])
        assertEquals(1.toByte(), frame[2])
        assertEquals(1.toByte(), frame[3])
        // Seq = 0
        assertEquals(0.toByte(), frame[4])
        assertEquals(0.toByte(), frame[5])
        assertEquals(0.toByte(), frame[6])
        assertEquals(0.toByte(), frame[7])
        // Length = 2
        assertEquals(2.toByte(), frame[8])
        assertEquals(0.toByte(), frame[9])
        assertEquals(0.toByte(), frame[10])
        assertEquals(0.toByte(), frame[11])
        assertArrayEquals(payload, frame.copyOfRange(12, 14))
    }

    @Test
    fun seqFieldIsUint32LittleEndian() {
        val frame = Protocol.encodeFrame(Protocol.TYPE_PING, 0x01020304L)
        assertEquals(12, frame.size)
        assertEquals(0x04.toByte(), frame[4])
        assertEquals(0x03.toByte(), frame[5])
        assertEquals(0x02.toByte(), frame[6])
        assertEquals(0x01.toByte(), frame[7])
        assertEquals(0L, Protocol.readUInt32LE(frame, 8))

        val max = Protocol.encodeFrame(Protocol.TYPE_PONG, 0xFFFFFFFFL)
        assertEquals(0xFF.toByte(), max[4])
        assertEquals(0xFF.toByte(), max[5])
        assertEquals(0xFF.toByte(), max[6])
        assertEquals(0xFF.toByte(), max[7])
        val decoded = Protocol.decodeFrame(max)
        assertEquals(0xFFFFFFFFL, decoded.seq)
    }

    @Test
    fun nextSeqWrapsAt2Pow32() {
        assertEquals(1L, Protocol.nextSeq(0L))
        assertEquals(2L, Protocol.nextSeq(1L))
        assertEquals(0L, Protocol.nextSeq(0xFFFFFFFFL))
        assertEquals(1L, Protocol.nextSeq(0L))
    }

    @Test
    fun allFrameTypesRoundTrip() {
        for (type in 1..8) {
            val payload = byteArrayOf(type.toByte(), 7, 9)
            val bytes = Protocol.encodeFrame(type, type.toLong() * 1000L, payload)
            val frame = Protocol.decodeFrame(bytes)
            assertEquals(type, frame.type)
            assertEquals(type.toLong() * 1000L, frame.seq)
            assertArrayEquals(payload, frame.payload)
        }
    }

    @Test
    fun audioFrameIs1920BytesAndRoundTrips() {
        val pcm = ByteArray(Protocol.AUDIO_FRAME_BYTES) { i -> (i % 251).toByte() }
        assertEquals(1920, Protocol.AUDIO_FRAME_BYTES)
        val bytes = Protocol.encodeAudioFrame(42L, pcm)
        assertEquals(12 + 1920, bytes.size)
        val frame = Protocol.decodeFrame(bytes)
        assertEquals(Protocol.TYPE_AUDIO, frame.type)
        assertEquals(42L, frame.seq)
        assertEquals(1920, frame.payload.size)
        assertArrayEquals(pcm, frame.payload)
    }

    @Test
    fun audioFrameWithWrongPayloadSizeIsRejected() {
        val tooSmall = expectProtocolException { Protocol.encodeAudioFrame(1L, ByteArray(1919)) }
        assertEquals(ProtocolErrorKind.BAD_AUDIO_SIZE, tooSmall.kind)
        assertEquals(1920L, tooSmall.value)
        assertEquals(1919L, tooSmall.secondValue)
        assertEquals("bad_audio_size", tooSmall.kind.wire)

        val tooBig = expectProtocolException { Protocol.encodeAudioFrame(1L, ByteArray(1921)) }
        assertEquals(ProtocolErrorKind.BAD_AUDIO_SIZE, tooBig.kind)
        assertEquals(1921L, tooBig.secondValue)
    }

    @Test
    fun stateFramePayloadIsSingleByte() {
        val on = Protocol.decodeFrame(Protocol.encodeStateFrame(5L, true))
        assertEquals(Protocol.TYPE_STATE, on.type)
        assertEquals(5L, on.seq)
        assertEquals(1, on.payload.size)
        assertEquals(1.toByte(), on.payload[0])

        val off = Protocol.decodeFrame(Protocol.encodeStateFrame(6L, false))
        assertEquals(1, off.payload.size)
        assertEquals(0.toByte(), off.payload[0])
    }

    @Test
    fun maxPayloadIsAcceptedAndLargerRejected() {
        val payload = ByteArray(Protocol.MAX_PAYLOAD) { 1 }
        val bytes = Protocol.encodeFrame(Protocol.TYPE_HELLO, 3L, payload)
        assertEquals(12 + 16384, bytes.size)
        assertEquals(16384, Protocol.decodeFrame(bytes).payload.size)
        val error = expectProtocolException {
            Protocol.encodeFrame(Protocol.TYPE_HELLO, 3L, ByteArray(Protocol.MAX_PAYLOAD + 1))
        }
        assertEquals(ProtocolErrorKind.PAYLOAD_TOO_LARGE, error.kind)
        assertEquals(16385L, error.value)
    }

    @Test
    fun unknownTypeIsRejected() {
        val type0 = expectProtocolException { Protocol.encodeFrame(0, 0L) }
        assertEquals(ProtocolErrorKind.UNKNOWN_TYPE, type0.kind)
        assertEquals(0L, type0.value)
        val type9 = expectProtocolException { Protocol.encodeFrame(9, 0L) }
        assertEquals(ProtocolErrorKind.UNKNOWN_TYPE, type9.kind)
        assertEquals(9L, type9.value)
    }

    @Test
    fun parseHeaderRejectsBadMagic() {
        val bytes = Protocol.encodeFrame(Protocol.TYPE_PING, 0L)
        bytes[0] = 0x00
        assertEquals(ProtocolErrorKind.BAD_MAGIC, expectProtocolException { Protocol.parseHeader(bytes) }.kind)
    }

    @Test
    fun parseHeaderRejectsBadVersion() {
        val bytes = Protocol.encodeFrame(Protocol.TYPE_PING, 0L)
        bytes[2] = 2
        val error = expectProtocolException { Protocol.parseHeader(bytes) }
        assertEquals(ProtocolErrorKind.UNSUPPORTED_VERSION, error.kind)
        assertEquals(2L, error.value)
    }

    @Test
    fun parseHeaderRejectsUnknownType() {
        val bytes = Protocol.encodeFrame(Protocol.TYPE_PING, 0L)
        bytes[3] = 9
        val error = expectProtocolException { Protocol.parseHeader(bytes) }
        assertEquals(ProtocolErrorKind.UNKNOWN_TYPE, error.kind)
        assertEquals(9L, error.value)
    }

    @Test
    fun parseHeaderRejectsTooLargeLength() {
        val bytes = Protocol.encodeFrame(Protocol.TYPE_PING, 0L)
        Protocol.writeUInt32LE(bytes, 8, 16385L)
        val error = expectProtocolException { Protocol.parseHeader(bytes) }
        assertEquals(ProtocolErrorKind.TOO_LARGE_LENGTH, error.kind)
        assertEquals(16385L, error.value)
    }

    @Test
    fun decodeFrameRejectsLengthMismatch() {
        val bytes = Protocol.encodeFrame(Protocol.TYPE_HELLO, 0L, byteArrayOf(1, 2, 3))
        assertEquals(
            ProtocolErrorKind.LENGTH_MISMATCH,
            expectProtocolException { Protocol.decodeFrame(bytes.copyOf(bytes.size - 1)) }.kind
        )
        assertEquals(
            ProtocolErrorKind.LENGTH_MISMATCH,
            expectProtocolException { Protocol.decodeFrame(bytes.copyOf(Protocol.HEADER_SIZE + 4)) }.kind
        )
    }

    @Test
    fun parseHeaderRejectsShortBuffer() {
        assertEquals(
            ProtocolErrorKind.SHORT_HEADER,
            expectProtocolException { Protocol.parseHeader(ByteArray(11)) }.kind
        )
    }

    @Test
    fun helloJsonContainsRequiredFields() {
        val json = Protocol.buildHelloJson("Pixel 8")
        assertTrue(json.contains("\"app\":\"MicBridge\""))
        assertTrue(json.contains("\"version\":\"1.0.0\""))
        assertTrue(json.contains("\"device\":\"Pixel 8\""))
        assertTrue(json.contains("\"sampleRate\":48000"))
        assertTrue(json.contains("\"channels\":1"))
        assertTrue(json.contains("\"bits\":16"))
        assertTrue(json.contains("\"frameSamples\":960"))
    }

    @Test
    fun helloJsonEscapesDeviceName() {
        val json = Protocol.buildHelloJson("My \"Phone\" \\ 5G\n")
        assertTrue(json.contains("\"device\":\"My \\\"Phone\\\" \\\\ 5G\\n\""))
    }

    @Test
    fun pcmRmsIsComputedForSignedSamples() {
        // 4 samples: 1000, -1000, 32767, -32768
        val pcm = byteArrayOf(
            0xE8.toByte(), 0x03, // 1000
            0x18.toByte(), 0xFC.toByte(), // -1000
            0xFF.toByte(), 0x7F, // 32767
            0x00.toByte(), 0x80.toByte() // -32768
        )
        val rms = Protocol.pcm16LeRms(pcm)
        val expected = kotlin.math.sqrt((1000.0 * 1000 + 1000.0 * 1000 + 32767.0 * 32767 + 32768.0 * 32768) / 4)
        assertEquals(expected, rms, 0.001)
        assertEquals(0.0, Protocol.pcm16LeRms(byteArrayOf(0, 0, 0, 0)), 0.0)
        assertNotNull(rms)
    }
}
