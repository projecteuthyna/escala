package com.projecteuthyna.escala.messages

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.ScrollableState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.defaultMinSize
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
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
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.core.content.ContextCompat
import com.projecteuthyna.escala.design.Arriving
import com.projecteuthyna.escala.design.Avatar
import com.projecteuthyna.escala.design.Entry
import com.projecteuthyna.escala.design.Glyph
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.Pill
import com.projecteuthyna.escala.design.PillButton
import com.projecteuthyna.escala.design.Problem
import com.projecteuthyna.escala.design.Quiet
import com.projecteuthyna.escala.design.Refreshing
import com.projecteuthyna.escala.design.SearchBox
import com.projecteuthyna.escala.design.SectionLabel
import com.projecteuthyna.escala.design.ShellHead
import com.projecteuthyna.escala.design.SwitchRow
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.cobalt
import com.projecteuthyna.escala.design.glyphGround
import com.projecteuthyna.escala.model.Found
import com.projecteuthyna.escala.model.FoundRoom
import com.projecteuthyna.escala.model.Invite
import com.projecteuthyna.escala.model.Invited
import com.projecteuthyna.escala.model.Laid
import com.projecteuthyna.escala.model.Listed
import com.projecteuthyna.escala.model.Listing
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Profile
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.SignUpLink
import com.projecteuthyna.escala.model.attempt
import com.projecteuthyna.escala.model.peopleCount
import com.projecteuthyna.escala.model.piece
import com.projecteuthyna.escala.model.written
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/** The Messages app: one's conversations, and whoever and whatever a search turns up. */
@Composable
fun MessagesTab() {
    var typed by rememberSaveable { mutableStateOf("") }
    var found by remember { mutableStateOf<Found?>(null) }
    var writing by remember { mutableStateOf(false) }
    val on = Model.me?.messages == true

    // What a search turns up beyond one's own conversations; with nothing typed, the open rooms there are to join.
    suspend fun look() {
        if (!on) return
        if (typed.isNotEmpty()) delay(150)
        found = attempt { Model.service.get<Found>("/api/messages/find?q=${written(typed).orEmpty().piece}") }
    }
    LaunchedEffect(typed, Model.listing?.conversations?.size ?: 0, on) { look() }

    Column(Modifier.fillMaxSize().background(Palette.surfaceFlat)) {
        ShellHead()
        Row(Modifier.fillMaxWidth().background(Palette.cobalt).heightIn(min = 68.dp).padding(start = 20.dp, end = 14.dp), verticalAlignment = Alignment.CenterVertically) {
            Text("Messages", Modifier.weight(1f).semantics { heading() }, color = Palette.marble050, style = Type.serif(30), maxLines = 1)
            if (on) {
                Box(
                    Modifier.size(44.dp).clip(CircleShape).clickable(role = Role.Button) { writing = true }.clearAndSetSemantics { contentDescription = "New message" },
                    contentAlignment = Alignment.Center,
                ) { Box(Modifier.size(40.dp).background(Palette.marble050, CircleShape), contentAlignment = Alignment.Center) { Glyph("plus", 20.dp, Palette.cobalt) } }
            }
        }
        if (!on) TurnOn() else {
            SearchBox("Search", typed, { typed = it }, Modifier.padding(start = 16.dp, end = 16.dp, top = 16.dp, bottom = 8.dp))
            val listing = Model.listing
            val scope = rememberCoroutineScope()
            Refreshing({ Model.refreshList(); look() }, Modifier.weight(1f).fillMaxWidth()) {
                if (listing != null) Conversations(listing, typed, found)
                else Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState())) { Arriving(Model.listFailed, "Messages") { scope.launch { Model.refreshList() } } }
            }
        }
    }
    if (writing) NewMessage { writing = false }
}

