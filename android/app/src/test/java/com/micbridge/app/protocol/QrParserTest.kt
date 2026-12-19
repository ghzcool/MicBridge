package com.micbridge.app.protocol

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class QrParserTest {

    private fun success(raw: String): QrParseResult.Success {
        val result = QrParser.parse(raw)
        assertTrue("Expected success for <$raw>, got $result", result is QrParseResult.Success)
        return result as QrParseResult.Success
    }

    private fun error(raw: String, expected: QrErrorReason? = null): QrParseResult.Error {
        val result = QrParser.parse(raw)
        assertTrue("Expected error for <$raw>, got $result", result is QrParseResult.Error)
        val err = result as QrParseResult.Error
        if (expected != null) assertEquals("Wrong reason for <$raw>", expected, err.reason)
        return err
    }

    @Test
    fun parsesFullUri() {
        val r = success("micbridge://connect?ip=192.168.1.35&port=47800&v=1")
        assertEquals("192.168.1.35", r.ip)
        assertEquals(47800, r.port)
    }

    @Test
    fun schemeAndHostAreCaseInsensitive() {
        val r = success("MICBRIDGE://Connect?IP=10.0.2.2&PORT=5000&V=1")
        assertEquals("10.0.2.2", r.ip)
        assertEquals(5000, r.port)
    }

    @Test
    fun versionIsOptional() {
        val r = success("micbridge://connect?ip=192.168.1.35&port=47800")
        assertEquals(47800, r.port)
    }

    @Test
    fun rejectsUnsupportedVersion() {
        val v2 = error(
            "micbridge://connect?ip=192.168.1.35&port=47800&v=2",
            QrErrorReason.UNSUPPORTED_VERSION
        )
        assertEquals("2", v2.detail)
        val abc = error(
            "micbridge://connect?ip=192.168.1.35&port=47800&v=abc",
            QrErrorReason.UNSUPPORTED_VERSION
        )
        assertEquals("abc", abc.detail)
        val empty = error(
            "micbridge://connect?ip=192.168.1.35&port=47800&v=",
            QrErrorReason.UNSUPPORTED_VERSION
        )
        assertEquals("", empty.detail)
    }

    @Test
    fun missingPortInUriDefaultsTo47800() {
        val r = success("micbridge://connect?ip=192.168.1.35&v=1")
        assertEquals("192.168.1.35", r.ip)
        assertEquals(47800, r.port)
        val r2 = success("micbridge://connect?ip=192.168.1.35")
        assertEquals(47800, r2.port)
    }

    @Test
    fun missingOrInvalidIpInUriIsRejected() {
        error("micbridge://connect?port=47800&v=1", QrErrorReason.MISSING_HOST)
        error("micbridge://connect?ip=&port=47800&v=1", QrErrorReason.MISSING_HOST)
        error("micbridge://connect?ip=999.1.1.1&port=47800&v=1", QrErrorReason.INVALID_HOST)
        error("micbridge://connect?ip=bad%20host&port=47800&v=1", QrErrorReason.INVALID_HOST)
        error("micbridge://connect?ip=192.168.1&port=47800", QrErrorReason.INVALID_HOST)
    }

    @Test
    fun invalidPortInUriIsRejected() {
        error("micbridge://connect?ip=192.168.1.35&port=0&v=1", QrErrorReason.INVALID_PORT)
        error("micbridge://connect?ip=192.168.1.35&port=65536&v=1", QrErrorReason.INVALID_PORT)
        error("micbridge://connect?ip=192.168.1.35&port=99999&v=1", QrErrorReason.INVALID_PORT)
        error("micbridge://connect?ip=192.168.1.35&port=-1&v=1", QrErrorReason.INVALID_PORT)
        error("micbridge://connect?ip=192.168.1.35&port=abc&v=1", QrErrorReason.INVALID_PORT)
        error("micbridge://connect?ip=192.168.1.35&port=47800.5&v=1", QrErrorReason.INVALID_PORT)
    }

    @Test
    fun hostnameAndUrlEncodingAreSupported() {
        val r = success("micbridge://connect?ip=my-pc.local&port=47800&v=1")
        assertEquals("my-pc.local", r.ip)
        assertEquals(47800, r.port)

        val encoded = success("micbridge://connect?ip=my%2Dpc&port=47801&v=1")
        assertEquals("my-pc", encoded.ip)
        assertEquals(47801, encoded.port)
    }

    @Test
    fun wrongSchemeOrHostIsRejected() {
        error("http://192.168.1.35:47800", QrErrorReason.UNSUPPORTED_FORMAT)
        error("https://connect?ip=192.168.1.35&port=47800&v=1", QrErrorReason.UNSUPPORTED_FORMAT)
        error("micbridge://other?ip=192.168.1.35&port=47800&v=1", QrErrorReason.BAD_URI)
        error("micbridge://connect/extra?ip=192.168.1.35&port=47800", QrErrorReason.BAD_URI)
        error("micbridge://?ip=192.168.1.35&port=47800", QrErrorReason.BAD_URI)
    }

    @Test
    fun parsesSimplifiedHostPort() {
        val r = success("192.168.1.35:47800")
        assertEquals("192.168.1.35", r.ip)
        assertEquals(47800, r.port)

        val r2 = success("10.0.2.2:1234")
        assertEquals("10.0.2.2", r2.ip)
        assertEquals(1234, r2.port)

        val r3 = success("desktop-abc:47800")
        assertEquals("desktop-abc", r3.ip)
        assertEquals(47800, r3.port)

        val r4 = success("localhost:65535")
        assertEquals("localhost", r4.ip)
        assertEquals(65535, r4.port)
    }

    @Test
    fun rejectsInvalidSimplifiedStrings() {
        error("192.168.1.35", QrErrorReason.INVALID_FORMAT)
        error("192.168.1.35:", QrErrorReason.MISSING_PORT)
        error(":47800", QrErrorReason.MISSING_HOST)
        error("192.168.1.35:0", QrErrorReason.INVALID_PORT)
        error("192.168.1.35:65536", QrErrorReason.INVALID_PORT)
        error("192.168.1.35:99999", QrErrorReason.INVALID_PORT)
        error("192.168.1.35:abc", QrErrorReason.INVALID_PORT)
        error("192.168.1.35:-5", QrErrorReason.INVALID_PORT)
        error("999.1.1.1:47800", QrErrorReason.INVALID_HOST)
        error("a:b:c", QrErrorReason.INVALID_HOST_PORT_FORMAT)
        error("1.2.3:47800", QrErrorReason.INVALID_HOST)
        error("[::1]:47800", QrErrorReason.INVALID_HOST_PORT_FORMAT)
        error("bad host:47800", QrErrorReason.INVALID_HOST)
        error("", QrErrorReason.EMPTY)
        error("   ", QrErrorReason.EMPTY)
        error("просто текст", QrErrorReason.INVALID_FORMAT)
    }

    @Test
    fun trimsSurroundingWhitespaceAndBom() {
        val r = success("  \uFEFF micbridge://connect?ip=192.168.1.35&port=47800&v=1 \n")
        assertEquals("192.168.1.35", r.ip)
        assertEquals(47800, r.port)
    }

    @Test
    fun urlEncodedPortValueIsDecoded() {
        val r = success("micbridge://connect?ip=192.168.1.35&port=47800%20&v=1")
        assertEquals(47800, r.port)
    }

    @Test
    fun endpointValidatorChecksIpv4() {
        assertTrue(EndpointValidator.isValidIpv4("192.168.1.35"))
        assertTrue(EndpointValidator.isValidIpv4("0.0.0.0"))
        assertTrue(EndpointValidator.isValidIpv4("255.255.255.255"))
        assertFalse(EndpointValidator.isValidIpv4("256.1.1.1"))
        assertFalse(EndpointValidator.isValidIpv4("192.168.1"))
        assertFalse(EndpointValidator.isValidIpv4("192.168.1.1.1"))
        assertFalse(EndpointValidator.isValidIpv4("192.168.1."))
        assertFalse(EndpointValidator.isValidIpv4("192.168.1.a"))
        assertFalse(EndpointValidator.isValidIpv4(""))
        assertFalse(EndpointValidator.isValidIpv4("1.2.3.0001"))
    }

    @Test
    fun endpointValidatorChecksHosts() {
        assertTrue(EndpointValidator.isValidHost("192.168.1.35"))
        assertTrue(EndpointValidator.isValidHost("desktop-abc"))
        assertTrue(EndpointValidator.isValidHost("my-pc.local"))
        assertTrue(EndpointValidator.isValidHost("localhost"))
        assertTrue(EndpointValidator.isValidHost("a"))
        assertFalse(EndpointValidator.isValidHost(""))
        assertFalse(EndpointValidator.isValidHost("999.1.1.1"))
        assertFalse(EndpointValidator.isValidHost("1.2.3"))
        assertFalse(EndpointValidator.isValidHost("bad host"))
        assertFalse(EndpointValidator.isValidHost(" bad"))
        assertFalse(EndpointValidator.isValidHost("-bad"))
        assertFalse(EndpointValidator.isValidHost("bad-"))
        assertFalse(EndpointValidator.isValidHost("a..b"))
        assertFalse(EndpointValidator.isValidHost("host_with_underscore"))
        assertFalse(EndpointValidator.isValidHost("хост"))
        assertFalse(EndpointValidator.isValidHost("a".repeat(254)))
    }

    @Test
    fun portValidation() {
        assertEquals(1, EndpointValidator.validatePort("1"))
        assertEquals(47800, EndpointValidator.validatePort("47800"))
        assertEquals(65535, EndpointValidator.validatePort("65535"))
        assertEquals(47800, EndpointValidator.validatePort(" 47800 "))
        assertEquals(null, EndpointValidator.validatePort("0"))
        assertEquals(null, EndpointValidator.validatePort("65536"))
        assertEquals(null, EndpointValidator.validatePort("99999"))
        assertEquals(null, EndpointValidator.validatePort("-1"))
        assertEquals(null, EndpointValidator.validatePort("+1"))
        assertEquals(null, EndpointValidator.validatePort("abc"))
        assertEquals(null, EndpointValidator.validatePort(""))
        assertEquals(null, EndpointValidator.validatePort("47800a"))
        assertEquals(null, EndpointValidator.validatePort("0047800"))
    }

    @Test
    fun endpointValidationCombinesIpAndPort() {
        val ok = EndpointValidator.validate("192.168.1.35", "47800")
        assertTrue(ok is EndpointValidation.Valid)
        assertEquals("192.168.1.35", (ok as EndpointValidation.Valid).ip)
        assertEquals(47800, ok.port)

        val trimmed = EndpointValidator.validate("  my-pc  ", " 5000 ")
        assertTrue(trimmed is EndpointValidation.Valid)
        assertEquals("my-pc", (trimmed as EndpointValidation.Valid).ip)
        assertEquals(5000, trimmed.port)

        assertEquals(
            ValidationReason.EMPTY_IP,
            (EndpointValidator.validate("", "47800") as EndpointValidation.Invalid).reason
        )
        assertEquals(
            ValidationReason.EMPTY_IP,
            (EndpointValidator.validate("   ", "47800") as EndpointValidation.Invalid).reason
        )
        assertEquals(
            ValidationReason.INVALID_IP,
            (EndpointValidator.validate("bad host", "47800") as EndpointValidation.Invalid).reason
        )
        assertEquals(
            ValidationReason.INVALID_IP,
            (EndpointValidator.validate("999.1.1.1", "47800") as EndpointValidation.Invalid).reason
        )
        assertEquals(
            ValidationReason.EMPTY_PORT,
            (EndpointValidator.validate("192.168.1.35", "") as EndpointValidation.Invalid).reason
        )
        assertEquals(
            ValidationReason.INVALID_PORT,
            (EndpointValidator.validate("192.168.1.35", "0") as EndpointValidation.Invalid).reason
        )
        assertEquals(
            ValidationReason.INVALID_PORT,
            (EndpointValidator.validate("192.168.1.35", "99999") as EndpointValidation.Invalid).reason
        )
        assertEquals(
            ValidationReason.INVALID_PORT,
            (EndpointValidator.validate("192.168.1.35", "abc") as EndpointValidation.Invalid).reason
        )
    }
}
