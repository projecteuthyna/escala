package com.projecteuthyna.escala.home

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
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
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.design.Arriving
import com.projecteuthyna.escala.design.AskMark
import com.projecteuthyna.escala.design.Avatar
import com.projecteuthyna.escala.design.Band
import com.projecteuthyna.escala.design.DateCard
import com.projecteuthyna.escala.design.Foot
import com.projecteuthyna.escala.design.Front
import com.projecteuthyna.escala.design.Glyph
import com.projecteuthyna.escala.design.NoteBox
import com.projecteuthyna.escala.design.Opening
import com.projecteuthyna.escala.design.PageUnder
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.PartTitle
import com.projecteuthyna.escala.design.Pill
import com.projecteuthyna.escala.design.PillButton
import com.projecteuthyna.escala.design.Problem
import com.projecteuthyna.escala.design.Rule
import com.projecteuthyna.escala.design.Sheet
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.cobalt
import com.projecteuthyna.escala.design.glyphGround
import com.projecteuthyna.escala.design.lifted
import com.projecteuthyna.escala.messages.NewRoomSheet
import com.projecteuthyna.escala.model.Destination
import com.projecteuthyna.escala.model.GoodToKnow
import com.projecteuthyna.escala.model.Held
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Question
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.Showing
import com.projecteuthyna.escala.model.StandingRoom
import com.projecteuthyna.escala.model.Tab
import com.projecteuthyna.escala.model.attempt
import com.projecteuthyna.escala.model.piece
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.launch

private const val suggest = "What would make living at Escala better?"

/** What the home page shows, and the answer given to its question here. */
private data class Home(
    val rooms: List<StandingRoom>? = null,
    val question: Question? = null,
    val know: GoodToKnow? = null,
    val soon: List<Held> = emptyList(),
    val pick: String? = null,
)

private val seen = Seen<Home>()

/**
 * The home page: a question answered with one press, the rooms, a member's
 * invitation, the suggestion box, something good to know, and the next dates in Governance.
 */
@Composable
fun HomeTab() {
    var home by remember { mutableStateOf(seen.last ?: Home()) }
    var failed by remember { mutableStateOf(false) }
    var starting by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    fun keep(now: Home) { home = now; seen.last = now }

    suspend fun arrive() = coroutineScope {
        val asked = async { attempt { Model.service.get<Question?>("/api/question") } }
        val known = async { attempt { Model.service.get<GoodToKnow?>("/api/good-to-know") } }
        val held = async { attempt { Model.service.get<List<Held>>("/api/governance/meetings") } }
        try {
            keep(home.copy(rooms = Model.service.get("/api/rooms")))
            failed = false
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (error: Exception) {
            failed = home.rooms == null
            Model.heard(error)
        }
        val know = known.await()
        val soon = Held.comingUp(held.await().orEmpty())
        val next = asked.await()
        keep(home.copy(know = know, soon = soon))
        // One just answered here stays, with what everyone said.
        if (home.question?.slug != next?.slug || home.question?.taken == false) keep(home.copy(question = next, pick = null))
    }
    LaunchedEffect(Unit) { arrive() }

    Front(refresh = { arrive() }) {
        val rooms = home.rooms
        if (rooms == null) Arriving(failed, "Inside Escala") { scope.launch { arrive() } }
        else {
            Cover(home) { now, pick -> keep(home.copy(question = now, pick = pick)) }
            Under(home, rooms) { starting = true }
            Foot()
        }
    }
    if (starting) NewRoomSheet { starting = false }
}

/** The cobalt the page opens on. The box sits across its bottom edge. */
@Composable
private fun Cover(home: Home, answered: (Question, String) -> Unit) {
    Column(
        Modifier.fillMaxWidth().drawBehind { drawRect(Palette.cobalt, size = Size(size.width, (size.height - 64.dp.toPx()).coerceAtLeast(0f))) }
            .padding(start = 16.dp, end = 16.dp, top = 32.dp),
        verticalArrangement = Arrangement.spacedBy(32.dp),
    ) {
        Text(home.question?.ask ?: suggest, Modifier.semantics { heading() }, color = Palette.marble050, style = Type.opening)
        val question = home.question
        if (question != null) QuestionBox(question, home.pick, answered) else Sheet("The suggestion box is open.") { NoteBox() }
    }
}

@Composable
private fun Under(home: Home, rooms: List<StandingRoom>, start: () -> Unit) {
    Column(Modifier.fillMaxWidth().padding(start = 16.dp, end = 16.dp, top = 40.dp, bottom = 48.dp), verticalArrangement = Arrangement.spacedBy(40.dp)) {
        Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
            PartTitle("Rooms", Modifier.padding(bottom = 4.dp))
            rooms.forEach { room ->
                HomeCard(room.name, room.purpose, { Avatar(room.id, room.name, room = true, size = 40.dp) }) {
                    Model.go(if (room.isIn) Route.Conversation(room.id) else Route.Room(room.id))
                }
            }
            HomeCard("Start a room", "Wine, walking, dogs, bridge", {
                Box(Modifier.size(40.dp).background(Palette.glyphGround, CircleShape), contentAlignment = Alignment.Center) { Glyph("plus", 22.dp, Palette.cobalt700) }
            }) {
                // Someone who hasn't turned Messages on does that first.
                if (Model.me?.messages == true) start() else Model.jump(Destination.OfTab(Tab.Messages))
            }
        }
        Column {
            Rule()
            Column(Modifier.padding(vertical = 24.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
                Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    PartTitle("Know someone who should be here?")
                    Text("Neighbors join by invitation, and yours is ready to send.", color = Palette.textBody, style = Type.row)
                }
                PillButton("Invite a neighbor", Pill.Outlined) { Model.go(Route.Invite) }
            }
            Rule()
        }
        if (home.question != null) {
            Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
                PartTitle("The suggestion box is open.")
                Sheet {
                    Text(suggest, Modifier.padding(bottom = 16.dp), color = Palette.textBody, style = Type.row)
                    NoteBox()
                }
            }
        }
        home.know?.let { know ->
            Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
                PartTitle("Good to know")
                Sheet {
                    Text(know.title, color = Palette.textStrong, style = Type.serif(20, medium = true))
                    Text(know.body, Modifier.padding(top = 6.dp), color = Palette.textBody, style = Type.row)
                }
            }
        }
        if (home.soon.isNotEmpty()) {
            Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                PartTitle("Coming up", Modifier.padding(bottom = 4.dp))
                home.soon.forEach { held -> DateCard(held.date, held.name, held.says()) { Model.jump(Destination.Governance(Showing.Date(held.date))) } }
            }
        }
    }
}