/** One's conversations and invitations, then the neighbors and open rooms a search found. */
@Composable
private fun Conversations(listing: Listing, typed: String, found: Found?) {
    val q = written(typed).orEmpty().lowercase()
    val mine = listing.conversations.filter { talk ->
        q.isEmpty() || talk.title.lowercase().contains(q) || found?.people?.any { it.id == talk.with?.id } == true
    }
    val people = if (q.isEmpty()) emptyList() else found?.people.orEmpty().filter { one -> listing.conversations.none { it.with?.id == one.id } }
    // What was found a moment ago can name a room joined since.
    val rooms = found?.rooms.orEmpty().filter { one -> listing.conversations.none { it.id == one.id } }
    val list = rememberLazyListState()
    KeyboardLeaves(list)
    LazyColumn(Modifier.fillMaxSize(), state = list, contentPadding = PaddingValues(vertical = 6.dp)) {
        if (Model.listFailed) item(key = "failed") { Problem("Messages can’t be reached right now.", Modifier.padding(16.dp)) }
        if (q.isEmpty() && listing.invitations.isNotEmpty()) {
            item(key = "invitations") {
                SectionLabel(if (listing.invitations.size == 1) "Invitation" else "Invitations", Modifier.padding(start = 16.dp, end = 16.dp, top = 16.dp, bottom = 10.dp))
            }
            items(listing.invitations, key = { "invited ${it.id}" }) { InvitationCard(it, Modifier.padding(start = 16.dp, end = 16.dp, bottom = 10.dp)) }
        }
        items(mine, key = { "talk ${it.id}" }) { talk -> TalkRow(talk, Modifier.clickable(role = Role.Button) { Model.go(Route.Conversation(talk.id)) }) }
        if (q.isEmpty() && mine.isEmpty() && listing.invitations.isEmpty()) {
            item(key = "none") { Quiet("No conversations yet. Use + to start one.", Modifier.padding(16.dp)) }
        }
        if (people.isNotEmpty()) {
            item(key = "neighbors") { SectionLabel("Neighbors", Modifier.padding(start = 16.dp, end = 16.dp, top = 20.dp, bottom = 6.dp)) }
            items(people, key = { "person ${it.id}" }) { one ->
                FaceRow(one.id, one.name, if (one.unit.isEmpty()) null else "Unit ${one.unit}", modifier = Modifier.clickable(role = Role.Button) { Model.go(Route.Neighbor(one.id)) })
            }
        }
        if (rooms.isNotEmpty()) {
            item(key = "rooms") {
                SectionLabel(if (q.isEmpty()) "Open rooms you could join" else "Open rooms", Modifier.padding(start = 16.dp, end = 16.dp, top = 20.dp, bottom = 6.dp))
            }
            items(rooms, key = { "room ${it.id}" }) { OpenRoomRow(it) }
        }
        if (q.isNotEmpty() && mine.isEmpty() && people.isEmpty() && rooms.isEmpty() && found != null) {
            item(key = "no match") {
                Column {
                    Quiet("No neighbors or rooms match.", Modifier.padding(16.dp))
                    NotHereYet(Modifier.padding(horizontal = 16.dp))
                }
            }
        }
    }
}

/** Puts the keyboard away when what is under it is scrolled. */
@Composable
fun KeyboardLeaves(scroll: ScrollableState) {
    val focus = LocalFocusManager.current
    LaunchedEffect(scroll.isScrollInProgress) { if (scroll.isScrollInProgress) focus.clearFocus() }
}

/** A bell struck through, for a conversation that doesn't tell the phone of what is said. */
@Composable
fun Muted(size: Dp, tint: Color, modifier: Modifier = Modifier) {
    Box(
        modifier.semantics { contentDescription = "Muted" }.drawWithContent {
            drawContent()
            val edge = this.size.minDimension * 0.12f
            drawLine(tint, Offset(edge, edge), Offset(this.size.width - edge, this.size.height - edge), this.size.minDimension / 12f, StrokeCap.Round)
        },
    ) { Glyph("bell", size, tint) }
}

