package com.micbridge.app

import android.graphics.Color
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.micbridge.app.ui.ConnectedScreen
import com.micbridge.app.ui.ConnectScreen
import com.micbridge.app.ui.MicBridgeTheme
import com.micbridge.app.ui.ScannerScreen

class MainActivity : ComponentActivity() {

    private val viewModel: MicBridgeViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge(
            statusBarStyle = SystemBarStyle.dark(Color.TRANSPARENT),
            navigationBarStyle = SystemBarStyle.dark(Color.TRANSPARENT)
        )
        setContent {
            MicBridgeTheme {
                MicBridgeApp(viewModel)
            }
        }
    }
    // onStop() intentionally does not disconnect: the session is owned by MicBridgeController and
    // kept alive in the background by MicBridgeService until the user explicitly disconnects,
    // the server closes the connection, or an error ends the session.
}

@Composable
private fun MicBridgeApp(viewModel: MicBridgeViewModel) {
    val state by viewModel.state.collectAsStateWithLifecycle()
    Surface(
        modifier = Modifier.fillMaxSize(),
        color = MaterialTheme.colorScheme.background
    ) {
        when (state.screen) {
            Screen.CONNECT -> ConnectScreen(state = state, viewModel = viewModel)
            Screen.SCANNER -> ScannerScreen(state = state, viewModel = viewModel)
            Screen.CONNECTED -> ConnectedScreen(state = state, viewModel = viewModel)
        }
    }
}
