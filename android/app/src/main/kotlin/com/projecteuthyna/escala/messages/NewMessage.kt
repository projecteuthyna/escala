package com.projecteuthyna.escala.messages

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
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
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.design.Avatar
import com.projecteuthyna.escala.design.Entry
import com.projecteuthyna.escala.design.Glyph
import com.projecteuthyna.escala.design.Modal
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.PillButton
import com.projecteuthyna.escala.design.Problem
import com.projecteuthyna.escala.design.Quiet
import com.projecteuthyna.escala.design.SearchBox
import com.projecteuthyna.escala.design.SectionLabel
import com.projecteuthyna.escala.design.Spinner
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.glyphGround
import com.projecteuthyna.escala.model.Destination
import com.projecteuthyna.escala.model.Found
import com.projecteuthyna.escala.model.FoundPerson
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Person
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.Started
import com.projecteuthyna.escala.model.attempt
import com.projecteuthyna.escala.model.peopleCount
import com.projecteuthyna.escala.model.piece
import com.projecteuthyna.escala.model.written
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/** The word someone may put before a unit's number. */
private val unitWord = Regex("^(unit\\b|apt\\b\\.?|#)\\s*(?=\\S)")

/** Who a message is to: a neighbor, or a room. All of them are here to look through, and typing narrows them. */
@Composable
fun NewMessage(onClose: () -> Unit) {
    var typed by remember { mutableStateOf("") }
    var all by remember { mutableStateOf<Found?>(null) }
    var failed by remember { mutableStateOf(false) }
    var problem by remember { mutableStateOf(false) }
    var starting by remember { mutableStateOf(false) }

    LaunchedEffect(Unit) {
        failed = false
        try {
            all = Model.service.get<Found>("/api/messages/find?all=true")
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (_: Exception) {
            failed = true
        }
    }

    Modal("New message", onClose) {
        SearchBox("A neighbor, a unit or a room", typed, { typed = it }, Modifier.padding(start = 16.dp, end = 16.dp, top = 16.dp, bottom = 8.dp))
        val q = written(typed).orEmpty().lowercase()
        val unit = q.replace(unitWord, "")
        val talks = Model.listing?.conversations.orEmpty()
        val mine = talks.filter { it.isRoom && (q.isEmpty() || "${it.name}\n${it.purpose}".lowercase().contains(q)) }
        val others = all?.rooms.orEmpty().filter { room -> (q.isEmpty() || "${room.name}\n${room.purpose}".lowercase().contains(q)) && talks.none { it.id == room.id } }
        val people = all?.people.orEmpty().filter { q.isEmpty() || it.name.lowercase().contains(q) || (it.unit.isNotEmpty() && it.unit.lowercase().startsWith(unit)) }
        val list = rememberLazyListState()
        KeyboardLeaves(list)
        LazyColumn(Modifier.weight(1f).fillMaxWidth(), state = list, contentPadding = PaddingValues(vertical = 6.dp)) {
            if (failed) item(key = "failed") { Problem("Your neighbors can’t be reached right now. Try again in a moment.", Modifier.padding(16.dp)) }
            if (problem) item(key = "problem") { Problem("That didn’t work. Try again in a moment.", Modifier.padding(16.dp)) }
            if (all != null && q.isNotEmpty() && mine.isEmpty() && others.isEmpty() && people.isEmpty()) {
                item(key = "no match") { Quiet("No neighbors or rooms match.", Modifier.padding(16.dp)) }
            }
            if (q.isEmpty() || !(mine.isEmpty() && others.isEmpty()) || people.isEmpty()) {
                item(key = "rooms") { SectionLabel("Rooms", Modifier.padding(start = 16.dp, end = 16.dp, top = 12.dp, bottom = 6.dp)) }
                items(mine, key = { "mine ${it.id}" }) { room ->
                    FaceRow(
                        room.id, room.name, room.purpose.ifEmpty { peopleCount(room.people) }, room = true,
                        modifier = Modifier.clickable(role = Role.Button) { onClose(); Model.jump(Destination.Page(Route.Conversation(room.id))) },
                    )
                }
                items(others, key = { "open ${it.id}" }) { OpenRoomRow(it, onClose) }
                item(key = "start") {
                    Row(
                        Modifier.fillMaxWidth().clickable(role = Role.Button) { starting = true }.padding(horizontal = 16.dp, vertical = 8.dp),
                        horizontalArrangement = Arrangement.spacedBy(13.dp), verticalAlignment = Alignment.CenterVertically,
                    ) {
                        Box(Modifier.size(46.dp).background(Palette.glyphGround, CircleShape), contentAlignment = Alignment.Center) { Glyph("plus", 22.dp, Palette.cobalt700) }
                        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(1.dp)) {
                            Text("Start a room", color = Palette.textStrong, style = Type.sans(17, FontWeight.Medium))
                            Text("Don’t see the one you want?", color = Palette.textMuted, style = Type.small)
                        }
                    }
                }
            }
            if (all != null) {
                item(key = "neighbors") { SectionLabel("Neighbors", Modifier.padding(start = 16.dp, end = 16.dp, top = 20.dp, bottom = 6.dp)) }
                items(people, key = { "person ${it.id}" }) { one ->
                    FaceRow(
                        one.id, one.name, if (one.unit.isEmpty()) null else "Unit ${one.unit}",
                        modifier = Modifier.clickable(role = Role.Button) { Model.scope.launch { if (Model.write(one.id)) onClose() else problem = true } },
                    )
                }
                item(key = "not here") { NotHereYet(Modifier.padding(horizontal = 16.dp)) }
            } else if (!failed) {
                item(key = "arriving") { Box(Modifier.fillMaxWidth().padding(30.dp), contentAlignment = Alignment.Center) { Spinner() } }
            }
        }
    }
    if (starting) NewRoom(onClose = { starting = false }, started = { starting = false; onClose() })
}

