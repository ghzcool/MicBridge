package com.micbridge.app.video

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Test

class VideoProtocolTest {

    private fun expectProtocolException(block: () -> Unit): VideoProtocolException {
        try {
            block()
        } catch (e: VideoProtocolException) {
            return e
        }
        fail("Expected VideoProtocolException")
        throw AssertionError("unreachable")
    }

    @Test
    fun headerIs16BytesLittleEndian() {
        val payload = "{}".toByteArray(Charsets.UTF_8)
        val bytes = VideoProtocol.encodeFrame(VideoProtocol.TYPE_HELLO, 0L, payload, VideoProtocol.FLAG_CAMERA_ACTIVE)
        assertEquals(18, bytes.size)
        // Magic "MBV1"
        assertEquals(0x4D.toByte(), bytes[0])
        assertEquals(0x42.toByte(), bytes[1])
        assertEquals(0x56.toByte(), bytes[2])
        assertEquals(0x31.toByte(), bytes[3])
        assertEquals(1.toByte(), bytes[4])
        assertEquals(1.toByte(), bytes[5])
        assertEquals(0.toByte(), bytes[6])
        assertEquals(0.toByte(), bytes[7])
        // Seq = 0
        assertEquals(0.toByte(), bytes[8])
        assertEquals(0.toByte(), bytes[9])
        assertEquals(0.toByte(), bytes[10])
        assertEquals(0.toByte(), bytes[11])
        // Length = 2
        assertEquals(2.toByte(), bytes[12])
        assertEquals(0.toByte(), bytes[13])
        assertEquals(0.toByte(), bytes[14])
        assertEquals(0.toByte(), bytes[15])
        assertArrayEquals(payload, bytes.copyOfRange(16, 18))

        val decoded = VideoProtocol.decodeFrame(bytes)
        assertEquals(VideoProtocol.TYPE_HELLO, decoded.type)
        assertEquals(VideoProtocol.FLAG_CAMERA_ACTIVE, decoded.flags)
        assertEquals(0L, decoded.seq)
        assertArrayEquals(payload, decoded.payload)
    }

    @Test
    fun seqIsUint32LittleEndianAndWraps() {
        val bytes = VideoProtocol.encodeFrame(VideoProtocol.TYPE_PING, 0x01020304L)
        assertEquals(0x04.toByte(), bytes[8])
        assertEquals(0x03.toByte(), bytes[9])
        assertEquals(0x02.toByte(), bytes[10])
        assertEquals(0x01.toByte(), bytes[11])
        assertEquals(0L, VideoProtocol.readUInt32LE(bytes, 12))
        assertEquals(0L, VideoProtocol.nextSeq(0xFFFFFFFFL))
        assertEquals(2L, VideoProtocol.nextSeq(1L))
        val max = VideoProtocol.decodeFrame(VideoProtocol.encodeFrame(VideoProtocol.TYPE_PONG, 0xFFFFFFFFL))
        assertEquals(0xFFFFFFFFL, max.seq)
    }

    @Test
    fun allVideoTypesRoundTrip() {
        val types = listOf(
            VideoProtocol.TYPE_HELLO,
            VideoProtocol.TYPE_ACK,
            VideoProtocol.TYPE_FRAME,
            VideoProtocol.TYPE_PING,
            VideoProtocol.TYPE_PONG,
            VideoProtocol.TYPE_ERROR,
            VideoProtocol.TYPE_BYE
        )
        for (type in types) {
            val payload = byteArrayOf(type.toByte(), 7, 9)
            val bytes = VideoProtocol.encodeFrame(type, type.toLong() * 1000L, payload, 0)
            val frame = VideoProtocol.decodeFrame(bytes)
            assertEquals(type, frame.type)
            assertEquals(type.toLong() * 1000L, frame.seq)
            assertArrayEquals(payload, frame.payload)
        }
        assertEquals(1, VideoProtocol.TYPE_HELLO)
        assertEquals(2, VideoProtocol.TYPE_ACK)
        assertEquals(3, VideoProtocol.TYPE_FRAME)
        assertEquals(5, VideoProtocol.TYPE_PING)
        assertEquals(6, VideoProtocol.TYPE_PONG)
        assertEquals(7, VideoProtocol.TYPE_ERROR)
        assertEquals(8, VideoProtocol.TYPE_BYE)
        assertTrue(!VideoProtocol.isKnownType(0))
        assertTrue(!VideoProtocol.isKnownType(4))
        assertTrue(!VideoProtocol.isKnownType(9))
    }

