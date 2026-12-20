package com.micbridge.app.ui

import androidx.activity.compose.BackHandler
import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.pager.HorizontalPager
import androidx.compose.foundation.pager.rememberPagerState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.VolumeOff
import androidx.compose.material.icons.automirrored.rounded.VolumeUp
import androidx.compose.material.icons.rounded.ChevronRight
import androidx.compose.material.icons.rounded.Computer
import androidx.compose.material.icons.rounded.LinkOff
import androidx.compose.material.icons.rounded.Mic
import androidx.compose.material.icons.rounded.MicNone
import androidx.compose.material.icons.rounded.MicOff
import androidx.compose.material.icons.rounded.TouchApp
import androidx.compose.material.icons.rounded.Videocam
import androidx.compose.material.icons.rounded.VideocamOff
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.lerp
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.micbridge.app.Localization
import com.micbridge.app.MicBridgeViewModel
import com.micbridge.app.R
import com.micbridge.app.UiMessage
import com.micbridge.app.UiState
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.launch
import kotlin.math.abs

// Big round button geometry: outer pulsing rings 248 dp, inner button 200 dp at full size.
private const val RING_INNER_FRACTION = 200f / 248f
private val MAX_OUTER_SIZE = 248.dp
private val MIN_OUTER_SIZE = 120.dp
private val PAGE_RESERVED_HEIGHT = 180.dp
private val PC_SPEAKER_TEAL = Color(0xFF2DD4BF)
private val PC_SPEAKER_TEAL_DEEP = Color(0xFF0F766E)
private const val PAGE_COUNT = 3

@Composable
fun ConnectedScreen(state: UiState, viewModel: MicBridgeViewModel) {
    BackHandler { viewModel.disconnect() }

    val pagerState = rememberPagerState(
        initialPage = state.page.coerceIn(0, PAGE_COUNT - 1),
        pageCount = { PAGE_COUNT }
    )
    val scope = rememberCoroutineScope()
    // While the PTT button is held, horizontal paging is disabled so a swipe cannot cancel PTT.
    var pttHolding by remember { mutableStateOf(false) }

    LaunchedEffect(pagerState) {
        snapshotFlow { pagerState.currentPage }
            .distinctUntilChanged()
            .collect { page -> viewModel.onPageChanged(page) }
    }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .background(
                Brush.verticalGradient(listOf(Color(0xFF0D1628), BgDark, BgDark))
            )
            .safeDrawingPadding()
            .padding(horizontal = 18.dp, vertical = 10.dp),
        horizontalAlignment = Alignment.CenterHorizontally
    ) {
        HeaderCard(state = state, onDisconnect = viewModel::disconnect)

        Spacer(Modifier.height(10.dp))

        val pttTab = stringResource(R.string.tab_push_to_talk)
        val micTab = stringResource(R.string.tab_microphone)
        val pcTab = stringResource(R.string.tab_pc_sound)
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(6.dp)
        ) {
            ModeTab(
                title = pttTab,
                icon = Icons.Rounded.TouchApp,
                selected = pagerState.currentPage == 0,
                modifier = Modifier.weight(1f),
                onClick = { scope.launch { pagerState.animateScrollToPage(0) } }
            )
            ModeTab(
                title = micTab,
                icon = Icons.Rounded.Mic,
                selected = pagerState.currentPage == 1,
                modifier = Modifier.weight(1f),
                onClick = { scope.launch { pagerState.animateScrollToPage(1) } }
            )
            ModeTab(
                title = pcTab,
                icon = Icons.AutoMirrored.Rounded.VolumeUp,
                selected = pagerState.currentPage == 2,
                modifier = Modifier.weight(1f),
                onClick = { scope.launch { pagerState.animateScrollToPage(2) } }
            )
        }

        Spacer(Modifier.height(8.dp))
        CameraEntry(
            supported = state.videoSupported,
            onClick = viewModel::openCameraScreen
        )
        Spacer(Modifier.height(6.dp))

        HorizontalPager(
            state = pagerState,
            modifier = Modifier
                .fillMaxWidth()
                .weight(1f),
            userScrollEnabled = !pttHolding,
            pageSpacing = 16.dp,
            beyondViewportPageCount = 1
        ) { page ->
            when (page) {
                0 -> PushToTalkPage(
                    state = state,
                    level = viewModel.level,
                    onPress = {
                        pttHolding = true
                        viewModel.setMicActive(true)
                    },
                    onRelease = {
                        pttHolding = false
                        viewModel.setMicActive(false)
                    }
                )
                1 -> ToggleMicPage(
                    state = state,
                    level = viewModel.level,
                    onToggle = { viewModel.toggleMic() }
                )
                else -> PcSoundPage(
                    state = state,
                    onToggle = viewModel::togglePcSpeaker
                )
            }
        }

        PageIndicator(pageCount = PAGE_COUNT, currentPage = pagerState.currentPage)
        Spacer(Modifier.height(6.dp))
        Text(
            text = stringResource(R.string.connected_swipe_hint),
            style = MaterialTheme.typography.bodySmall,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            textAlign = TextAlign.Center
        )
        Spacer(Modifier.height(2.dp))
    }
}