/** A conversation in the list: who it is with, when it was last spoken in, and the last thing said. */
@Composable
private fun TalkRow(talk: Listed, modifier: Modifier = Modifier) {
    Row(modifier.fillMaxWidth().semantics(mergeDescendants = true) {}.padding(horizontal = 16.dp, vertical = 9.dp), horizontalArrangement = Arrangement.spacedBy(13.dp), verticalAlignment = Alignment.CenterVertically) {
        Avatar(talk.face, talk.title, talk.isRoom, 48.dp)
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(talk.title, Modifier.weight(1f).alignByBaseline(), color = Palette.textStrong, style = Type.name, maxLines = 1, overflow = TextOverflow.Ellipsis)
                Text(Laid.listWhen(talk.lastAt), Modifier.alignByBaseline(), color = Palette.textMuted, style = Type.meta, maxLines = 1)
            }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                Text(talk.line, Modifier.weight(1f), color = if (talk.unread > 0) Palette.textStrong else Palette.textMuted, style = Type.sans(15), maxLines = 1, overflow = TextOverflow.Ellipsis)
                if (talk.muted) Muted(14.dp, Palette.textMuted)
                if (talk.unread > 0) {
                    Box(
                        Modifier.defaultMinSize(20.dp, 20.dp).background(Palette.highlight, CircleShape).padding(horizontal = 6.dp).clearAndSetSemantics { contentDescription = "${talk.unread} new" },
                        contentAlignment = Alignment.Center,
                    ) { Text(if (talk.unread > 99) "99+" else "${talk.unread}", color = Palette.highlightOn, style = Type.sans(12, FontWeight.Medium, height = 1.2f), maxLines = 1) }
                }
            }
        }
    }
}

/** Someone, or a room, as a row: their mark, their name, a line about them, and whatever ends the row. */
@Composable
fun FaceRow(
    id: String, name: String, line: String? = null, room: Boolean = false, you: Boolean = false, modifier: Modifier = Modifier, sides: Dp = 16.dp,
    end: @Composable RowScope.() -> Unit = {},
) {
    Row(modifier.fillMaxWidth().padding(horizontal = sides, vertical = 8.dp), horizontalArrangement = Arrangement.spacedBy(13.dp), verticalAlignment = Alignment.CenterVertically) {
        Avatar(id, name, room)
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(1.dp)) {
            Text(if (you) "$name (you)" else name, color = Palette.textStrong, style = Type.name)
            line?.let { Text(it, color = Palette.textMuted, style = Type.small) }
        }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically, content = end)
    }
}

/** A room one has been invited to, to join or decline. */
@Composable
private fun InvitationCard(invited: Invited, modifier: Modifier = Modifier) {
    var busy by remember { mutableStateOf(false) }
    var problem by remember { mutableStateOf(false) }
    val shape = RoundedCornerShape(14.dp)

    fun act(what: suspend () -> Boolean) {
        busy = true
        Model.scope.launch { problem = !what(); busy = false }
    }

    Column(modifier.fillMaxWidth().clip(shape).background(Palette.surfaceRaised).border(1.dp, Palette.borderFaint, shape).padding(14.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Row(Modifier.fillMaxWidth().clickable(role = Role.Button) { Model.go(Route.Room(invited.id)) }, horizontalArrangement = Arrangement.spacedBy(13.dp), verticalAlignment = Alignment.CenterVertically) {
            Avatar(invited.id, invited.name, true, 48.dp)
            Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(1.dp)) {
                Text(invited.name, color = Palette.textStrong, style = Type.name)
                Text("${invited.invitedBy} invited you", color = Palette.textMuted, style = Type.small)
            }
        }
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            PillButton("Join", small = true, enabled = !busy) { act { Model.join(invited.id) } }
            PillButton("Decline", Pill.Outlined, small = true, enabled = !busy) {
                act {
                    val went = attempt { Model.service.post("/api/messages/conversations/${invited.id}/decline") } != null
                    Model.refreshList()
                    went
                }
            }
        }
        if (problem) Problem("That didn’t work. Try again in a moment.")
    }
}

/** An open room one isn't in: its page, or straight in. `joined` is called on the way to either. */
@Composable
fun OpenRoomRow(room: FoundRoom, joined: () -> Unit = {}) {
    var busy by remember { mutableStateOf(false) }
    Row(verticalAlignment = Alignment.CenterVertically) {
        FaceRow(
            room.id, room.name, room.purpose.ifEmpty { peopleCount(room.people) }, room = true,
            modifier = Modifier.weight(1f).clickable(role = Role.Button) { joined(); Model.go(Route.Room(room.id)) },
        )
        PillButton("Join", Pill.Outlined, Modifier.padding(end = 16.dp).semantics { contentDescription = "Join ${room.name}" }, small = true, enabled = !busy) {
            busy = true
            Model.scope.launch { if (Model.join(room.id)) joined(); busy = false }
        }
    }
}