    @Test
    fun unknownTypeBadMagicAndBadLengthAreRejected() {
        val unknown = expectProtocolException { VideoProtocol.encodeFrame(4, 0L) }
        assertEquals(VideoProtocolErrorKind.UNKNOWN_TYPE, unknown.kind)
        assertEquals(4L, unknown.value)

        val bytes = VideoProtocol.encodeFrame(VideoProtocol.TYPE_PING, 0L)
        val badMagic = bytes.copyOf()
        badMagic[3] = 0x32
        assertEquals(
            VideoProtocolErrorKind.BAD_MAGIC,
            expectProtocolException { VideoProtocol.parseHeader(badMagic) }.kind
        )
        val badType = bytes.copyOf()
        badType[4] = 4
        assertEquals(
            VideoProtocolErrorKind.UNKNOWN_TYPE,
            expectProtocolException { VideoProtocol.parseHeader(badType) }.kind
        )
        val tooLong = bytes.copyOf()
        VideoProtocol.writeUInt32LE(tooLong, 12, VideoProtocol.MAX_PAYLOAD + 1L)
        val lengthError = expectProtocolException { VideoProtocol.parseHeader(tooLong) }
        assertEquals(VideoProtocolErrorKind.TOO_LARGE_LENGTH, lengthError.kind)
        assertEquals(VideoProtocol.MAX_PAYLOAD + 1L, lengthError.value)
        assertEquals(
            VideoProtocolErrorKind.SHORT_HEADER,
            expectProtocolException { VideoProtocol.parseHeader(ByteArray(15)) }.kind
        )
        val hello = VideoProtocol.encodeFrame(VideoProtocol.TYPE_HELLO, 0L, byteArrayOf(1, 2, 3))
        assertEquals(
            VideoProtocolErrorKind.LENGTH_MISMATCH,
            expectProtocolException { VideoProtocol.decodeFrame(hello.copyOf(hello.size - 1)) }.kind
        )
        assertEquals(
            VideoProtocolErrorKind.LENGTH_MISMATCH,
            expectProtocolException { VideoProtocol.decodeFrame(hello.copyOf(16 + 4)) }.kind
        )
    }

    @Test
    fun maxPayloadIs4Million() {
        val max = ByteArray(VideoProtocol.MAX_PAYLOAD) { 1 }
        val bytes = VideoProtocol.encodeFrame(VideoProtocol.TYPE_FRAME, 1L, max)
        assertEquals(16 + 4_000_000, bytes.size)
        assertEquals(4_000_000, VideoProtocol.parseHeader(bytes).length)
        val error = expectProtocolException {
            VideoProtocol.encodeFrame(VideoProtocol.TYPE_FRAME, 1L, ByteArray(VideoProtocol.MAX_PAYLOAD + 1))
        }
        assertEquals(VideoProtocolErrorKind.TOO_LARGE_LENGTH, error.kind)
        assertEquals(4_000_001L, error.value)
    }

    @Test
    fun helloJsonHasRequiredFields() {
        val json = VideoProtocol.buildHelloJson("Pixel 8")
        assertTrue(json.contains("\"app\":\"MicBridge\""))
        assertTrue(json.contains("\"version\":\"2.1.0\""))
        assertTrue(json.contains("\"device\":\"Pixel 8\""))
        assertTrue(json.contains("\"codec\":\"mjpeg\""))
        assertTrue(json.contains("\"width\":1280"))
        assertTrue(json.contains("\"height\":720"))
        assertTrue(json.contains("\"fps\":30"))
        assertEquals(30, VideoProtocol.VIDEO_FPS)
    }

    @Test
    fun helloJsonEscapesDeviceName() {
        val json = VideoProtocol.buildHelloJson("My \"Phone\" \\ 5G\n")
        assertTrue(json.contains("\"device\":\"My \\\"Phone\\\" \\\\ 5G\\n\""))
    }

    @Test
    fun ackOkIsParsed() {
        val ack = VideoProtocol.parseAck(
            "{\"ok\":true,\"codec\":\"mjpeg\",\"width\":1280,\"height\":720,\"fps\":15}"
        )
        assertEquals(VideoAck.Ok("mjpeg", 1280, 720, 15), ack)

        // Missing optional fields fall back to defaults.
        val minimal = VideoProtocol.parseAck("{\"ok\":true}")
        assertEquals(VideoAck.Ok("mjpeg", 1280, 720, 30), minimal)

        // Out-of-range numbers fall back to defaults instead of failing.
        val weird = VideoProtocol.parseAck("{\"ok\":true,\"width\":1,\"height\":99999,\"fps\":0}")
        assertEquals(VideoAck.Ok("mjpeg", 1280, 720, 30), weird)
        val tooHigh = VideoProtocol.parseAck("{\"ok\":true,\"fps\":31}")
        assertEquals(VideoAck.Ok("mjpeg", 1280, 720, 30), tooHigh)
    }

