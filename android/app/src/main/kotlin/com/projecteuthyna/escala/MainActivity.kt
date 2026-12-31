package com.projecteuthyna.escala

import android.content.Intent
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.design.Arriving
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.Shell
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.Wordmark
import com.projecteuthyna.escala.design.cobalt
import com.projecteuthyna.escala.join.SignIn
import com.projecteuthyna.escala.join.Uninvited
import com.projecteuthyna.escala.join.Welcome
import com.projecteuthyna.escala.model.Destination
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.phone.Notice
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {
    private lateinit var signIn: SignIn

    override fun onCreate(savedInstanceState: Bundle?) {
        // Every page has a dark bar at its top and its bottom, so the phone's own marks are always pale.
        enableEdgeToEdge(SystemBarStyle.dark(android.graphics.Color.TRANSPARENT), SystemBarStyle.dark(android.graphics.Color.TRANSPARENT))
        super.onCreate(savedInstanceState)
        signIn = SignIn(this)
        if (savedInstanceState == null) {
            // A build for a developer's machine can be told of another site, handed a sign-in, and sent to a page.
            if (BuildConfig.DEBUG) Model.start(this, intent.getStringExtra("server"), intent.getStringExtra("token"))
            Model.scope.launch {
                Model.arrive()
                if (BuildConfig.DEBUG) intent.getStringExtra("open")?.let { Model.open(Model.service.address(it)) }
                handle(intent)
            }
        }
        setContent { Root(signIn) }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        handle(intent)
    }

    /** What the app was opened with: a notification's page, a sign-in coming back, or an address of the site's. */
    private fun handle(intent: Intent) {
        intent.getStringExtra(Notice.PATH)?.let {
            intent.removeExtra(Notice.PATH)
            if (Model.kept != null) Destination.of(Model.service.address(it), Model.service.server)?.let(Model::jump)
            return
        }
        val address = intent.data ?: return
        intent.data = null
        if (address.scheme == "insideescala-dev" || address.path == "/app/signed-in") return signIn.returned(address)
        Destination.of(address.toString(), Model.service.server)?.let(Model::jump)
    }
}

@Composable
fun Root(signIn: SignIn) {
    val colors = lightColorScheme(
        primary = Palette.accent, onPrimary = Palette.onAccent, surface = Palette.surfaceRaised, onSurface = Palette.textStrong,
        background = Palette.surfaceFlat, onBackground = Palette.textBody, surfaceContainer = Palette.surfaceRaised, surfaceContainerHigh = Palette.surfaceRaised,
        onSurfaceVariant = Palette.textMuted, outline = Palette.borderStrong, outlineVariant = Palette.borderDefault, error = Palette.critical,
    )
    MaterialTheme(colorScheme = colors) {
        CompositionLocalProvider(LocalContentColor provides Palette.textBody) {
            when (Model.standing) {
                Model.Where.Out -> Welcome(signIn)
                Model.Where.Arriving -> Box(Modifier.fillMaxSize().background(Palette.cobalt), contentAlignment = Alignment.Center) { Wordmark(140.dp) }
                Model.Where.Unreached -> UnderInk { Arriving(true, "Inside Escala") { Model.scope.launch { Model.arrive() } } }
                Model.Where.Uninvited -> UnderInk { Uninvited() }
                Model.Where.Here -> Shell(front = { Front(it) }, page = { Opened(it) })
                Model.Where.Outdated -> UnderInk {
                    // For an app too old for the service to talk with.
                    Column(Modifier.fillMaxSize().padding(24.dp), verticalArrangement = Arrangement.spacedBy(14.dp, Alignment.CenterVertically), horizontalAlignment = Alignment.CenterHorizontally) {
                        Text("It’s time to update.", Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.headline1, textAlign = TextAlign.Center)
                        Text("Get the newest Inside Escala from Google Play to go on.", color = Palette.textBody, style = Type.reading, textAlign = TextAlign.Center)
                    }
                }
            }
        }
    }
}

/** A page with no bar of its own: the phone's status stays on the charcoal. */
@Composable
private fun UnderInk(content: @Composable () -> Unit) {
    Column(Modifier.fillMaxSize().background(Palette.surfaceInk)) {
        Box(Modifier.fillMaxWidth().statusBarsPadding())
        Box(Modifier.weight(1f).fillMaxWidth().background(Palette.surfaceFlat)) { content() }
        Box(Modifier.fillMaxWidth().background(Color.Transparent).padding(bottom = 0.dp))
    }
}
