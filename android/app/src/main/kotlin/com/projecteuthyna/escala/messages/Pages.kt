package com.projecteuthyna.escala.messages

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Switch
import androidx.compose.material3.SwitchDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.design.Arriving
import com.projecteuthyna.escala.design.Ask
import com.projecteuthyna.escala.design.Avatar
import com.projecteuthyna.escala.design.BarWord
import com.projecteuthyna.escala.design.Card
import com.projecteuthyna.escala.design.Chevron
import com.projecteuthyna.escala.design.Entry
import com.projecteuthyna.escala.design.Gap
import com.projecteuthyna.escala.design.Glyph
import com.projecteuthyna.escala.design.Modal
import com.projecteuthyna.escala.design.Ornament
import com.projecteuthyna.escala.design.Page
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.Pill
import com.projecteuthyna.escala.design.PillButton
import com.projecteuthyna.escala.design.Problem
import com.projecteuthyna.escala.design.Quiet
import com.projecteuthyna.escala.design.SectionLabel
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.cobalt
import com.projecteuthyna.escala.design.follow
import com.projecteuthyna.escala.model.Destination
import com.projecteuthyna.escala.model.Listed
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Neighbor
import com.projecteuthyna.escala.model.Person
import com.projecteuthyna.escala.model.RoomPage
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.Tab
import com.projecteuthyna.escala.model.attempt
import com.projecteuthyna.escala.model.firstName
import com.projecteuthyna.escala.model.peopleCount
import com.projecteuthyna.escala.model.written
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch

/** Drawn so much higher than where it is laid out, so it lies across the edge above it. */
private fun Modifier.raised(by: Dp): Modifier = layout { measurable, constraints ->
    val placed = measurable.measure(constraints)
    val up = by.roundToPx()
    layout(placed.width, (placed.height - up).coerceAtLeast(0)) { placed.place(0, -up) }
}

/** The top of a room's or a person's page: cobalt, with their mark over its edge. */
@Composable
private fun Cover(id: String, name: String, room: Boolean = false, acts: @Composable RowScope.() -> Unit) {
    Column(Modifier.fillMaxWidth()) {
        Box(Modifier.fillMaxWidth().height(52.dp).background(Palette.cobalt).clipToBounds()) {
            Ornament(Palette.cobalt200.copy(alpha = 0.3f), Modifier.align(Alignment.BottomCenter).padding(start = 60.dp).width(180.dp).offset(y = 1.dp))
        }
        Row(Modifier.fillMaxWidth().raised(38.dp).padding(horizontal = 16.dp), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.Bottom) {
            Avatar(id, name, room, 78.dp, Modifier.border(4.dp, Palette.surfaceFlat, if (room) RoundedCornerShape(18.dp) else CircleShape))
            Row(Modifier.offset(y = 6.dp), horizontalArrangement = Arrangement.spacedBy(10.dp), content = acts)
        }
    }
}

/** One thing known about a room or a person, after a glyph for what kind of thing it is. An address leads somewhere. */
@Composable
fun Fact(glyph: String, text: String, address: String? = null) {
    val context = LocalContext.current
    Row(
        Modifier.fillMaxWidth().then(if (address != null) Modifier.clickable(role = Role.Button) { follow(context, address) } else Modifier).padding(horizontal = 16.dp, vertical = 13.dp),
        horizontalArrangement = Arrangement.spacedBy(14.dp),
    ) {
        Box(Modifier.width(24.dp).padding(top = 2.dp), contentAlignment = Alignment.Center) { Glyph(glyph, 18.dp, Palette.textMuted) }
        Text(text, Modifier.weight(1f), color = if (address != null) Palette.textLink else Palette.textBody, style = Type.sans(16))
    }
}

/** What else can be done on a page, under a word in its bar. */
@Composable
private fun More(acts: List<Act>) {
    var open by remember { mutableStateOf(false) }
    Box {
        BarWord("More") { open = true }
        Acts(open, { open = false }, acts)
    }
}