    @Test
    fun ackErrorsAreParsed() {
        assertEquals(
            VideoAck.Rejected(VideoServerErrorCode.BUSY, null),
            VideoProtocol.parseAck("{\"ok\":false,\"error\":\"busy\",\"message\":\"busy\"}")
        )
        assertEquals(
            VideoAck.Rejected(VideoServerErrorCode.NOT_CONNECTED, null),
            VideoProtocol.parseAck("{\"ok\":false,\"error\":\"not_connected\"}")
        )
        assertEquals(
            VideoAck.Rejected(VideoServerErrorCode.UNSUPPORTED_VIDEO, null),
            VideoProtocol.parseAck("{\"ok\":false,\"error\":\"UNSUPPORTED_VIDEO\"}")
        )
        assertEquals(
            VideoAck.Rejected(VideoServerErrorCode.PROTOCOL_ERROR, null),
            VideoProtocol.parseAck("{\"ok\":false,\"error\":\"protocol_error\"}")
        )
        // Unknown code keeps the server message (trimmed); empty message becomes null.
        assertEquals(
            VideoAck.Rejected(null, "Custom video error"),
            VideoProtocol.parseAck("{\"ok\":false,\"error\":\"weird\",\"message\":\"  Custom video error  \"}")
        )
        assertEquals(
            VideoAck.Rejected(null, null),
            VideoProtocol.parseAck("{\"ok\":false,\"error\":\"weird\",\"message\":\"   \"}")
        )
        assertEquals(
            VideoAck.Rejected(null, null),
            VideoProtocol.parseAck("{\"ok\":false}")
        )
    }

    @Test
    fun invalidAckIsRejected() {
        assertEquals(VideoAck.Invalid, VideoProtocol.parseAck("not json"))
        assertEquals(VideoAck.Invalid, VideoProtocol.parseAck(""))
        assertEquals(VideoAck.Invalid, VideoProtocol.parseAck("{}"))
        assertEquals(VideoAck.Invalid, VideoProtocol.parseAck("{\"ok\":\"true\"}"))
        assertEquals(VideoAck.Invalid, VideoProtocol.parseAck("{\"ok\":1}"))
        assertEquals(VideoAck.Invalid, VideoProtocol.parseAck("{\"ok\":true"))
        assertEquals(VideoAck.Invalid, VideoProtocol.parseAck("{\"ok\":true} trailing"))
    }

    @Test
    fun serverErrorJsonIsParsed() {
        assertEquals(
            VideoServerError(VideoServerErrorCode.PROTOCOL_ERROR, null),
            VideoProtocol.parseServerError("{\"error\":\"protocol_error\",\"message\":\"bad frame\"}")
        )
        assertEquals(
            VideoServerError(VideoServerErrorCode.BUSY, null),
            VideoProtocol.parseServerError("{\"error\":\"busy\"}")
        )
        assertEquals(
            VideoServerError(null, "Server text"),
            VideoProtocol.parseServerError("{\"error\":\"new_code\",\"message\":\"Server text\"}")
        )
        assertEquals(
            VideoServerError(VideoServerErrorCode.NOT_CONNECTED, null),
            VideoProtocol.parseServerError("{\"error\":\"not_connected\",\"message\":\"  \"}")
        )
        assertNull(VideoProtocol.parseServerError("not json"))
        assertNull(VideoProtocol.parseServerError("{}"))
        assertNull(VideoProtocol.parseServerError("{\"error\":\"weird\"}"))
    }