// ---------------------------------------------------------------- header

@Composable
private fun HeaderCard(state: UiState, onDisconnect: () -> Unit) {
    Surface(
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(24.dp),
        color = MaterialTheme.colorScheme.surfaceContainer,
        border = BorderStroke(1.dp, MaterialTheme.colorScheme.outlineVariant)
    ) {
        Column(modifier = Modifier.padding(start = 16.dp, end = 12.dp, top = 10.dp, bottom = 10.dp)) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically
            ) {
                PulsingDot(color = AccentGreen, size = 12.dp)
                Spacer(Modifier.width(8.dp))
                Text(
                    text = stringResource(R.string.connected_status),
                    style = MaterialTheme.typography.labelLarge,
                    color = AccentGreen,
                    modifier = Modifier.weight(1f)
                )
                Button(
                    onClick = onDisconnect,
                    shape = RoundedCornerShape(14.dp),
                    contentPadding = PaddingValues(horizontal = 12.dp, vertical = 6.dp),
                    colors = ButtonDefaults.buttonColors(
                        containerColor = MaterialTheme.colorScheme.errorContainer,
                        contentColor = MaterialTheme.colorScheme.onErrorContainer
                    )
                ) {
                    Icon(
                        imageVector = Icons.Rounded.LinkOff,
                        contentDescription = null,
                        modifier = Modifier.size(18.dp)
                    )
                    Spacer(Modifier.width(6.dp))
                    Text(
                        text = stringResource(R.string.connected_disconnect),
                        style = MaterialTheme.typography.labelLarge,
                        fontWeight = FontWeight.SemiBold,
                        maxLines = 1
                    )
                }
            }
            Spacer(Modifier.height(6.dp))
            val serverFallback = stringResource(R.string.connected_server_fallback)
            Text(
                text = state.serverName.ifBlank { serverFallback },
                style = MaterialTheme.typography.titleLarge,
                color = MaterialTheme.colorScheme.onSurface,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
            Spacer(Modifier.height(3.dp))
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically
            ) {
                Icon(
                    imageVector = Icons.Rounded.Computer,
                    contentDescription = null,
                    tint = MaterialTheme.colorScheme.onSurfaceVariant,
                    modifier = Modifier.size(16.dp)
                )
                Spacer(Modifier.width(6.dp))
                val subtitle = if (state.virtualMic.isNotBlank()) {
                    stringResource(R.string.connected_virtual_mic, state.virtualMic)
                } else {
                    "${state.ip}:${state.port}"
                }
                Text(
                    text = subtitle,
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                    modifier = Modifier.weight(1f)
                )
                if (state.speaker.enabled) {
                    Spacer(Modifier.width(6.dp))
                    Surface(
                        shape = RoundedCornerShape(50),
                        color = MaterialTheme.colorScheme.secondaryContainer
                    ) {
                        Row(
                            modifier = Modifier.padding(horizontal = 7.dp, vertical = 3.dp),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Icon(
                                imageVector = Icons.AutoMirrored.Rounded.VolumeUp,
                                contentDescription = null,
                                tint = MaterialTheme.colorScheme.onSecondaryContainer,
                                modifier = Modifier.size(12.dp)
                            )
                            Spacer(Modifier.width(3.dp))
                            Text(
                                text = stringResource(R.string.pc_sound_header_on),
                                style = MaterialTheme.typography.labelSmall,
                                color = MaterialTheme.colorScheme.onSecondaryContainer,
                                maxLines = 1,
                                softWrap = false
                            )
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun PulsingDot(color: Color, size: Dp) {
    val transition = rememberInfiniteTransition(label = "dot")
    val alpha by transition.animateFloat(
        initialValue = 0.45f,
        targetValue = 1f,
        animationSpec = infiniteRepeatable(
            animation = tween(durationMillis = 900, easing = FastOutSlowInEasing),
            repeatMode = RepeatMode.Reverse
        ),
        label = "dotAlpha"
    )
    Box(
        modifier = Modifier
            .size(size)
            .clip(CircleShape)
            .background(color.copy(alpha = alpha))
    )
}

// ---------------------------------------------------------------- tabs/indicator

/** Compact vertical tab: three tabs fit one row on narrow screens without truncating labels. */
@Composable
private fun ModeTab(
    title: String,
    icon: ImageVector,
    selected: Boolean,
    modifier: Modifier = Modifier,
    onClick: () -> Unit
) {
    val container = if (selected) MaterialTheme.colorScheme.primaryContainer else MaterialTheme.colorScheme.surfaceContainer
    val content = if (selected) MaterialTheme.colorScheme.onPrimaryContainer else MaterialTheme.colorScheme.onSurfaceVariant
    Surface(
        onClick = onClick,
        modifier = modifier,
        shape = RoundedCornerShape(14.dp),
        color = container,
        border = BorderStroke(
            1.dp,
            if (selected) MaterialTheme.colorScheme.primary.copy(alpha = 0.55f) else MaterialTheme.colorScheme.outlineVariant
        )
    ) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 2.dp, vertical = 6.dp),
            horizontalAlignment = Alignment.CenterHorizontally
        ) {
            Icon(icon, contentDescription = null, tint = content, modifier = Modifier.size(18.dp))
            Spacer(Modifier.height(2.dp))
            Text(
                text = title,
                style = MaterialTheme.typography.labelMedium,
                color = content,
                fontWeight = if (selected) FontWeight.Bold else FontWeight.Medium,
                maxLines = 1,
                softWrap = false,
                overflow = TextOverflow.Ellipsis,
                textAlign = TextAlign.Center
            )
        }
    }
}

@Composable
private fun CameraEntry(supported: Boolean, onClick: () -> Unit) {
    val content = if (supported) {
        MaterialTheme.colorScheme.onSurface
    } else {
        MaterialTheme.colorScheme.onSurfaceVariant.copy(alpha = 0.7f)
    }
    Surface(
        onClick = onClick,
        enabled = supported,
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(14.dp),
        color = if (supported) {
            MaterialTheme.colorScheme.surfaceContainer
        } else {
            MaterialTheme.colorScheme.surfaceContainerHigh
        },
        border = BorderStroke(1.dp, MaterialTheme.colorScheme.outlineVariant)
    ) {
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 12.dp, vertical = 8.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Icon(
                imageVector = if (supported) Icons.Rounded.Videocam else Icons.Rounded.VideocamOff,
                contentDescription = null,
                tint = content,
                modifier = Modifier.size(18.dp)
            )
            Spacer(Modifier.width(8.dp))
            Text(
                text = stringResource(if (supported) R.string.camera_title else R.string.camera_unsupported),
                style = MaterialTheme.typography.labelLarge,
                color = content,
                maxLines = if (supported) 1 else 2,
                overflow = TextOverflow.Ellipsis,
                modifier = Modifier.weight(1f)
            )
            if (supported) {
                Icon(
                    imageVector = Icons.Rounded.ChevronRight,
                    contentDescription = null,
                    tint = content,
                    modifier = Modifier.size(20.dp)
                )
            }
        }
    }
}

@Composable
private fun PageIndicator(pageCount: Int, currentPage: Int) {
    Row(
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        verticalAlignment = Alignment.CenterVertically
    ) {
        for (i in 0 until pageCount) {
            val selected = i == currentPage
            val width = if (selected) 28.dp else 8.dp
            val color = if (selected) MaterialTheme.colorScheme.primary else MaterialTheme.colorScheme.outline
            Box(
                modifier = Modifier
                    .size(width = width, height = 8.dp)
                    .clip(CircleShape)
                    .background(color)
            )
        }
    }
}

// ---------------------------------------------------------------- pulsing rings

@Composable
private fun PulsingRings(active: Boolean, color: Color, modifier: Modifier = Modifier) {
    val transition = rememberInfiniteTransition(label = "rings")
    val progress by transition.animateFloat(
        initialValue = 0f,
        targetValue = 1f,
        animationSpec = infiniteRepeatable(
            animation = tween(durationMillis = 1600, easing = LinearEasing),
            repeatMode = RepeatMode.Restart
        ),
        label = "ringsProgress"
    )
    if (!active) return
    Canvas(modifier = modifier) {
        val baseRadius = size.minDimension / 2f
        for (i in 0 until 2) {
            val p = (progress + i * 0.5f) % 1f
            val radius = baseRadius * (RING_INNER_FRACTION + (1f - RING_INNER_FRACTION) * p)
            val alpha = (1f - p) * 0.5f
            drawCircle(
                color = color.copy(alpha = alpha),
                radius = radius,
                style = androidx.compose.ui.graphics.drawscope.Stroke(width = 3.dp.toPx())
            )
        }
    }
}

// ---------------------------------------------------------------- levels

@Composable
private fun LevelMeter(
    levelFlow: StateFlow<Float>,
    active: Boolean,
    modifier: Modifier = Modifier,
    meterHeight: Dp = 30.dp
) {
    val rawLevel by levelFlow.collectAsStateWithLifecycle()
    val level by animateFloatAsState(
        targetValue = if (active) rawLevel.coerceIn(0f, 1f) else 0f,
        animationSpec = tween(durationMillis = 90),
        label = "level"
    )
    Canvas(
        modifier = modifier
            .fillMaxWidth()
            .height(meterHeight)
    ) {
        val bars = 19
        val gap = 5.dp.toPx()
        val barWidth = (size.width - gap * (bars - 1)) / bars
        val centerY = size.height / 2f
        val half = (bars - 1) / 2f
        for (i in 0 until bars) {
            val normalized = 1f - abs(i - half) / half
            val shape = 0.4f + 0.6f * normalized
            val ratio = if (level <= 0.01f) {
                0.1f
            } else {
                (level * shape * 1.4f + 0.1f).coerceAtMost(1f)
            }
            val h = size.height * ratio
            val color = if (level <= 0.01f) {
                Color(0xFF364863)
            } else {
                lerp(AccentGreen, AccentAmber, ((level - 0.65f) / 0.35f).coerceIn(0f, 1f))
            }
            drawRoundRect(
                color = color,
                topLeft = Offset(i * (barWidth + gap), centerY - h / 2f),
                size = Size(barWidth, h),
                cornerRadius = CornerRadius(barWidth / 2f, barWidth / 2f)
            )
        }
    }
}

@Composable
private fun StatusPill(text: String, active: Boolean, pending: Boolean = false) {
    val container = when {
        pending -> MaterialTheme.colorScheme.primaryContainer
        active -> MaterialTheme.colorScheme.secondaryContainer
        else -> MaterialTheme.colorScheme.surfaceContainerHigh
    }
    val content = when {
        pending -> MaterialTheme.colorScheme.onPrimaryContainer
        active -> MaterialTheme.colorScheme.onSecondaryContainer
        else -> MaterialTheme.colorScheme.onSurfaceVariant
    }
    val dotColor = when {
        pending -> AccentBlue
        active -> AccentGreen
        else -> MaterialTheme.colorScheme.outline
    }
    Surface(shape = RoundedCornerShape(50), color = container) {
        Row(
            modifier = Modifier.padding(horizontal = 14.dp, vertical = 7.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Box(
                modifier = Modifier
                    .size(9.dp)
                    .clip(CircleShape)
                    .background(dotColor)
            )
            Spacer(Modifier.width(8.dp))
            Text(
                text = text,
                style = MaterialTheme.typography.labelLarge,
                color = content
            )
        }
    }
}

// ---------------------------------------------------------------- microphone pages

/**
 * Shared adaptive page layout: no vertical scrolling; the big round button shrinks with the
 * available height so title, hint, button, status chip and level meter always fit.
 */
@Composable
private fun MicPageLayout(
    title: String,
    hint: String,
    active: Boolean,
    levelFlow: StateFlow<Float>,
    activeColor: Color,
    buttonBackground: Brush,
    icon: ImageVector,
    buttonLabel: String,
    buttonContentDescription: String,
    buttonModifier: Modifier
) {
    BoxWithConstraints(
        modifier = Modifier
            .fillMaxSize()
            .padding(horizontal = 4.dp),
        contentAlignment = Alignment.Center
    ) {
        val compact = maxHeight < 430.dp
        val widthLimit = (maxWidth - 8.dp).coerceAtLeast(MIN_OUTER_SIZE)
        val outerSize = (maxHeight - PAGE_RESERVED_HEIGHT)
            .coerceIn(MIN_OUTER_SIZE, MAX_OUTER_SIZE)
            .coerceAtMost(widthLimit)
        val innerSize = outerSize * RING_INNER_FRACTION
        val iconSize = innerSize * 0.36f
        val labelStyle = if (innerSize < 168.dp) {
            MaterialTheme.typography.labelMedium
        } else {
            MaterialTheme.typography.titleMedium
        }
        val hintStyle = if (compact) {
            MaterialTheme.typography.bodyMedium
        } else {
            MaterialTheme.typography.bodyLarge
        }

        Column(
            modifier = Modifier.fillMaxWidth(),
            horizontalAlignment = Alignment.CenterHorizontally
        ) {
            Text(
                text = title,
                style = MaterialTheme.typography.headlineMedium,
                color = MaterialTheme.colorScheme.onBackground,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
            Spacer(Modifier.height(4.dp))
            Text(
                text = hint,
                style = hintStyle,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                textAlign = TextAlign.Center
            )
            Spacer(Modifier.height(if (compact) 6.dp else 10.dp))

            Box(
                modifier = Modifier.size(outerSize),
                contentAlignment = Alignment.Center
            ) {
                PulsingRings(
                    active = active,
                    color = activeColor,
                    modifier = Modifier.fillMaxSize()
                )
                Box(
                    modifier = Modifier
                        .size(innerSize)
                        .clip(CircleShape)
                        .background(buttonBackground)
                        .border(
                            width = 3.dp,
                            color = Color.White.copy(alpha = if (active) 0.55f else 0.18f),
                            shape = CircleShape
                        )
                        .then(buttonModifier)
                        .semantics {
                            role = Role.Button
                            contentDescription = buttonContentDescription
                        },
                    contentAlignment = Alignment.Center
                ) {
                    Column(horizontalAlignment = Alignment.CenterHorizontally) {
                        Icon(
                            imageVector = icon,
                            contentDescription = null,
                            tint = Color.White,
                            modifier = Modifier.size(iconSize)
                        )
                        Spacer(Modifier.height(if (innerSize < 168.dp) 4.dp else 8.dp))
                        Text(
                            text = buttonLabel,
                            color = Color.White,
                            style = labelStyle,
                            fontWeight = FontWeight.Bold,
                            letterSpacing = 1.2.sp
                        )
                    }
                }
            }

            Spacer(Modifier.height(if (compact) 6.dp else 10.dp))
            StatusPill(
                text = stringResource(if (active) R.string.mic_status_on else R.string.mic_status_off),
                active = active
            )
            Spacer(Modifier.height(if (compact) 4.dp else 8.dp))
            LevelMeter(
                levelFlow = levelFlow,
                active = active,
                meterHeight = if (compact) 24.dp else 30.dp,
                modifier = Modifier.fillMaxWidth()
            )
        }
    }
}

@Composable
private fun PushToTalkPage(
    state: UiState,
    level: StateFlow<Float>,
    onPress: () -> Unit,
    onRelease: () -> Unit
) {
    val active = state.micActive
    val currentOnPress by rememberUpdatedState(onPress)
    val currentOnRelease by rememberUpdatedState(onRelease)
    val description = stringResource(
        if (active) R.string.ptt_content_desc_speaking else R.string.ptt_content_desc_hold
    )
    val background = if (active) {
        Brush.radialGradient(listOf(Color(0xFFFF7A8F), AccentRedDeep))
    } else {
        Brush.radialGradient(listOf(Color(0xFF60A5FA), AccentBlueDeep))
    }

    MicPageLayout(
        title = stringResource(R.string.ptt_title),
        hint = stringResource(R.string.ptt_hint),
        active = active,
        levelFlow = level,
        activeColor = AccentRed,
        buttonBackground = background,
        icon = if (active) Icons.Rounded.Mic else Icons.Rounded.MicNone,
        buttonLabel = stringResource(if (active) R.string.ptt_button_speaking else R.string.ptt_button_hold),
        buttonContentDescription = description,
        buttonModifier = Modifier.pointerInput(Unit) {
            detectTapGestures(
                onPress = {
                    currentOnPress()
                    tryAwaitRelease()
                    currentOnRelease()
                }
            )
        }
    )
}

@Composable
private fun ToggleMicPage(
    state: UiState,
    level: StateFlow<Float>,
    onToggle: () -> Unit
) {
    val active = state.micActive
    val currentOnToggle by rememberUpdatedState(onToggle)
    val interactionSource = remember { MutableInteractionSource() }
    val description = stringResource(
        if (active) R.string.toggle_content_desc_on else R.string.toggle_content_desc_off
    )
    val background = if (active) {
        Brush.radialGradient(listOf(Color(0xFF4ADE80), AccentGreenDeep))
    } else {
        Brush.radialGradient(listOf(Color(0xFF60A5FA), AccentBlueDeep))
    }

    MicPageLayout(
        title = stringResource(R.string.toggle_title),
        hint = stringResource(R.string.toggle_hint),
        active = active,
        levelFlow = level,
        activeColor = AccentGreen,
        buttonBackground = background,
        icon = if (active) Icons.Rounded.Mic else Icons.Rounded.MicOff,
        buttonLabel = stringResource(if (active) R.string.toggle_button_off else R.string.toggle_button_on),
        buttonContentDescription = description,
        buttonModifier = Modifier.clickable(
            interactionSource = interactionSource,
            indication = null,
            role = Role.Button
        ) {
            currentOnToggle()
        }
    )
}

// ---------------------------------------------------------------- PC sound page

@Composable
private fun PcSoundPage(
    state: UiState,
    onToggle: () -> Unit
) {
    val speaker = state.speaker
    val supported = speaker.supported
    val enabled = speaker.enabled
    val pending = speaker.pending
    val errorMessage = speaker.error?.let { Localization.speakerErrorMessage(it) }
    val currentOnToggle by rememberUpdatedState(onToggle)
    val interactionSource = remember { MutableInteractionSource() }

    val description = when {
        !supported -> stringResource(R.string.pc_sound_content_desc_unsupported)
        pending -> stringResource(R.string.pc_sound_content_desc_pending)
        enabled -> stringResource(R.string.pc_sound_content_desc_on)
        else -> stringResource(R.string.pc_sound_content_desc_off)
    }
    val background = when {
        !supported -> Brush.radialGradient(listOf(Color(0xFF4B5B73), Color(0xFF2A3648)))
        enabled -> Brush.radialGradient(listOf(Color(0xFF2DD4BF), PC_SPEAKER_TEAL_DEEP))
        else -> Brush.radialGradient(listOf(Color(0xFF60A5FA), AccentBlueDeep))
    }
    val clickableModifier = if (supported && !pending) {
        Modifier.clickable(
            interactionSource = interactionSource,
            indication = null,
            role = Role.Button
        ) {
            currentOnToggle()
        }
    } else {
        Modifier
    }

    BoxWithConstraints(
        modifier = Modifier
            .fillMaxSize()
            .padding(horizontal = 4.dp),
        contentAlignment = Alignment.Center
    ) {
        val compact = maxHeight < 430.dp
        val hasMessage = !supported || errorMessage != null
        val reserved = if (hasMessage) 252.dp else 182.dp
        val widthLimit = (maxWidth - 8.dp).coerceAtLeast(MIN_OUTER_SIZE)
        val outerSize = (maxHeight - reserved)
            .coerceIn(MIN_OUTER_SIZE, MAX_OUTER_SIZE)
            .coerceAtMost(widthLimit)
        val innerSize = outerSize * RING_INNER_FRACTION
        val iconSize = innerSize * 0.36f
        val labelStyle = if (innerSize < 168.dp) {
            MaterialTheme.typography.labelMedium
        } else {
            MaterialTheme.typography.titleSmall
        }
        val hintStyle = if (compact) {
            MaterialTheme.typography.bodyMedium
        } else {
            MaterialTheme.typography.bodyLarge
        }

        Column(
            modifier = Modifier.fillMaxWidth(),
            horizontalAlignment = Alignment.CenterHorizontally
        ) {
            Text(
                text = stringResource(R.string.pc_sound_title),
                style = MaterialTheme.typography.headlineMedium,
                color = MaterialTheme.colorScheme.onBackground,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis
            )
            Spacer(Modifier.height(4.dp))
            Text(
                text = stringResource(R.string.pc_sound_hint),
                style = hintStyle,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                textAlign = TextAlign.Center
            )
            Spacer(Modifier.height(if (compact) 6.dp else 10.dp))

            Box(
                modifier = Modifier.size(outerSize),
                contentAlignment = Alignment.Center
            ) {
                PulsingRings(
                    active = enabled,
                    color = PC_SPEAKER_TEAL,
                    modifier = Modifier.fillMaxSize()
                )
                Box(
                    modifier = Modifier
                        .size(innerSize)
                        .clip(CircleShape)
                        .background(background)
                        .border(
                            width = 3.dp,
                            color = Color.White.copy(
                                alpha = when {
                                    enabled -> 0.55f
                                    supported -> 0.18f
                                    else -> 0.10f
                                }
                            ),
                            shape = CircleShape
                        )
                        .then(clickableModifier)
                        .semantics {
                            role = Role.Button
                            contentDescription = description
                        },
                    contentAlignment = Alignment.Center
                ) {
                    Column(
                        modifier = Modifier.padding(horizontal = 10.dp),
                        horizontalAlignment = Alignment.CenterHorizontally
                    ) {
                        if (pending) {
                            CircularProgressIndicator(
                                modifier = Modifier.size(if (innerSize < 168.dp) 28.dp else 40.dp),
                                strokeWidth = 3.dp,
                                color = Color.White
                            )
                            Spacer(Modifier.height(if (innerSize < 168.dp) 4.dp else 8.dp))
                            Text(
                                text = stringResource(R.string.pc_sound_status_pending),
                                color = Color.White,
                                style = labelStyle,
                                fontWeight = FontWeight.Bold,
                                textAlign = TextAlign.Center,
                                maxLines = 2
                            )
                        } else {
                            Icon(
                                imageVector = if (supported) Icons.AutoMirrored.Rounded.VolumeUp else Icons.AutoMirrored.Rounded.VolumeOff,
                                contentDescription = null,
                                tint = Color.White.copy(alpha = if (supported) 1f else 0.6f),
                                modifier = Modifier.size(iconSize)
                            )
                            Spacer(Modifier.height(if (innerSize < 168.dp) 4.dp else 6.dp))
                            Text(
                                text = stringResource(
                                    if (enabled) R.string.pc_sound_button_off else R.string.pc_sound_button_on
                                ),
                                color = Color.White.copy(alpha = if (supported) 1f else 0.65f),
                                style = labelStyle,
                                fontWeight = FontWeight.Bold,
                                letterSpacing = 0.6.sp,
                                textAlign = TextAlign.Center,
                                maxLines = 2
                            )
                        }
                    }
                }
            }

            Spacer(Modifier.height(if (compact) 6.dp else 10.dp))
            StatusPill(
                text = when {
                    pending -> stringResource(R.string.pc_sound_status_pending)
                    enabled -> stringResource(R.string.pc_sound_status_on)
                    else -> stringResource(R.string.pc_sound_status_off)
                },
                active = enabled,
                pending = pending
            )

            if (hasMessage) {
                Spacer(Modifier.height(if (compact) 6.dp else 8.dp))
                val message: UiMessage = if (!supported) {
                    UiMessage.Res(R.string.pc_sound_unsupported)
                } else {
                    errorMessage ?: UiMessage.Res(R.string.error_pc_audio_failed)
                }
                StatusBanner(message = uiMessageText(message), isError = true)
            }
        }
    }
}