/** A room: what it is for, who is in it, and the way in or out. */
@Composable
fun RoomView(id: String) {
    var room by remember { mutableStateOf<RoomPage?>(null) }
    var failed by remember { mutableStateOf(false) }
    var problem by remember { mutableStateOf(false) }
    var editing by remember { mutableStateOf(false) }
    var inviting by remember { mutableStateOf(false) }
    var leaving by remember { mutableStateOf(false) }
    var asked by remember { mutableStateOf(false) }
    var busy by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val api = "/api/messages/conversations/$id"
    val talk = Model.listing?.conversations?.firstOrNull { it.id == id }

    suspend fun arrive() {
        try {
            room = Model.service.get<RoomPage>("/api/messages/rooms/$id")
            failed = false
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (error: Exception) {
            failed = true
            Model.heard(error)
        }
    }
    LaunchedEffect(id) { arrive() }

    fun act(what: String, then: suspend () -> Unit) {
        busy = true
        problem = false
        Model.scope.launch {
            if (attempt { Model.service.post("$api/$what") } != null) then() else problem = true
            busy = false
        }
    }

    val here = room
    Page(actions = {
        if (here != null && here.role.isNotEmpty()) {
            More(buildList {
                if (here.role == "owner") add(Act("Edit room") { editing = true })
                add(Act("Leave room", danger = true) { leaving = true })
            })
        }
    }) {
        if (here == null) Arriving(failed, "The room") { scope.launch { arrive() } } else {
            val isIn = here.role.isNotEmpty()
            Cover(here.id, here.name, room = true) {
                if (isIn) {
                    PillButton("Message", small = true) { Model.jump(Destination.Page(Route.Conversation(id))) }
                    if (here.open || here.role == "owner") PillButton("Invite", Pill.Outlined, small = true) { asked = false; inviting = true }
                } else {
                    PillButton("Join", small = true, enabled = !busy) {
                        busy = true
                        Model.scope.launch { problem = !Model.join(id); busy = false }
                    }
                    if (here.invitedBy != null) {
                        PillButton("Decline", Pill.Outlined, small = true, enabled = !busy) { act("decline") { Model.refreshList(); Model.paths[Tab.Messages] = emptyList() } }
                    }
                }
            }
            Gap(16.dp)
            Column(Modifier.padding(horizontal = 16.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
                Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    Text(here.name, Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.headline1)
                    if (here.purpose.isNotEmpty()) Text(here.purpose, color = Palette.textBody, style = Type.reading)
                }
                if (problem) Problem("That didn’t work. Try again in a moment.")
                if (asked) Quiet("Invited. They join if they accept.")
                Card(rows = buildList<@Composable () -> Unit> {
                    if (isIn && talk != null) add { NotifyRow(talk) }
                    val by = here.invitedBy
                    if (!isIn && by != null) add { Fact("mail", "$by invited you") }
                    add {
                        if (here.open) Fact("users", "Open to any resident. Anyone who joins can read what was said before.")
                        else Fact("key", "By invitation. People who join read only what is said after they come in.")
                    }
                    if (!isIn && here.count > 0) add { Fact("user", peopleCount(here.count)) }
                })
                if (isIn) SectionLabel(peopleCount(here.people.size), Modifier.padding(top = 4.dp))
            }
            if (isIn) {
                Gap(6.dp)
                here.people.forEach { one ->
                    val me = one.id == Model.me?.id
                    FaceRow(one.id, one.name, you = me, modifier = Modifier.clickable(role = Role.Button) { Model.go(if (me) Route.Account else Route.Neighbor(one.id)) }) {
                        if (one.role == "owner") Text("Owner", color = Palette.textMuted, style = Type.small)
                        Chevron()
                    }
                }
            }
            Gap(24.dp)
        }
    }

    if (here != null && editing) EditRoom(here, { editing = false }) { arrive(); Model.refreshList() }
    if (here != null && inviting) InviteToRoom(here, { inviting = false }) { asked = true }
    if (here != null && leaving) {
        Ask(
            "Leave ${here.name}?",
            when {
                here.count == 1 && !here.standing -> "You’re the only one in it. If you leave, the room and everything said in it are gone."
                here.open -> "You can join again whenever you like."
                else -> "You’d need a new invitation to come back."
            },
            yes = "Leave", no = "Stay", danger = true, onNo = { leaving = false },
        ) { act("leave") { Model.forgetTalk(id); Model.refreshList() } }
    }
}

/** Whether this conversation tells the phone of what is said. */
@Composable
fun NotifyRow(talk: Listed) {
    var problem by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    Column(Modifier.padding(horizontal = 16.dp, vertical = 10.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Row(
            Modifier.fillMaxWidth().heightIn(min = 44.dp).toggleable(!talk.muted, role = Role.Switch) { on -> scope.launch { problem = !Model.talk(talk.id).mute(!on) } },
            horizontalArrangement = Arrangement.spacedBy(14.dp), verticalAlignment = Alignment.CenterVertically,
        ) {
            Box(Modifier.width(24.dp), contentAlignment = Alignment.Center) { if (talk.muted) Muted(18.dp, Palette.textMuted) else Glyph("bell", 18.dp, Palette.textMuted) }
            Text("Notifications", Modifier.weight(1f), color = Palette.textStrong, style = Type.sans(17))
            Switch(!talk.muted, null, colors = SwitchDefaults.colors(
                checkedTrackColor = Palette.accent, checkedThumbColor = Palette.marble050, uncheckedTrackColor = Palette.surfaceRecessed,
                uncheckedThumbColor = Palette.charcoal450, uncheckedBorderColor = Palette.borderStrong,
            ))
        }
        if (problem) Problem("That didn’t work. Try again in a moment.")
    }
}

/** A room's name and what it is for, for its owner to change. */
@Composable
private fun EditRoom(room: RoomPage, close: () -> Unit, done: suspend () -> Unit) {
    var name by remember { mutableStateOf(room.name) }
    var purpose by remember { mutableStateOf(room.purpose) }
    var failed by remember { mutableStateOf(false) }
    var busy by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    fun save() {
        busy = true
        scope.launch {
            try {
                if (attempt { Model.service.post("/api/messages/rooms/${room.id}", "name" to written(name).orEmpty(), "purpose" to written(purpose).orEmpty()) } == null) {
                    failed = true
                    return@launch
                }
                done()
                close()
            } finally {
                busy = false
            }
        }
    }

    Modal("Edit room", close, actions = { BarWord("Save", enabled = !busy && written(name) != null) { save() } }) {
        Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(16.dp), verticalArrangement = Arrangement.spacedBy(20.dp)) {
            Entry("Name", name, { name = it }, hint = "The room’s name", most = 60)
            Entry("What it’s for", purpose, { purpose = it }, most = 140)
            if (failed) Problem("That didn’t work. Try again in a moment.")
        }
    }
}

/** Neighbors to ask into a room. */
@Composable
private fun InviteToRoom(room: RoomPage, close: () -> Unit, done: () -> Unit) {
    var chosen by remember { mutableStateOf(listOf<Person>()) }
    var failed by remember { mutableStateOf(false) }
    var busy by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    fun send() {
        busy = true
        scope.launch {
            try {
                if (attempt { Model.service.post("/api/messages/conversations/${room.id}/invite", "people" to chosen.map { it.id }) } == null) {
                    failed = true
                    return@launch
                }
                done()
                close()
            } finally {
                busy = false
            }
        }
    }

    Modal(room.name, close) {
        Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(16.dp), verticalArrangement = Arrangement.spacedBy(20.dp)) {
            PeoplePicker("Invite neighbors", chosen, { chosen = it }, without = room.people.map { it.id })
            if (failed) Problem("That didn’t work. Try again in a moment.")
            PillButton(if (chosen.size > 1) "Send ${chosen.size} invitations" else "Send the invitation", wide = true, enabled = !busy && chosen.isNotEmpty()) { send() }
        }
    }
}