    @Test
    fun framePayloadHeaderLayoutAndRoundTrip() {
        val jpeg = ByteArray(150) { i -> (i % 251).toByte() }
        val payload = VideoProtocol.buildFramePayload(123456789L, 1280, 720, jpeg)
        assertEquals(16 + 150, payload.size)
        // PtsMs uint64 LE at offset 0
        assertEquals(0x15.toByte(), payload[0])
        assertEquals(0xCD.toByte(), payload[1])
        assertEquals(0x5B.toByte(), payload[2])
        assertEquals(0x07.toByte(), payload[3])
        assertEquals(0x00.toByte(), payload[4])
        assertEquals(0x00.toByte(), payload[5])
        assertEquals(0x00.toByte(), payload[6])
        assertEquals(0x00.toByte(), payload[7])
        // Width uint16 LE = 1280 = 0x0500
        assertEquals(0x00.toByte(), payload[8])
        assertEquals(0x05.toByte(), payload[9])
        // Height uint16 LE = 720 = 0x02D0
        assertEquals(0xD0.toByte(), payload[10])
        assertEquals(0x02.toByte(), payload[11])
        // JpegLength uint32 LE = 150
        assertEquals(150.toByte(), payload[12])
        assertEquals(0.toByte(), payload[13])
        assertEquals(0.toByte(), payload[14])
        assertEquals(0.toByte(), payload[15])
        assertArrayEquals(jpeg, payload.copyOfRange(16, payload.size))

        val parsed = VideoProtocol.parseFramePayload(payload)
        assertEquals(VideoFramePayload(123456789L, 1280, 720, 150), parsed)

        val frame = VideoProtocol.decodeFrame(
            VideoProtocol.encodeFrame(VideoProtocol.TYPE_FRAME, 7L, payload, VideoProtocol.FLAG_CAMERA_ACTIVE)
        )
        assertEquals(VideoProtocol.TYPE_FRAME, frame.type)
        assertEquals(7L, frame.seq)
        assertEquals(VideoProtocol.FLAG_CAMERA_ACTIVE, frame.flags)
        assertEquals(16 + 150, frame.payload.size)
    }

    @Test
    fun framePayloadValidatesDimensionsAndJpegBounds() {
        val jpeg = ByteArray(100) { 1 }
        assertEquals(
            VideoProtocolErrorKind.BAD_DIMENSIONS,
            expectProtocolException { VideoProtocol.buildFramePayload(0, 15, 720, jpeg) }.kind
        )
        assertEquals(
            VideoProtocolErrorKind.BAD_DIMENSIONS,
            expectProtocolException { VideoProtocol.buildFramePayload(0, 1280, 1921, jpeg) }.kind
        )
        assertEquals(
            VideoProtocolErrorKind.BAD_JPEG_SIZE,
            expectProtocolException { VideoProtocol.buildFramePayload(0, 1280, 720, ByteArray(99)) }.kind
        )
        assertEquals(
            VideoProtocolErrorKind.BAD_JPEG_SIZE,
            expectProtocolException {
                VideoProtocol.buildFramePayload(0, 1280, 720, ByteArray(VideoProtocol.MAX_JPEG_SIZE + 1))
            }.kind
        )
        // Boundary dimensions and sizes are accepted.
        VideoProtocol.buildFramePayload(0, 16, 16, ByteArray(100))
        VideoProtocol.buildFramePayload(Long.MAX_VALUE, 1920, 1920, ByteArray(VideoProtocol.MAX_JPEG_SIZE))

        val payload = VideoProtocol.buildFramePayload(5, 1280, 720, ByteArray(200))
        assertEquals(
            VideoProtocolErrorKind.BAD_FRAME_HEADER,
            expectProtocolException { VideoProtocol.parseFramePayload(ByteArray(15)) }.kind
        )
        assertEquals(
            VideoProtocolErrorKind.BAD_FRAME_SIZE,
            expectProtocolException { VideoProtocol.parseFramePayload(payload.copyOf(payload.size - 1)) }.kind
        )
        assertEquals(
            VideoProtocolErrorKind.BAD_FRAME_SIZE,
            expectProtocolException { VideoProtocol.parseFramePayload(payload + byteArrayOf(1)) }.kind
        )
        val badWidth = payload.copyOf()
        VideoProtocol.writeUInt16LE(badWidth, 8, 0)
        assertEquals(
            VideoProtocolErrorKind.BAD_DIMENSIONS,
            expectProtocolException { VideoProtocol.parseFramePayload(badWidth) }.kind
        )
        val badJpegLen = payload.copyOf()
        VideoProtocol.writeUInt32LE(badJpegLen, 12, 50)
        assertEquals(
            VideoProtocolErrorKind.BAD_JPEG_SIZE,
            expectProtocolException { VideoProtocol.parseFramePayload(badJpegLen) }.kind
        )
    }

    @Test
    fun uint64HelperRoundTrips() {
        val buf = ByteArray(8)
        VideoProtocol.writeUInt64LE(buf, 0, 0x0102030405060708L)
        assertEquals(0x08.toByte(), buf[0])
        assertEquals(0x07.toByte(), buf[1])
        assertEquals(0x01.toByte(), buf[7])
        assertEquals(0x0102030405060708L, VideoProtocol.readUInt64LE(buf, 0))
        assertNotNull(buf)
    }
}
