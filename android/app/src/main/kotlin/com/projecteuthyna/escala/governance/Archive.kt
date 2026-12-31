package com.projecteuthyna.escala.governance

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.CircleShape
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
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.design.Arriving
import com.projecteuthyna.escala.design.BlockedNote
import com.projecteuthyna.escala.design.Card
import com.projecteuthyna.escala.design.CardRow
import com.projecteuthyna.escala.design.Opened
import com.projecteuthyna.escala.design.Opening
import com.projecteuthyna.escala.design.PageUnder
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.PaperSheet
import com.projecteuthyna.escala.design.Papers
import com.projecteuthyna.escala.design.Quiet
import com.projecteuthyna.escala.design.SearchBox
import com.projecteuthyna.escala.design.SectionLabel
import com.projecteuthyna.escala.design.Spinner
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.cobalt
import com.projecteuthyna.escala.design.follow
import com.projecteuthyna.escala.model.Day
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Paper
import com.projecteuthyna.escala.model.Passage
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.Search
import com.projecteuthyna.escala.model.piece
import com.projecteuthyna.escala.model.written
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch

/** The governing documents, as rows to open. */
@Composable
internal fun Governing() {
    Card(
        { CardRow("The Declaration", "What owners own and share") { Model.go(Route.Document("declaration")) } },
        { CardRow("The Bylaws", "How the Board is chosen, and what it may do") { Model.go(Route.Document("bylaws")) } },
        { CardRow("The rules", "Daily life in the building") { Model.go(Route.Rules) } },
    )
}

/** The archive: the records to look back through, by what they say or by year. */
@Composable
internal fun ArchivePage() {
    var papers by remember { mutableStateOf<List<Paper>?>(null) }
    var failed by remember { mutableStateOf(false) }
    var year by rememberSaveable { mutableStateOf("") }
    var typed by rememberSaveable { mutableStateOf("") }
    var asked by rememberSaveable { mutableStateOf("") }
    val scope = rememberCoroutineScope()

    suspend fun arrive() {
        try {
            val now = Model.service.get<List<Paper>>("/api/governance/archive")
            papers = now
            failed = false
            if (year.isEmpty()) year = now.maxOfOrNull { it.date.take(4) }.orEmpty()
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (_: Exception) {
            failed = papers == null
        }
    }
    LaunchedEffect(Unit) { arrive() }

    PageUnder {
        Opening("Look back through the records.", say = "Agendas, minutes and meeting materials since 2011, and the documents Escala is governed by.")
        Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(16.dp)) {
            SearchBox("Ask a question, or name a project", typed, { typed = it; if (it.isEmpty()) asked = "" }) { asked = written(typed).orEmpty() }
            val kept = papers
            when {
                asked.isNotEmpty() -> Results(asked)
                kept != null -> Shown(kept, year) { year = it }
                else -> Arriving(failed, "The archive") { scope.launch { arrive() } }
            }
        }
    }
}

/** A meeting's documents together. */
private data class Together(val date: String, val kind: String, val papers: List<Paper>)

/** The records of one year, a meeting at a time, under the years to choose from, and the governing documents after them. */
@Composable
private fun Shown(papers: List<Paper>, year: String, choose: (String) -> Unit) {
    val years = remember(papers) { papers.map { it.date.take(4) }.distinct().sortedDescending() }
    val these = remember(papers, year) { papers.filter { it.date.startsWith(year) } }
    val meetings = remember(these) { these.groupBy { it.date to it.kind }.map { (at, all) -> Together(at.first, at.second, all) } }
    SectionLabel("By year", Modifier.padding(top = 4.dp))
    BoxWithConstraints(Modifier.fillMaxWidth()) {
        // As many across as fit at 74 wide or more, 8 apart.
        val across = ((maxWidth + 8.dp) / 82.dp).toInt().coerceAtLeast(1)
        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
            years.chunked(across).forEach { line ->
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    line.forEach { each ->
                        val current = each == year
                        Box(
                            Modifier.weight(1f).heightIn(min = 44.dp).clip(CircleShape).background(if (current) Palette.cobalt else Palette.surfaceRaised)
                                .then(if (current) Modifier else Modifier.border(1.dp, Palette.borderStrong, CircleShape))
                                .clickable(role = Role.Button) { choose(each) }.semantics { selected = current },
                            contentAlignment = Alignment.Center,
                        ) { Text(each, color = if (current) Palette.marble050 else Palette.textLink, style = Type.sans(16, FontWeight.Medium), maxLines = 1) }
                    }
                    repeat(across - line.size) { Spacer(Modifier.weight(1f)) }
                }
            }
        }
    }
    if (these.any { it.blocked == true }) BlockedNote()
    meetings.forEach { held ->
        Column(Modifier.fillMaxWidth().padding(top = 6.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text("${Day.short(held.date)} · ${Paper.meeting(held.kind)}", Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.name)
            Papers(held.papers)
        }
    }
    SectionLabel("The governing documents", Modifier.padding(top = 10.dp))
    Governing()
}

/** What a search of the archive and the governing documents finds. */
@Composable
internal fun Results(asked: String) {
    var answer by remember { mutableStateOf<Search?>(null) }
    var failed by remember { mutableStateOf(false) }
    var opened by remember { mutableStateOf<Opened?>(null) }
    val context = LocalContext.current

    LaunchedEffect(asked) {
        answer = null
        failed = false
        try {
            answer = Model.service.get<Search>("/api/governance/archive/search?q=${asked.take(300).piece}")
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (_: Exception) {
            failed = true
        }
    }

    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(20.dp)) {
        val found = answer
        when {
            found != null -> {
                Quiet(if (found.found.isEmpty()) "Nothing in the records matches that. Try other words." else if (found.words) "We could only look for your exact words just now." else "Closest matches first.")
                found.found.forEach { passage ->
                    Found(passage) {
                        if (passage.date != null) opened = Opened("/api/governance/archive/files/${passage.document.piece}", passage.title, passage.page)
                        else passage.href?.let { follow(context, it) }
                    }
                }
            }
            failed -> Quiet("The search didn’t work just now. Try again in a minute.")
            else -> Box(Modifier.fillMaxWidth().padding(top = 60.dp), contentAlignment = Alignment.Center) { Spinner() }
        }
    }
    PaperSheet(opened) { opened = null }
}

/** A passage that was found: what it is in, which opens it, where in that it is, and what it says. */
@Composable
private fun Found(found: Passage, open: () -> Unit) {
    val whence = if (found.date != null) listOfNotNull(Paper.meeting(found.kind), found.page?.let { "page $it" }).joinToString(" · ") else found.heading
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(5.dp)) {
        Box(Modifier.heightIn(min = 44.dp).clickable(role = Role.Button, onClick = open), contentAlignment = Alignment.CenterStart) {
            Text(found.date?.let { "${found.title}, ${Day.full(it)}" } ?: found.title, color = Palette.textLink, style = Type.name)
        }
        whence?.let { Text(it, color = Palette.textMuted, style = Type.small) }
        Text(found.body, color = Palette.textBody, style = Type.sans(16), maxLines = 8, overflow = TextOverflow.Ellipsis)
    }
}
