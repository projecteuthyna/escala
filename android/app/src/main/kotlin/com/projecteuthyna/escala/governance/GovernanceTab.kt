package com.projecteuthyna.escala.governance

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.MutableState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.Saver
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.design.Arriving
import com.projecteuthyna.escala.design.Band
import com.projecteuthyna.escala.design.BandPill
import com.projecteuthyna.escala.design.Carousel
import com.projecteuthyna.escala.design.DateCard
import com.projecteuthyna.escala.design.FeedbackLine
import com.projecteuthyna.escala.design.Foot
import com.projecteuthyna.escala.design.Front
import com.projecteuthyna.escala.design.Glyph
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.Rule
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.follow
import com.projecteuthyna.escala.model.Held
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Overview
import com.projecteuthyna.escala.model.Service
import com.projecteuthyna.escala.model.Showing
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch
import kotlinx.serialization.serializer

/** Something small read from the service, kept while its page is behind another so the page comes back as it was left. */
@Composable
internal inline fun <reified T : Any> rememberKept(): MutableState<T?> = rememberSaveable(
    stateSaver = Saver<T?, String>({ it?.let { kept -> Service.json.encodeToString(serializer<T>(), kept) } }, { Service.json.decodeFromString(serializer<T>(), it) }),
) { mutableStateOf<T?>(null) }

/**
 * Governance: its band, with how it works, the archive and the row of dates, and under it whatever is open.
 * It opens on the next date there is.
 */
@Composable
fun GovernanceTab() {
    var held by rememberKept<List<Held>>()
    var failed by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    suspend fun arrive() {
        try {
            held = Model.service.get<List<Held>>("/api/governance/meetings")
            failed = false
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (error: Exception) {
            failed = held == null
            Model.heard(error)
        }
    }
    LaunchedEffect(Unit) { arrive() }

    Front(refresh = { arrive() }) {
        val list = held
        if (list == null) {
            Band("Governance")
            Arriving(failed, "Governance") { scope.launch { arrive() } }
            return@Front
        }
        val showing = Model.governing
        // The date that is open, where one is: the one that was picked, or the next there is. With no dates at all, how it works is.
        val open = if (showing is Showing.Date) showing.day?.let { day -> list.firstOrNull { it.date == day } } ?: Held.next(list) else null
        val row = Held.row(list, open?.date)
        Band(
            "Governance",
            pills = {
                BandPill("book-open", "How it works", current = open == null && showing != Showing.Archive) { Model.governing = Showing.How }
                BandPill("search", "Archive", current = showing == Showing.Archive) { Model.governing = Showing.Archive }
            },
            over = if (row.isEmpty()) null else {
                {
                    Carousel(row, key = { it.date }, current = open?.date ?: row.first().date) { each ->
                        DateCard(each.date, each.name, each.says(), current = each.date == open?.date) { Model.governing = Showing.Date(each.date) }
                    }
                }
            },
        )
        when {
            open != null -> key(open.date) { MeetingPage(open, list) }
            showing == Showing.Archive -> ArchivePage()
            else -> HowItWorksPage()
        }
        FeedbackLine(open?.let { "/governance/meetings/${it.date}" } ?: if (showing == Showing.Archive) "/governance/archive" else "/governance/how-it-works")
        Foot()
    }
}

/** How it works: the section's overview, whose words the service keeps. */
@Composable
internal fun HowItWorksPage() {
    var overview by rememberKept<Overview>()
    var failed by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    suspend fun arrive() {
        try {
            overview = Model.service.get<Overview>("/api/governance/how-it-works")
            failed = false
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (_: Exception) {
            failed = overview == null
        }
    }
    LaunchedEffect(Unit) { arrive() }

    Column(Modifier.fillMaxWidth().padding(start = 16.dp, end = 16.dp, bottom = 16.dp)) {
        val shown = overview
        if (shown == null) {
            Arriving(failed, "This page") { scope.launch { arrive() } }
            return@Column
        }
        Column(Modifier.fillMaxWidth().padding(top = 48.dp, bottom = 40.dp), verticalArrangement = Arrangement.spacedBy(16.dp), horizontalAlignment = Alignment.CenterHorizontally) {
            Text(shown.title, Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.serif(36, height = 1.15f), textAlign = TextAlign.Center)
            Text(shown.lead, color = Palette.textBody, style = Type.lead, textAlign = TextAlign.Center)
        }
        shown.sections.forEach { section ->
            Rule()
            Column(Modifier.fillMaxWidth().padding(vertical = 32.dp), verticalArrangement = Arrangement.spacedBy(24.dp)) {
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    Text(section.title, Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.part)
                    section.note?.let { Text(it, color = Palette.textMuted, style = Type.serifItalic(15)) }
                    GoLink(section.href, section.link)
                }
                section.briefs.forEach { Brief(it) }
            }
        }
    }
}

/** Words that lead somewhere, with an arrow after them. */
@Composable
private fun GoLink(href: String?, words: String?) {
    if (href == null || words == null) return
    val context = LocalContext.current
    Row(
        Modifier.heightIn(min = 44.dp).clickable(role = Role.Button) { follow(context, href) },
        horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(words, color = Palette.textLink, style = Type.rowStrong)
        Glyph("arrow-right", 16.dp, Palette.textLink)
    }
}

/** A brief lies flat: a small label, the name, a short blurb, a link. */
@Composable
private fun Brief(brief: Overview.Brief) {
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        brief.label?.let { Text(it, color = Palette.textFaint, style = Type.small) }
        Text(brief.title, color = Palette.textStrong, style = Type.serif(20, medium = true))
        Text(brief.about, Modifier.padding(top = 4.dp), color = Palette.textBody, style = Type.serif(17, height = 1.4f))
        GoLink(brief.href, brief.link)
    }
}
