package com.micbridge.app.ui

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp

val BgDark = Color(0xFF0A101C)
val SurfaceDark = Color(0xFF111A2B)
val SurfaceContainerDark = Color(0xFF162238)
val SurfaceContainerHighDark = Color(0xFF1B2A45)
val OutlineDark = Color(0xFF42536E)
val OutlineVariantDark = Color(0xFF2A3A55)
val TextPrimary = Color(0xFFE7EEF8)
val TextSecondary = Color(0xFFA9B8CE)
val AccentBlue = Color(0xFF4DA3FF)
val AccentBlueDeep = Color(0xFF2563EB)
val AccentGreen = Color(0xFF3DDC97)
val AccentGreenDeep = Color(0xFF059669)
val AccentRed = Color(0xFFFF5C7A)
val AccentRedDeep = Color(0xFFE11D48)
val AccentAmber = Color(0xFFFFB84D)

private val MicBridgeDarkColors = darkColorScheme(
    primary = AccentBlue,
    onPrimary = Color(0xFF04203F),
    primaryContainer = Color(0xFF1B3A5C),
    onPrimaryContainer = Color(0xFFD6E8FF),
    secondary = AccentGreen,
    onSecondary = Color(0xFF003824),
    secondaryContainer = Color(0xFF113D2E),
    onSecondaryContainer = Color(0xFFB8F5D8),
    tertiary = AccentRed,
    onTertiary = Color(0xFF3D0000),
    tertiaryContainer = Color(0xFF4A1B27),
    onTertiaryContainer = Color(0xFFFFD6DC),
    background = BgDark,
    onBackground = TextPrimary,
    surface = SurfaceDark,
    onSurface = TextPrimary,
    surfaceVariant = Color(0xFF1B2740),
    onSurfaceVariant = TextSecondary,
    outline = OutlineDark,
    outlineVariant = OutlineVariantDark,
    error = Color(0xFFFF7B7B),
    onError = Color(0xFF3F0000),
    errorContainer = Color(0xFF4A1616),
    onErrorContainer = Color(0xFFFFD6D6),
    surfaceContainerLowest = Color(0xFF070C15),
    surfaceContainerLow = Color(0xFF0E1625),
    surfaceContainer = SurfaceContainerDark,
    surfaceContainerHigh = SurfaceContainerHighDark,
    surfaceContainerHighest = Color(0xFF22314E)
)

private val MicBridgeTypography = Typography().let { base ->
    base.copy(
        headlineLarge = base.headlineLarge.copy(fontWeight = FontWeight.ExtraBold, letterSpacing = (-0.5).sp),
        headlineMedium = base.headlineMedium.copy(fontWeight = FontWeight.Bold),
        titleLarge = base.titleLarge.copy(fontWeight = FontWeight.Bold),
        titleMedium = base.titleMedium.copy(fontWeight = FontWeight.SemiBold),
        labelLarge = base.labelLarge.copy(fontWeight = FontWeight.SemiBold)
    )
}

@Composable
fun MicBridgeTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = MicBridgeDarkColors,
        typography = MicBridgeTypography,
        content = content
    )
}