/** The last row where neighbors are looked for: an invitation for one who isn't here yet. */
@Composable
fun NotHereYet(modifier: Modifier = Modifier) {
    var link by remember { mutableStateOf<SignUpLink?>(null) }
    var failed by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val context = LocalContext.current

    Column(modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        val mine = link
        if (mine != null) {
            InviteRow("Send your invitation", "Once they’ve joined and turned on Messages, you can write to them.") {
                val send = Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, "${Invite.says} ${Invite.address(mine)}")
                context.startActivity(Intent.createChooser(send, null))
            }
        } else {
            InviteRow("Don’t see them?", "They may not have joined, or may have Messages off. Invite a neighbor.") {
                scope.launch {
                    link = attempt { Model.service.get<SignUpLink>("/api/membership/link") }
                    failed = link == null
                }
            }
        }
        if (failed) Problem("Your invitation didn’t open just now. Try again in a minute.")
    }
}

@Composable
private fun InviteRow(title: String, line: String, press: () -> Unit) {
    Row(Modifier.fillMaxWidth().clickable(role = Role.Button, onClick = press).padding(vertical = 8.dp), horizontalArrangement = Arrangement.spacedBy(13.dp), verticalAlignment = Alignment.CenterVertically) {
        Box(Modifier.size(46.dp).background(Palette.glyphGround, CircleShape), contentAlignment = Alignment.Center) { Glyph("mail", 20.dp, Palette.cobalt700) }
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(1.dp)) {
            Text(title, color = Palette.textStrong, style = Type.sans(17, FontWeight.Medium))
            Text(line, color = Palette.textMuted, style = Type.small)
        }
    }
}

/** For a member who hasn't turned Messages on. */
@Composable
private fun TurnOn() {
    var profile by remember { mutableStateOf(Profile()) }
    var notify by rememberSaveable { mutableStateOf(true) }
    var arrived by remember { mutableStateOf(false) }
    var busy by remember { mutableStateOf(false) }
    var failed by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val context = LocalContext.current
    val scroll = rememberScrollState()
    // The phone's answer is heard before the page changes under the question.
    val asks = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) {
        Model.phone.answered()
        Model.scope.launch { Model.arrive() }
    }

    LaunchedEffect(Unit) {
        if (arrived) return@LaunchedEffect
        try {
            profile = Model.service.get<Profile>("/api/membership/profile")
            arrived = true
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (_: Exception) {
            failed = true
        }
    }

    suspend fun turnOn() {
        busy = true
        failed = false
        try {
            val went = attempt {
                Model.service.post("/api/membership/profile", "name" to profile.name, "unit" to profile.unit, "email" to profile.email, "phone" to profile.phone, "about" to profile.about)
                Model.service.post("/api/membership/messages", "on" to true)
            } != null
            if (!went) {
                failed = true
                return
            }
        } finally {
            busy = false
        }
        val mustAsk = Build.VERSION.SDK_INT >= 33 && ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        if (notify && mustAsk) {
            asks.launch(Manifest.permission.POST_NOTIFICATIONS)
            return
        }
        if (notify) Model.phone.answered()
        Model.scope.launch { Model.arrive() }
    }

    KeyboardLeaves(scroll)
    Column(Modifier.fillMaxSize().verticalScroll(scroll).padding(top = 26.dp, bottom = 16.dp), verticalArrangement = Arrangement.spacedBy(20.dp)) {
        val sides = Modifier.padding(horizontal = 16.dp)
        Column(sides, verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Text("Talk with your neighbors", Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.headline1)
            Text("Message a neighbor, or join a room.", color = Palette.textBody, style = Type.reading)
        }
        Entry("Name", profile.name, { profile = profile.copy(name = it) }, sides, options = KeyboardOptions(capitalization = KeyboardCapitalization.Words))
        Entry("Unit (optional)", profile.unit, { profile = profile.copy(unit = it) }, sides, most = 20)
        Quiet("When Messages is on, neighbors can find you by name, or by unit if you add it. They can see your profile and write to you.", sides)
        SwitchRow("Notify me when a neighbor writes", "Your phone will ask you to allow it.", notify) { notify = it }
        if (failed) Problem("That didn’t go through. Try again in a moment.", sides)
        PillButton("Turn on Messages", modifier = sides, wide = true, enabled = !busy && arrived && written(profile.name) != null) { scope.launch { turnOn() } }
    }
}
