package com.micbridge.app.protocol

import java.net.URLDecoder

enum class QrErrorReason {
    EMPTY,
    UNSUPPORTED_FORMAT,
    INVALID_FORMAT,
    BAD_URI,
    UNSUPPORTED_VERSION,
    MISSING_HOST,
    INVALID_HOST,
    MISSING_PORT,
    INVALID_PORT,
    INVALID_HOST_PORT_FORMAT
}

sealed class QrParseResult {
    data class Success(val ip: String, val port: Int) : QrParseResult()
    data class Error(val reason: QrErrorReason, val detail: String? = null) : QrParseResult()
}

enum class ValidationReason {
    EMPTY_IP,
    INVALID_IP,
    EMPTY_PORT,
    INVALID_PORT
}

sealed class EndpointValidation {
    data class Valid(val ip: String, val port: Int) : EndpointValidation()
    data class Invalid(val reason: ValidationReason) : EndpointValidation()
}

/** IP/host name and port validation for manual input and QR payloads. Pure Kotlin. */
object EndpointValidator {
    fun validatePort(raw: String): Int? {
        val text = raw.trim()
        if (text.isEmpty() || text.length > 5) return null
        if (!text.all { it in '0'..'9' }) return null
        val value = text.toIntOrNull() ?: return null
        return if (value in 1..65535) value else null
    }

    fun isValidIpv4(text: String): Boolean {
        val parts = text.split('.')
        if (parts.size != 4) return false
        for (part in parts) {
            if (part.isEmpty() || part.length > 3) return false
            if (!part.all { it in '0'..'9' }) return false
            val value = part.toIntOrNull() ?: return false
            if (value !in 0..255) return false
        }
        return true
    }

    private val hostnameRegex = Regex(
        "^[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?(\\.[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?)*$"
    )

    fun isValidHost(text: String): Boolean {
        if (text.isEmpty() || text.length > 253) return false
        if (text.any { it.isWhitespace() }) return false
        if (text.all { it in '0'..'9' || it == '.' }) {
            // A digits-and-dots string must be a valid IPv4 address ("999.1.1.1" is rejected).
            return isValidIpv4(text)
        }
        return hostnameRegex.matches(text)
    }

    fun validate(ipRaw: String, portRaw: String): EndpointValidation {
        val ip = ipRaw.trim()
        val portText = portRaw.trim()
        if (ip.isEmpty()) return EndpointValidation.Invalid(ValidationReason.EMPTY_IP)
        if (!isValidHost(ip)) return EndpointValidation.Invalid(ValidationReason.INVALID_IP)
        if (portText.isEmpty()) return EndpointValidation.Invalid(ValidationReason.EMPTY_PORT)
        val port = validatePort(portText)
            ?: return EndpointValidation.Invalid(ValidationReason.INVALID_PORT)
        return EndpointValidation.Valid(ip, port)
    }
}

/**
 * QR payload parser per docs/protocol.md (section 6):
 *  - micbridge://connect?ip=...&port=...&v=1 (v optional, port defaults to 47800);
 *  - simplified IP:PORT string (port required).
 */
object QrParser {
    private const val SCHEME = "micbridge"
    private const val URI_HOST = "connect"

    fun parse(raw: String): QrParseResult {
        val text = raw.trim().trim('\uFEFF').trim()
        if (text.isEmpty()) return QrParseResult.Error(QrErrorReason.EMPTY)
        val schemeIdx = text.indexOf("://")
        if (schemeIdx >= 0) {
            val scheme = text.substring(0, schemeIdx).lowercase()
            if (scheme != SCHEME) {
                return QrParseResult.Error(QrErrorReason.UNSUPPORTED_FORMAT)
            }
            return parseUri(text)
        }
        if (text.contains(':')) return parseHostPort(text)
        return QrParseResult.Error(QrErrorReason.INVALID_FORMAT)
    }

    private fun parseUri(text: String): QrParseResult {
        val afterScheme = text.substringAfter("://")
        val queryIdx = afterScheme.indexOf('?')
        val authorityRaw = if (queryIdx >= 0) afterScheme.substring(0, queryIdx) else afterScheme
        val query = if (queryIdx >= 0) afterScheme.substring(queryIdx + 1) else ""

        val authority = authorityRaw.trim().trimEnd('/').lowercase()
        if (authority != URI_HOST) {
            return QrParseResult.Error(QrErrorReason.BAD_URI)
        }

        val params = LinkedHashMap<String, String>()
        if (query.isNotEmpty()) {
            for (part in query.split('&')) {
                if (part.isEmpty()) continue
                val eq = part.indexOf('=')
                val rawKey = if (eq >= 0) part.substring(0, eq) else part
                val rawValue = if (eq >= 0) part.substring(eq + 1) else ""
                val key = decodeComponent(rawKey).trim().lowercase()
                val value = decodeComponent(rawValue)
                if (key.isNotEmpty() && !params.containsKey(key)) params[key] = value
            }
        }

        val version = params["v"]?.trim()
        if (version != null && version != "1") {
            return QrParseResult.Error(QrErrorReason.UNSUPPORTED_VERSION, version)
        }

        val ip = params["ip"]?.trim().orEmpty()
        if (ip.isEmpty()) return QrParseResult.Error(QrErrorReason.MISSING_HOST)
        if (!EndpointValidator.isValidHost(ip)) return QrParseResult.Error(QrErrorReason.INVALID_HOST)

        val portRaw = params["port"]?.trim()
        val port = if (portRaw.isNullOrEmpty()) {
            Protocol.DEFAULT_PORT
        } else {
            EndpointValidator.validatePort(portRaw)
                ?: return QrParseResult.Error(QrErrorReason.INVALID_PORT)
        }
        return QrParseResult.Success(ip, port)
    }

    private fun parseHostPort(text: String): QrParseResult {
        val firstColon = text.indexOf(':')
        val lastColon = text.lastIndexOf(':')
        if (firstColon != lastColon) {
            return QrParseResult.Error(QrErrorReason.INVALID_HOST_PORT_FORMAT)
        }
        val host = text.substring(0, firstColon).trim()
        val portText = text.substring(firstColon + 1).trim()
        if (host.isEmpty()) return QrParseResult.Error(QrErrorReason.MISSING_HOST)
        if (!EndpointValidator.isValidHost(host)) return QrParseResult.Error(QrErrorReason.INVALID_HOST)
        if (portText.isEmpty()) return QrParseResult.Error(QrErrorReason.MISSING_PORT)
        val port = EndpointValidator.validatePort(portText)
            ?: return QrParseResult.Error(QrErrorReason.INVALID_PORT)
        return QrParseResult.Success(host, port)
    }

    private fun decodeComponent(value: String): String = try {
        URLDecoder.decode(value, "UTF-8")
    } catch (_: Exception) {
        value
    }
}