/** Starting a room, as a page over the app. It closes with the new room open. */
@Composable
fun NewRoomSheet(onClose: () -> Unit) = NewRoom(onClose, onClose)

/** A new room: its name, what it is for, who can join, and who to invite. `started` is called once there is one. */
@Composable
private fun NewRoom(onClose: () -> Unit, started: () -> Unit) {
    var name by rememberSaveable { mutableStateOf("") }
    var purpose by rememberSaveable { mutableStateOf("") }
    var open by rememberSaveable { mutableStateOf(true) }
    var invite by remember { mutableStateOf(listOf<Person>()) }
    var failed by remember { mutableStateOf(false) }
    var busy by remember { mutableStateOf(false) }
    val scroll = rememberScrollState()

    fun start() {
        busy = true
        failed = false
        Model.scope.launch {
            val room = attempt { Model.service.ask<Started>("/api/messages/rooms", "name" to name, "purpose" to purpose, "open" to open, "invite" to invite.map { it.id }) }
            if (room == null) {
                failed = true
                busy = false
                return@launch
            }
            Model.refreshList()
            busy = false
            started()
            Model.jump(Destination.Page(Route.Conversation(room.id)))
        }
    }

    Modal("New room", onClose) {
        Column(Modifier.fillMaxSize().verticalScroll(scroll).padding(start = 16.dp, end = 16.dp, top = 24.dp, bottom = 16.dp), verticalArrangement = Arrangement.spacedBy(22.dp)) {
            Entry("Name", name, { name = it }, hint = "Dog owners", most = 60)
            Entry("What it’s for (optional)", purpose, { purpose = it }, hint = "Walks, sitters and the dog run", most = 140)
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text("Who can join", color = Palette.textStrong, style = Type.rowStrong)
                Choice(open, "Any resident", "It can be found by name, and anyone who joins reads what was said before.") { open = true }
                Choice(!open, "By invitation", "Only the people in it know it’s there. You invite them, and they read only what is said after they join.") { open = false }
            }
            PeoplePicker("Invite neighbors (optional)", invite, { invite = it })
            if (failed) Problem("The room wasn’t started. Try again.")
            PillButton("Start the room", wide = true, enabled = !busy && written(name) != null) { start() }
        }
    }
}

/** One of a few answers, of which one is chosen. */
@Composable
private fun Choice(chosen: Boolean, title: String, line: String, choose: () -> Unit) {
    val shape = RoundedCornerShape(12.dp)
    Row(
        Modifier.fillMaxWidth().clip(shape).background(Palette.surfaceRaised).border(1.dp, if (chosen) Palette.accent else Palette.borderDefault, shape)
            .selectable(chosen, role = Role.RadioButton, onClick = choose).padding(14.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        Box(Modifier.padding(top = 2.dp).size(21.dp).border(2.dp, if (chosen) Palette.accent else Palette.textMuted, CircleShape), contentAlignment = Alignment.Center) {
            if (chosen) Box(Modifier.size(11.dp).background(Palette.accent, CircleShape))
        }
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Text(title, color = Palette.textStrong, style = Type.sans(17))
            Text(line, color = Palette.textMuted, style = Type.small)
        }
    }
}

/** Finds neighbors by name or unit, and keeps the ones chosen. */
@Composable
fun PeoplePicker(label: String, chosen: List<Person>, onChosen: (List<Person>) -> Unit, without: List<String> = emptyList()) {
    var typed by remember { mutableStateOf("") }
    var found by remember { mutableStateOf<List<FoundPerson>?>(null) }

    LaunchedEffect(typed) {
        val q = written(typed)
        if (q == null) {
            found = null
            return@LaunchedEffect
        }
        delay(150)
        val now = attempt { Model.service.get<Found>("/api/messages/find?q=${q.piece}") } ?: return@LaunchedEffect
        found = now.people
    }
    val offered = if (written(typed) == null) null else found?.filter { one -> one.id !in without && chosen.none { it.id == one.id } }

    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Entry(label, typed, { typed = it }, hint = "Name or unit", options = KeyboardOptions(capitalization = KeyboardCapitalization.Words, autoCorrectEnabled = false))
        chosen.forEach { one ->
            Row(Modifier.fillMaxWidth().background(Palette.cobalt050, CircleShape).padding(start = 8.dp), horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically) {
                Avatar(one.id, one.name, size = 30.dp)
                Text(one.name, Modifier.weight(1f), color = Palette.textStrong, style = Type.sans(16))
                Box(
                    Modifier.size(44.dp).clip(CircleShape).clickable(role = Role.Button) { onChosen(chosen.filter { it.id != one.id }) }.clearAndSetSemantics { contentDescription = "Remove ${one.name}" },
                    contentAlignment = Alignment.Center,
                ) { Glyph("x", 16.dp, Palette.textMuted) }
            }
        }
        if (offered != null) {
            if (offered.isEmpty()) Quiet("No neighbors match.")
            offered.forEach { one ->
                FaceRow(
                    one.id, one.name, if (one.unit.isEmpty()) null else "Unit ${one.unit}", sides = 0.dp,
                    modifier = Modifier.clickable(role = Role.Button) { onChosen(chosen + Person(one.id, one.name)); typed = "" },
                )
            }
        }
    }
}
