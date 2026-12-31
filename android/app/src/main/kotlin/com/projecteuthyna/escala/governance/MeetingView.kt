package com.projecteuthyna.escala.governance

import android.content.Context
import android.content.Intent
import android.provider.CalendarContract
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.text.selection.SelectionContainer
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
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.design.BlockedNote
import com.projecteuthyna.escala.design.Opened
import com.projecteuthyna.escala.design.Opening
import com.projecteuthyna.escala.design.PageUnder
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.PaperSheet
import com.projecteuthyna.escala.design.Papers
import com.projecteuthyna.escala.design.PartTitle
import com.projecteuthyna.escala.design.Pill
import com.projecteuthyna.escala.design.PillButton
import com.projecteuthyna.escala.design.Problem
import com.projecteuthyna.escala.design.Rule
import com.projecteuthyna.escala.design.Sheet
import com.projecteuthyna.escala.design.Spinner
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.follow
import com.projecteuthyna.escala.design.linked
import com.projecteuthyna.escala.model.Day
import com.projecteuthyna.escala.model.Held
import com.projecteuthyna.escala.model.Matter
import com.projecteuthyna.escala.model.Meeting
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Paper
import com.projecteuthyna.escala.model.Showing
import com.projecteuthyna.escala.model.attempt
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch
import java.time.LocalDate
import java.time.ZoneOffset

/**
 * A Board meeting, the annual meeting, or the day nominations for the Board
 * close, as the page under Governance's band: what it is and when, where it
 * is and how to join, and what is on the agenda, or what was decided, or how
 * to nominate.
 */
@OptIn(ExperimentalLayoutApi::class)
@Composable
internal fun MeetingPage(held: Held, list: List<Held>) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    val day = held.date
    var meeting by rememberKept<Meeting>()
    var papers by remember { mutableStateOf(emptyList<Paper>()) }
    var failed by remember { mutableStateOf(false) }
    var opened by remember { mutableStateOf<Opened?>(null) }

    suspend fun arrive() {
        try {
            meeting = Model.service.get<Meeting>("/api/governance/meetings/$day")
            failed = false
            attempt { Model.service.get<List<Paper>>("/api/governance/archive") }?.let { papers = Paper.of(it, held) }
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (error: Exception) {
            failed = meeting == null
            Model.heard(error)
        }
    }
    LaunchedEffect(day) { arrive() }

    val stage = held.stage()
    val past = stage == Held.Stage.Over
    val today = stage == Held.Stage.Today
    val (title, under) = held.headline()
    val hour = held.time?.let(Day::hour)
    val known = meeting

    // One button is filled: the calendar until the day, then Zoom, and the form while nominations are open.
    val acts: @Composable () -> Unit = {
        val zoom = known?.zoom?.link?.takeIf { it.isNotEmpty() }
        val calendar: @Composable (Pill) -> Unit = { kind -> PillButton("Add to calendar", kind, glyph = "calendar") { addToCalendar(context, held, known) } }
        FlowRow(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
            when {
                known?.form == true -> {
                    PillButton("Open the form") { opened = Opened("/api/governance/meetings/$day/form", "Nomination form") }
                    calendar(Pill.Outlined)
                }
                today && zoom != null -> {
                    PillButton("Join on Zoom") { follow(context, zoom) }
                    calendar(Pill.Outlined)
                }
                else -> {
                    calendar(if (known == null) Pill.Outlined else Pill.Filled)
                    zoom?.let { PillButton("Join on Zoom", Pill.Outlined) { follow(context, it) } }
                }
            }
        }
    }
    // The way on from a date that is over, to the next there is.
    val next = Held.next(list)?.takeIf { it.date > day }
    val onward: @Composable () -> Unit = { next?.let { PillButton("Go to ${Day.long(it.date)}") { Model.governing = Showing.Date(it.date) } } }

    PageUnder {
        Opening(
            title, whenSaid = if (past) null else listOfNotNull(if (today) null else Day.name(day), hour).joinToString(", "), say = under,
            actions = if (!past) acts else if (next != null) onward else null,
        )
        when {
            known != null -> {
                if (!past) {
                    if (held.closes) Place("Where the form goes", listOf("By email" to known.email, "In person" to known.place)) else Places(known, hour)
                }
                Rest(held, known, papers, past) { opened = Opened("/api/governance/meetings/$day/package", "Board package") }
            }
            failed -> Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                Problem("The rest of this date didn’t open just now.")
                PillButton("Try again", Pill.Outlined, small = true) { scope.launch { arrive() } }
            }
            else -> Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) { Spinner() }
        }
    }
    PaperSheet(opened) { opened = null }
}

/** Where a meeting is, and each way of being there. */
@Composable
private fun Places(meeting: Meeting, hour: String?) {
    val zoom = meeting.zoom?.let { zoom ->
        listOfNotNull("Meeting ID ${zoom.number}".takeIf { zoom.number.isNotEmpty() }, "Passcode ${zoom.passcode}".takeIf { zoom.passcode.isNotEmpty() })
            .ifEmpty { null }?.joinToString("\n") ?: "Opens in the Zoom app"
    }
    val phone = meeting.zoom?.takeIf { it.phone.isNotEmpty() }?.let { it.phone + if (it.number.isEmpty()) "" else ", then the meeting ID" }
    Place("Where", listOf(
        "In person" to (meeting.place?.let { listOfNotNull(it, hour).joinToString(", ") } ?: if (hour == null) "The time and place aren’t out yet." else "The place isn’t out yet."),
        "On Zoom" to (zoom ?: "The link isn’t out yet."), "By phone" to phone, "Earlier that day" to meeting.earlier,
    ))
}

