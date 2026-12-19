package com.micbridge.app

import android.app.Application

/** Application-scoped owner of the MicBridge session controller. */
class MicBridgeApplication : Application() {
    val controller: MicBridgeController by lazy { MicBridgeController(this) }
}