/** A room, or the way to start one, on a raised card. */
@Composable
private fun HomeCard(title: String, line: String, leading: @Composable () -> Unit, open: () -> Unit) {
    val shape = RoundedCornerShape(14.dp)
    Row(
        Modifier.fillMaxWidth().lifted(shape).clip(shape).background(Palette.surfaceRaised).clickable(role = Role.Button, onClick = open)
            .semantics(mergeDescendants = true) {}.heightIn(min = 88.dp).padding(horizontal = 20.dp, vertical = 16.dp),
        horizontalArrangement = Arrangement.spacedBy(16.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        leading()
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(3.dp)) {
            Text(title, color = Palette.textStrong, style = Type.serif(20, medium = true))
            if (line.isNotEmpty()) Text(line, color = Palette.textMuted, style = Type.meta)
        }
    }
}

/** The question the site asks. It is answered with one press, and kept without a name. */
@Composable
private fun QuestionBox(question: Question, pick: String?, answered: (Question, String) -> Unit) {
    var busy by remember { mutableStateOf(false) }
    var failed by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    fun answer(id: String) {
        busy = true
        scope.launch {
            try {
                val now = attempt { Model.service.ask<Question>("/api/question/${question.slug.piece}", "pick" to id) }
                failed = now == null
                if (now != null) answered(now, id)
            } finally {
                busy = false
            }
        }
    }

    Sheet {
        val counts = question.counts
        if (!question.taken) {
            // The words are the control, on hairlines from edge to edge of the sheet.
            Column(Modifier.alpha(if (busy) 0.5f else 1f)) {
                question.options.forEachIndexed { at, one ->
                    Row(
                        Modifier.fillMaxWidth().clickable(enabled = !busy, role = Role.Button) { answer(one.id) }.padding(top = if (at == 0) 4.dp else 16.dp, bottom = 16.dp),
                        horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically,
                    ) {
                        Text(one.label, Modifier.weight(1f), color = Palette.textStrong, style = Type.serif(22))
                        Box(Modifier.size(20.dp).border(1.5.dp, Palette.borderStrong, CircleShape))
                    }
                    Rule()
                }
            }
            Text("We don’t keep your name with your answer.", Modifier.padding(top = 16.dp), color = Palette.textMuted, style = Type.small)
            if (failed) Problem("Your answer didn’t go through. Try again in a moment.", Modifier.padding(top = 12.dp))
        } else if (counts != null) {
            val total = counts.sumOf { it.count }.coerceAtLeast(1)
            Text("Here’s how we answered.", Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.part)
            counts.forEach { one ->
                Column(Modifier.padding(top = 12.dp).semantics(mergeDescendants = true) {}, verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    Row {
                        Text(question.options.firstOrNull { it.id == one.key }?.label.orEmpty(), Modifier.weight(1f), color = Palette.textStrong, style = Type.row)
                        Text("${one.count}", color = Palette.textStrong, style = Type.sans(16, FontWeight.Medium))
                    }
                    Box(Modifier.fillMaxWidth().height(8.dp)) {
                        Box(
                            Modifier.widthIn(min = 4.dp).fillMaxWidth(one.count.toFloat() / total).height(8.dp)
                                .background(if (one.key == pick) Palette.cobalt700 else Palette.cobalt200, RoundedCornerShape(4.dp)),
                        )
                    }
                }
            }
        } else {
            Text("Your answer is in.", Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.part)
            Text("We’ll show everyone’s at ${question.shownAt} answers.", Modifier.padding(top = 12.dp), color = Palette.textBody, style = Type.row)
        }
    }
}

/** An app that isn't open yet: what will be there, and a box for what people would like there. */
@Composable
fun LivingHereTab() {
    Front {
        Band("Living Here")
        PageUnder {
            Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
                Opening("Get the most out of living at Escala.")
                Text(
                    "There’s a lot to this building, and it can take years to learn it all. We’re going to gather it here: what the building offers, how to use it, and what your neighbors have found out along the way.",
                    color = Palette.textBody, style = Type.lead,
                )
                Text("Tell us what you’d like to know, or what you know that the rest of us should.", color = Palette.textBody, style = Type.lead)
            }
            Sheet {
                AskMark("What would you put in Living Here?", Type.part, Palette.textStrong, Modifier.padding(bottom = 12.dp).semantics { heading() })
                NoteBox("/living-here")
            }
        }
        Foot()
    }
}
