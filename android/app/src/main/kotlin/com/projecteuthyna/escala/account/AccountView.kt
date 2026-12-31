package com.projecteuthyna.escala.account

import android.Manifest
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.os.Build
import android.provider.Settings
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.wrapContentHeight
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LifecycleEventEffect
import com.projecteuthyna.escala.BuildConfig
import com.projecteuthyna.escala.design.Arriving
import com.projecteuthyna.escala.design.Ask
import com.projecteuthyna.escala.design.Avatar
import com.projecteuthyna.escala.design.BarWord
import com.projecteuthyna.escala.design.Card
import com.projecteuthyna.escala.design.CardRow
import com.projecteuthyna.escala.design.Entry
import com.projecteuthyna.escala.design.Foot
import com.projecteuthyna.escala.design.Page
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.Pill
import com.projecteuthyna.escala.design.PillButton
import com.projecteuthyna.escala.design.Problem
import com.projecteuthyna.escala.design.Quiet
import com.projecteuthyna.escala.design.SectionLabel
import com.projecteuthyna.escala.design.SwitchRow
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.follow
import com.projecteuthyna.escala.model.Invite
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Profile
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.SignUpLink
import com.projecteuthyna.escala.model.Wants
import com.projecteuthyna.escala.model.attempt
import com.projecteuthyna.escala.model.status
import com.projecteuthyna.escala.model.written
import com.projecteuthyna.escala.phone.Phone
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch

/** Whoever is here: their invitation and profile, what their phone tells them of, and the ways out. */
@Composable
fun AccountView() {
    var wants by remember { mutableStateOf<Wants?>(null) }
    var problem by remember { mutableStateOf(false) }
    var deleting by remember { mutableStateOf(false) }
    var leaving by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val context = LocalContext.current
    val me = Model.me

    LaunchedEffect(Unit) {
        Model.phone.look()
        wants = attempt { Model.service.get<Wants>("/api/phones/wants") }
        problem = wants == null
    }
    // Notifications may have been turned on or off in the phone's settings while the app was behind them.
    LifecycleEventEffect(Lifecycle.Event.ON_RESUME) { Model.phone.look() }

    fun want(now: Wants) {
        val before = wants ?: return
        wants = now
        scope.launch {
            problem = attempt { Model.service.post("/api/phones/wants", "messages" to now.messages, "news" to now.news, "governance" to now.governance) } == null
            if (problem) wants = before
        }
    }

    Page("Your account") {
        Column(Modifier.fillMaxWidth().padding(16.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
            Row(horizontalArrangement = Arrangement.spacedBy(16.dp), verticalAlignment = Alignment.CenterVertically) {
                Avatar(me?.id.orEmpty(), me?.name.orEmpty(), size = 62.dp)
                Column(verticalArrangement = Arrangement.spacedBy(1.dp)) {
                    Text(me?.name.orEmpty(), Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.title1)
                    Text(if (me?.messages == true) "Neighbors can find you" else "Messages is off", color = Palette.textMuted, style = Type.small)
                }
            }
            Card(
                { CardRow("Invite a neighbor", "Your invitation, ready to send") { Model.go(Route.Invite) } },
                { CardRow("Profile", "Messages on or off, and what neighbors see of you") { Model.go(Route.Profile) } },
                { CardRow("Surveys", "Opens on the web") { follow(context, "/surveys") } },
            )
            SectionLabel("Notifications", Modifier.padding(top = 8.dp))
            Notifications(wants, ::want)
            if (problem) Problem("That didn’t go through. Try again in a moment.")
            Card(Modifier.padding(top = 8.dp), listOf(
                { CardRow("Sign out", goes = false) { leaving = true } },
                { CardRow("Delete my account", tone = Palette.criticalStrong, goes = false) { deleting = true } },
            ))
            Text("Version ${BuildConfig.VERSION_NAME}", Modifier.fillMaxWidth(), color = Palette.textMuted, style = Type.meta, textAlign = TextAlign.Center)
        }
        Foot()
    }
    DeletesAccount(deleting) { deleting = false }
    if (leaving) Ask("Sign out?", yes = "Sign out", onNo = { leaving = false }) { Model.scope.launch { Model.signOut() } }
}

/** What the phone tells of: the way to allow it, the way to its settings where it was refused, or each kind to turn on and off. */
@Composable
private fun Notifications(wants: Wants?, want: (Wants) -> Unit) {
    val context = LocalContext.current
    val asking = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { Model.phone.answered() }
    fun settings() {
        try {
            context.startActivity(Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE, context.packageName))
        } catch (_: Exception) {
        }
    }
    when (Model.phone.allowed) {
        Phone.Allowed.NotAsked -> Card({
            CardRow("Turn on notifications", "Your phone will ask you to allow them.") {
                if (Build.VERSION.SDK_INT >= 33) asking.launch(Manifest.permission.POST_NOTIFICATIONS)
                else {
                    // An older phone has nothing to ask with: they are turned on in its settings.
                    Model.phone.answered()
                    settings()
                }
            }
        })
        Phone.Allowed.No -> Card({ CardRow("Notifications are off", "Turn them on for Inside Escala in your phone’s settings.") { settings() } })
        Phone.Allowed.Yes -> Card(
            { SwitchRow("Messages", "Private messages, rooms and invitations", wants?.messages ?: true, enabled = wants != null) { on -> wants?.let { want(it.copy(messages = on)) } } },
            { SwitchRow("Show the words when locked", "Off, a notification says only who wrote", Model.showsWords) { Model.show(it) } },
            { SwitchRow("News", "When something new is out", wants?.news ?: true, enabled = wants != null) { on -> wants?.let { want(it.copy(news = on)) } } },
            { SwitchRow("Governance", "The day before a meeting, and when its minutes are in", wants?.governance ?: true, enabled = wants != null) { on -> wants?.let { want(it.copy(governance = on)) } } },
        )
    }
}