/** A neighbor: what they have said of themselves, and the rooms shared with them. */
@Composable
fun NeighborView(id: String) {
    var card by remember { mutableStateOf<Neighbor?>(null) }
    var failed by remember { mutableStateOf(false) }
    var problem by remember { mutableStateOf(false) }
    var blocking by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    suspend fun arrive() {
        try {
            card = Model.service.get<Neighbor>("/api/messages/people/$id")
            failed = false
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (error: Exception) {
            failed = true
            Model.heard(error)
        }
    }
    LaunchedEffect(id) { arrive() }

    suspend fun block(on: Boolean) {
        problem = attempt { Model.service.post("/api/messages/people/$id/${if (on) "block" else "unblock"}") } == null
        arrive()
        Model.refreshList()
    }

    val here = card
    Page(actions = {
        if (here != null && !here.blocked) More(listOf(Act("Block ${firstName(here.name)}", danger = true) { blocking = true }))
    }) {
        if (here == null) Arriving(failed, "Their profile") { scope.launch { arrive() } } else {
            Cover(here.id, here.name) {
                if (here.blocked) PillButton("Unblock", Pill.Outlined, small = true) { scope.launch { block(false) } }
                else PillButton("Message", small = true) { Model.scope.launch { problem = !Model.write(id) } }
            }
            Gap(16.dp)
            Column(Modifier.padding(horizontal = 16.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
                Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    Text(here.name, Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.headline1)
                    if (here.about.isNotEmpty()) Text(here.about, color = Palette.textBody, style = Type.reading)
                    if (here.blocked) Quiet("You’ve blocked ${firstName(here.name)}. You don’t see what they write, and they aren’t told.")
                }
                if (problem) Problem("That didn’t work. Try again in a moment.")
                val talk = Model.listing?.conversations?.firstOrNull { it.with?.id == id }
                if (talk != null || here.unit.isNotEmpty() || here.email.isNotEmpty() || here.phone.isNotEmpty()) {
                    Card(rows = buildList<@Composable () -> Unit> {
                        if (talk != null && !here.blocked) add { NotifyRow(talk) }
                        if (here.unit.isNotEmpty()) add { Fact("house", "Unit ${here.unit}") }
                        if (here.email.isNotEmpty()) add { Fact("mail", here.email, "mailto:${here.email}") }
                        if (here.phone.isNotEmpty()) add { Fact("phone", here.phone, "tel:${here.phone.filter { it.isDigit() || it == '+' }}") }
                    })
                }
                if (here.rooms.isNotEmpty()) SectionLabel("Rooms you’re both in", Modifier.padding(top = 4.dp))
            }
            Gap(6.dp)
            here.rooms.forEach { room ->
                FaceRow(room.id, room.name, room.purpose.ifEmpty { null }, room = true, modifier = Modifier.clickable(role = Role.Button) { Model.go(Route.Conversation(room.id)) }) { Chevron() }
            }
            Gap(24.dp)
        }
    }

    if (here != null && blocking) {
        Ask("Block ${firstName(here.name)}?", "You won’t see what they write. They aren’t told.", yes = "Block", danger = true, onNo = { blocking = false }) { scope.launch { block(true) } }
    }
}
