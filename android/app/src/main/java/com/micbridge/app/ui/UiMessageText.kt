package com.micbridge.app.ui

import androidx.compose.runtime.Composable
import androidx.compose.ui.res.stringResource
import com.micbridge.app.UiMessage

/** Resolves a UI message with the current locale's string resources. */
@Composable
fun uiMessageText(message: UiMessage): String = when (message) {
    is UiMessage.Raw -> message.text
    is UiMessage.Res -> if (message.args.isEmpty()) {
        stringResource(message.resId)
    } else {
        stringResource(message.resId, *message.args.toTypedArray())
    }
}
