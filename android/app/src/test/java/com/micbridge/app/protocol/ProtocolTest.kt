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
        assertEquals(11, Protocol.MAX_TYPE)
        for (type in 1..11) {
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
        val type12 = expectProtocolException { Protocol.encodeFrame(12, 0L) }
        assertEquals(ProtocolErrorKind.UNKNOWN_TYPE, type12.kind)
        assertEquals(12L, type12.value)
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
        bytes[3] = 12
        val error = expectProtocolException { Protocol.parseHeader(bytes) }
        assertEquals(ProtocolErrorKind.UNKNOWN_TYPE, error.kind)
        assertEquals(12L, error.value)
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
        assertTrue(json.contains("\"version\":\"2.0.0\""))
        assertTrue(json.contains("\"device\":\"Pixel 8\""))
        assertTrue(json.contains("\"sampleRate\":48000"))
        assertTrue(json.contains("\"channels\":1"))
        assertTrue(json.contains("\"bits\":16"))
        assertTrue(json.contains("\"frameSamples\":960"))
        assertTrue(json.contains("\"features\":[\"pcAudio\",\"video\"]"))
    }

    @Test
    fun appVersionIs200() {
        assertEquals("2.0.0", Protocol.APP_VERSION)
        assertEquals("pcAudio", Protocol.FEATURE_PC_AUDIO)
        assertEquals("video", Protocol.FEATURE_VIDEO)
    }

    @Test
    fun ackVideoPortRequiresFeatureAndValidPort() {
        val withVideo = "{\"ok\":true,\"features\":[\"pcAudio\",\"video\"],\"videoPort\":47801}"
        assertEquals(47801, Protocol.parseAckVideoPort(withVideo))
        assertEquals(47801, Protocol.videoPortFromAck(withVideo))
        assertEquals(listOf("pcAudio", "video"), Protocol.parseAckFeatures(withVideo))

        // Old server without video feature/port: audio still works, video unavailable (0).
        assertEquals(0, Protocol.videoPortFromAck("{\"ok\":true,\"features\":[\"pcAudio\"]}"))
        assertEquals(0, Protocol.videoPortFromAck("{\"ok\":true}"))
        // Feature without port or port without feature means video unavailable.
        assertEquals(0, Protocol.videoPortFromAck("{\"ok\":true,\"features\":[\"pcAudio\",\"video\"]}"))
        assertEquals(0, Protocol.videoPortFromAck("{\"ok\":true,\"features\":[\"pcAudio\"],\"videoPort\":47801}"))
        // Invalid ports are rejected and yield 0.
        assertEquals(0, Protocol.videoPortFromAck("{\"ok\":true,\"features\":[\"video\"],\"videoPort\":0}"))
        assertEquals(0, Protocol.videoPortFromAck("{\"ok\":true,\"features\":[\"video\"],\"videoPort\":65536}"))
        assertEquals(0, Protocol.videoPortFromAck("{\"ok\":true,\"features\":[\"video\"],\"videoPort\":-1}"))
        assertEquals(0, Protocol.videoPortFromAck("{\"ok\":true,\"features\":[\"video\"],\"videoPort\":\"47801\"}"))
        assertEquals(0, Protocol.videoPortFromAck("{\"ok\":true,\"features\":[\"video\"],\"videoPort\":47801.5}"))
        assertEquals(0, Protocol.videoPortFromAck("{\"ok\":true,\"features\":[\"video\"],\"videoPort\":true}"))
        assertEquals(0, Protocol.videoPortFromAck("not json"))
        assertEquals(0, Protocol.videoPortFromAck(""))
        // Only the top-level videoPort counts.
        assertEquals(
            0,
            Protocol.videoPortFromAck("{\"nested\":{\"videoPort\":47801},\"features\":[\"video\"]}")
        )
        assertEquals(
            47801,
            Protocol.videoPortFromAck("{\"note\":\"x}\",\"features\":[\"video\"],\"videoPort\":47801}")
        )
        // Boundary values.
        assertEquals(1, Protocol.videoPortFromAck("{\"features\":[\"video\"],\"videoPort\":1}"))
        assertEquals(65535, Protocol.videoPortFromAck("{\"features\":[\"video\"],\"videoPort\":65535}"))
    }

    @Test
    fun speakerFrameIsSingleByte() {
        val onBytes = Protocol.encodeSpeakerFrame(7L, true)
        assertEquals(12 + 1, onBytes.size)
        val on = Protocol.decodeFrame(onBytes)
        assertEquals(Protocol.TYPE_SPEAKER, on.type)
        assertEquals(9, on.type)
        assertEquals(7L, on.seq)
        assertArrayEquals(byteArrayOf(1), on.payload)
        assertTrue(Protocol.validateSpeakerPayload(on.payload))

        val off = Protocol.decodeFrame(Protocol.encodeSpeakerFrame(8L, false))
        assertEquals(Protocol.TYPE_SPEAKER, off.type)
        assertArrayEquals(byteArrayOf(0), off.payload)
        assertEquals(false, Protocol.validateSpeakerPayload(off.payload))
    }

    @Test
    fun invalidSpeakerPayloadIsRejected() {
        val empty = expectProtocolException { Protocol.validateSpeakerPayload(ByteArray(0)) }
        assertEquals(ProtocolErrorKind.BAD_SPEAKER_SIZE, empty.kind)
        val two = expectProtocolException { Protocol.validateSpeakerPayload(byteArrayOf(1, 0)) }
        assertEquals(ProtocolErrorKind.BAD_SPEAKER_SIZE, two.kind)
        assertEquals(2L, two.value)
        val badValue = expectProtocolException { Protocol.validateSpeakerPayload(byteArrayOf(2)) }
        assertEquals(ProtocolErrorKind.BAD_SPEAKER_SIZE, badValue.kind)
        assertEquals(2L, badValue.value)
    }

    @Test
    fun pcAudioRequiresExactly1920Bytes() {
        val pcm = ByteArray(1920) { (it % 100).toByte() }
        Protocol.validatePcAudioPayload(pcm)
        val bytes = Protocol.encodeFrame(Protocol.TYPE_PC_AUDIO, 5L, pcm)
        val frame = Protocol.decodeFrame(bytes)
        assertEquals(Protocol.TYPE_PC_AUDIO, frame.type)
        assertEquals(10, frame.type)
        assertEquals(5L, frame.seq)
        assertEquals(1920, frame.payload.size)
        Protocol.validatePcAudioPayload(frame.payload)

        val small = expectProtocolException { Protocol.validatePcAudioPayload(ByteArray(1919)) }
        assertEquals(ProtocolErrorKind.BAD_PC_AUDIO_SIZE, small.kind)
        assertEquals(1920L, small.value)
        assertEquals(1919L, small.secondValue)
        val big = expectProtocolException { Protocol.validatePcAudioPayload(ByteArray(1921)) }
        assertEquals(ProtocolErrorKind.BAD_PC_AUDIO_SIZE, big.kind)
        assertEquals(1921L, big.secondValue)
    }

    @Test
    fun speakerStatusPayloadLimitIs1024Bytes() {
        Protocol.validateSpeakerStatusPayload(ByteArray(1) { '{'.code.toByte() })
        Protocol.validateSpeakerStatusPayload(ByteArray(1024) { ' '.code.toByte() })
        val empty = expectProtocolException { Protocol.validateSpeakerStatusPayload(ByteArray(0)) }
        assertEquals(ProtocolErrorKind.BAD_SPEAKER_STATUS, empty.kind)
        assertEquals(0L, empty.value)
        val tooBig = expectProtocolException { Protocol.validateSpeakerStatusPayload(ByteArray(1025)) }
        assertEquals(ProtocolErrorKind.BAD_SPEAKER_STATUS, tooBig.kind)
        assertEquals(1025L, tooBig.value)
    }

    @Test
    fun ackFeaturesAreParsedLeniently() {
        assertEquals(listOf("pcAudio"), Protocol.parseAckFeatures("{\"ok\":true,\"features\":[\"pcAudio\"]}"))
        assertTrue(Protocol.supportsPcAudio("{\"ok\":true,\"features\":[\"pcAudio\"]}"))
        assertEquals(listOf("pcAudio", "other"), Protocol.parseAckFeatures("{\"features\": [ \"pcAudio\" , \"other\" ] }"))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("{\"ok\":true,\"features\":[]}"))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("{\"ok\":true}"))
        assertTrue(!Protocol.supportsPcAudio("{\"ok\":true}"))

        // Invalid types / malformed values must yield an empty list without throwing.
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("{\"features\":\"pcAudio\"}"))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("{\"features\":1}"))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("{\"features\":true}"))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("{\"features\":null}"))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("{\"features\":{}}"))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("{\"features\":[\"pcAudio\",1]}"))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("{\"features\":[true]}"))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("{\"features\":[{}]}"))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("{\"features\":[\"pcAudio\""))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures("not json"))
        assertEquals(emptyList<String>(), Protocol.parseAckFeatures(""))
    }

    @Test
    fun ackFeaturesOnlyReadsTopLevelField() {
        // Nested "features" inside another object must not be treated as the top-level field.
        assertEquals(
            emptyList<String>(),
            Protocol.parseAckFeatures("{\"nested\":{\"features\":[\"pcAudio\"]},\"ok\":true}")
        )
        assertEquals(
            listOf("pcAudio"),
            Protocol.parseAckFeatures("{\"nested\":{\"a\":[1,2]},\"features\":[\"pcAudio\"],\"ok\":true}")
        )
        // Escaped strings and whitespace before the key.
        assertEquals(
            listOf("pcAudio", "a\"b"),
            Protocol.parseAckFeatures(" { \"note\" : \"x}y]\" , \"features\" : [ \"pcAudio\" , \"a\\\"b\" ] } ")
        )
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