/** What neighbors see of someone, and whether they can be found at all. */
@Composable
fun ProfileView() {
    var kept by remember { mutableStateOf<Profile?>(null) }
    var words by remember { mutableStateOf(Profile()) }
    var failed by remember { mutableStateOf(false) }
    var problem by remember { mutableStateOf("") }
    var stuck by remember { mutableStateOf(false) }
    var busy by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    suspend fun arrive() {
        if (kept != null) return
        try {
            val now: Profile = Model.service.get("/api/membership/profile")
            kept = now
            words = now
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (_: Exception) {
            failed = true
        }
    }
    suspend fun turn(on: Boolean) {
        busy = true
        try {
            stuck = attempt { Model.service.post("/api/membership/messages", "on" to on) } == null
            if (!stuck) Model.arrive()
        } finally {
            busy = false
        }
    }
    suspend fun save() {
        busy = true
        problem = ""
        try {
            Model.service.post("/api/membership/profile", "name" to words.name, "unit" to words.unit, "email" to words.email, "phone" to words.phone, "about" to words.about)
            val now: Profile = Model.service.get("/api/membership/profile")
            kept = now
            words = now
            Model.arrive()
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (error: Exception) {
            problem = if (error.status == 400) "Check the email address and try again." else "Your changes weren’t saved. Try again in a moment."
        } finally {
            busy = false
        }
    }
    LaunchedEffect(Unit) { arrive() }

    Page("Profile", actions = { BarWord("Save", enabled = !busy && kept != null && words != kept && written(words.name) != null) { scope.launch { save() } } }) {
        if (kept == null) Arriving(failed, "Your profile") { failed = false; scope.launch { arrive() } }
        else Column(Modifier.fillMaxWidth().padding(16.dp), verticalArrangement = Arrangement.spacedBy(20.dp)) {
            Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) { Avatar(Model.me?.id.orEmpty(), words.name, size = 86.dp) }
            val on = Model.me?.messages == true
            Card({
                SwitchRow(
                    "Messages",
                    if (on) "Neighbors can find you, see your profile and write to you."
                    else "Neighbors can’t find you, see your profile or write to you. Your rooms and conversations are kept for when you turn it on.",
                    on, enabled = !busy,
                ) { next -> scope.launch { turn(next) } }
            })
            if (stuck) Problem("That didn’t go through. Try again in a moment.")
            Entry("Name", words.name, { words = words.copy(name = it) }, hint = "Your name", options = KeyboardOptions(capitalization = KeyboardCapitalization.Words))
            Entry("About you", words.about, { words = words.copy(about = it) }, hint = "A line about you")
            Entry("Unit", words.unit, { words = words.copy(unit = it) }, hint = "Unit number", most = 20)
            Entry("Email", words.email, { words = words.copy(email = it) }, hint = "Email", most = 254, options = KeyboardOptions(capitalization = KeyboardCapitalization.None, autoCorrectEnabled = false, keyboardType = KeyboardType.Email))
            Entry("Phone", words.phone, { words = words.copy(phone = it) }, hint = "Phone", most = 30, options = KeyboardOptions(keyboardType = KeyboardType.Phone))
            Quiet("Neighbors see whatever you fill in here while Messages is on.")
            if (problem.isNotEmpty()) Problem(problem)
        }
    }
}

/** A member's invitation: the words that go with it, the ways to send it, and the way to make another. */
@Composable
fun InviteView() {
    var link by remember { mutableStateOf<SignUpLink?>(null) }
    var failed by remember { mutableStateOf(false) }
    var problem by remember { mutableStateOf(false) }
    var copied by remember { mutableStateOf(false) }
    var replacing by remember { mutableStateOf(false) }
    var busy by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    suspend fun arrive() {
        try {
            link = Model.service.get("/api/membership/link")
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (_: Exception) {
            failed = true
        }
    }
    suspend fun name(on: Boolean) {
        busy = true
        try {
            problem = attempt { Model.service.post("/api/membership/link/named", "on" to on) } == null
            if (!problem) link = link?.copy(named = on)
        } finally {
            busy = false
        }
    }
    LaunchedEffect(Unit) { arrive() }

    Page("Invite a neighbor") {
        Column(Modifier.fillMaxWidth().padding(16.dp), verticalArrangement = Arrangement.spacedBy(18.dp)) {
            Text("Who should be here?", Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.headline1)
            Text("Inside Escala grows by invitation, one neighbor to another. Send yours to anyone in the building you’d like to see here.", color = Palette.textBody, style = Type.reading)
            val yours = link
            if (yours == null) Arriving(failed, "Your invitation") { failed = false; scope.launch { arrive() } }
            else {
                Yours(yours, copied) { copied = true }
                if (yours.name.isNotEmpty()) {
                    Card({
                        SwitchRow(
                            "Show my name", if (yours.named) "Anyone with your link will see that it’s from ${yours.name}." else "It will say it’s from a neighbor.",
                            yours.named, enabled = !busy,
                        ) { on -> scope.launch { name(on) } }
                    })
                }
                if (problem) Problem("That didn’t go through. Try again in a moment.")
                if (yours.joined > 0) Quiet(if (yours.joined == 1) "One neighbor has joined with your invitation." else "${yours.joined} neighbors have joined with your invitation.")
                Column {
                    Quiet("Sent it to the wrong person? Make a new link and this one stops working.")
                    Text(
                        "Make a new link", Modifier.heightIn(min = 44.dp).clickable(role = Role.Button) { replacing = true }.wrapContentHeight(),
                        color = Palette.textLink, style = Type.rowStrong,
                    )
                }
            }
        }
    }
    if (replacing) {
        Ask(
            "Make a new link?", "The link you have now stops working for everyone you’ve sent it to. Neighbors who have already joined stay.",
            yes = "Make a new link", no = "Keep this one", onNo = { replacing = false },
        ) {
            scope.launch {
                val new = attempt { Model.service.ask<SignUpLink>("/api/membership/link/new") }
                if (new != null) { link = new; copied = false } else problem = true
            }
        }
    }
}

/** The invitation as it will be sent, with the ways to send it. */
@Composable
private fun Yours(link: SignUpLink, copied: Boolean, onCopied: () -> Unit) {
    val context = LocalContext.current
    val address = Invite.address(link)
    val shape = RoundedCornerShape(16.dp)
    Column(Modifier.fillMaxWidth().clip(shape).background(Palette.surfaceRaised).border(1.dp, Palette.borderFaint, shape).padding(16.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
        Text(
            buildAnnotatedString {
                append(Invite.says)
                append(" ")
                withStyle(SpanStyle(color = Palette.textLink)) { append(address.replace(Regex("^https?://"), "")) }
            },
            color = Palette.textBody, style = Type.sans(16),
        )
        PillButton("Share", wide = true) {
            val send = Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, "${Invite.says} $address")
            context.startActivity(Intent.createChooser(send, null))
        }
        PillButton(if (copied) "Copied" else "Copy link only", Pill.Outlined, wide = true) {
            (context.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager).setPrimaryClip(ClipData.newPlainText("Invitation", address))
            onCopied()
        }
    }
}