/** The one thing beside the opening: where it is, each way of being there under its name. */
@Composable
private fun Place(title: String, facts: List<Pair<String, String?>>) {
    Sheet(title) {
        Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
            facts.forEach { (name, value) ->
                if (value != null) Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                    Text(name, color = Palette.textStrong, style = Type.rowStrong)
                    SelectionContainer { Text(linked(value), color = Palette.textBody, style = Type.row) }
                }
            }
        }
    }
}

/** What is under where a date is: what was decided and raised, its parts, its documents, and its agenda. */
@Composable
private fun Rest(held: Held, meeting: Meeting, papers: List<Paper>, past: Boolean, openPackage: () -> Unit) {
    val parts = if (!past || held.kind == "board") meeting.parts else emptyList()
    val agenda = meeting.decided == null && meeting.agenda.isNotEmpty() && !(past && meeting.usual)
    val hasPackage = meeting.`package` && papers.none { it.title.contains("package", ignoreCase = true) }
    if (meeting.decided == null && meeting.raised == null && parts.isEmpty() && papers.isEmpty() && !hasPackage && !agenda) return
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(40.dp)) {
        meeting.decided?.let { Part("What was decided") { Matters(it, past = true) } }
        meeting.raised?.let { Part("What owners raised") { Text(it, color = Palette.textBody, style = Type.reading) } }
        parts.forEach { part ->
            Part(part.title) {
                part.text?.let { Text(it, color = Palette.textBody, style = Type.reading) }
                part.items?.let { Matters(it, past) }
            }
        }
        if (papers.isNotEmpty()) Part("Documents") {
            if (papers.any { it.blocked == true }) BlockedNote()
            Papers(papers)
        }
        if (hasPackage) Box { PillButton("Open the Board package", Pill.Outlined, onClick = openPackage) }
        if (agenda) Part(if (past) "What was on the agenda" else "On the agenda") {
            if (meeting.usual) Text("The usual agenda. This meeting’s isn’t out yet.", color = Palette.textMuted, style = Type.row)
            Matters(meeting.agenda, past)
        }
    }
}

/** A part of the page under its name. */
@Composable
private fun Part(title: String, content: @Composable () -> Unit) {
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        PartTitle(title)
        content()
    }
}

/** Things a meeting takes up, a line between each: what it is, a note on it, and how it came out or whether owners can speak. */
@Composable
private fun Matters(items: List<Matter>, past: Boolean) {
    Column(Modifier.fillMaxWidth()) {
        items.forEach { item ->
            Rule()
            Row(Modifier.fillMaxWidth().padding(vertical = 12.dp).semantics(mergeDescendants = true) {}, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                Column(Modifier.weight(1f).alignByBaseline(), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                    Text(item.title, color = Palette.textStrong, style = Type.rowStrong)
                    item.note?.let { Text(it, color = Palette.textBody, style = Type.row) }
                }
                (item.outcome ?: "You can speak".takeIf { item.speak == true && !past })?.let {
                    Text(it, Modifier.widthIn(max = 120.dp).alignByBaseline(), color = Palette.textLink, style = Type.sans(15, FontWeight.Medium), textAlign = TextAlign.End)
                }
            }
        }
        Rule()
    }
}

/**
 * Hands a date to the phone's calendar, filled in, for the person to add
 * themself: the hour of a meeting, or the whole day where there is no hour
 * or it is the day nominations close.
 */
private fun addToCalendar(context: Context, held: Held, meeting: Meeting?) {
    val title = when {
        held.closes -> "Escala Board nominations close" + (held.time?.let { " at ${Day.hour(it)}" } ?: "")
        held.kind == "annual" -> "Escala annual meeting"
        else -> "Escala Board meeting"
    }
    val notes = meeting?.zoom?.let { zoom ->
        listOf(
            "Join on Zoom: ${zoom.link}", if (zoom.number.isEmpty()) "" else "Meeting ID: ${zoom.number}",
            if (zoom.passcode.isEmpty()) "" else "Passcode: ${zoom.passcode}", if (zoom.phone.isEmpty()) "" else "By phone: ${zoom.phone}",
        ).filter { it.isNotEmpty() }
    }.orEmpty() + Model.service.address("/governance/meetings/${held.date}")
    try {
        val add = Intent(Intent.ACTION_INSERT, CalendarContract.Events.CONTENT_URI)
            .putExtra(CalendarContract.Events.TITLE, title).putExtra(CalendarContract.Events.DESCRIPTION, notes.joinToString("\n"))
        val time = held.time
        if (time != null && !held.closes) {
            val begins = Day.moment(held.date, time).toEpochMilli()
            add.putExtra(CalendarContract.EXTRA_EVENT_BEGIN_TIME, begins).putExtra(CalendarContract.EXTRA_EVENT_END_TIME, begins + 3_600_000)
                .putExtra(CalendarContract.Events.EVENT_TIMEZONE, Day.seattle.id)
        } else {
            // A whole day is kept from midnight to midnight on the world's clock.
            val begins = LocalDate.parse(held.date).atStartOfDay(ZoneOffset.UTC).toInstant().toEpochMilli()
            add.putExtra(CalendarContract.EXTRA_EVENT_ALL_DAY, true).putExtra(CalendarContract.EXTRA_EVENT_BEGIN_TIME, begins)
                .putExtra(CalendarContract.EXTRA_EVENT_END_TIME, begins + 86_400_000).putExtra(CalendarContract.Events.AVAILABILITY, CalendarContract.Events.AVAILABILITY_FREE)
        }
        meeting?.place?.let { add.putExtra(CalendarContract.Events.EVENT_LOCATION, "$it, Escala") }
        context.startActivity(add)
    } catch (_: Exception) {
    }
}
