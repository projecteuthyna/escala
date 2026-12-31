package com.projecteuthyna.escala.news

import android.content.Context
import android.content.Intent
import android.net.Uri
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.wrapContentHeight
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
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.projecteuthyna.escala.design.Arriving
import com.projecteuthyna.escala.design.BarWord
import com.projecteuthyna.escala.design.Card
import com.projecteuthyna.escala.design.CardRow
import com.projecteuthyna.escala.design.DayMark
import com.projecteuthyna.escala.design.Opened
import com.projecteuthyna.escala.design.Ornament
import com.projecteuthyna.escala.design.Page
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.PaperSheet
import com.projecteuthyna.escala.design.Rule
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.Words
import com.projecteuthyna.escala.design.cobalt
import com.projecteuthyna.escala.design.follow
import com.projecteuthyna.escala.model.Contact
import com.projecteuthyna.escala.model.Dated
import com.projecteuthyna.escala.model.Day
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.OnDuty
import com.projecteuthyna.escala.model.Piece
import com.projecteuthyna.escala.model.Story
import com.projecteuthyna.escala.model.piece
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch
import java.time.LocalDate

/** A story, with whatever it has: a letter, things with dates, who is on duty, people to reach, and documents. */
@Composable
fun StoryView(slug: String) {
    var story by remember { mutableStateOf<Story?>(null) }
    var failed by remember { mutableStateOf(false) }
    var opened by remember { mutableStateOf<Opened?>(null) }
    val scope = rememberCoroutineScope()
    val context = LocalContext.current
    val address = Model.service.address("/news/${slug.piece}")

    suspend fun arrive() {
        try {
            story = Model.service.get("/api/news/${slug.piece}")
            failed = false
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (error: Exception) {
            failed = true
            Model.heard(error)
        }
    }
    LaunchedEffect(slug) { arrive() }

    Page(actions = {
        BarWord("Share") {
            val send = Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, address)
            context.startActivity(Intent.createChooser(send, null))
        }
    }) {
        val read = story
        if (read == null) Arriving(failed, "The story") { failed = false; scope.launch { arrive() } }
        else StoryPage(read, address) { at -> opened = Opened("/api/news/${slug.piece}/documents/$at", read.documents[at]) }
    }
    PaperSheet(opened) { opened = null }
}

/** Opens an address in the phone's browser, even one the app has a page for. */
private fun onWeb(context: Context, address: String) {
    try {
        context.startActivity(Intent.makeMainSelectorActivity(Intent.ACTION_MAIN, Intent.CATEGORY_APP_BROWSER).setData(Uri.parse(address)).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
    } catch (_: Exception) {
    }
}

@Composable
private fun StoryPage(story: Story, address: String, open: (Int) -> Unit) {
    val context = LocalContext.current
    val today = Day.today()
    val shown = story.pieces.filter { it.known }
    val letter = shown.firstOrNull { it.kind == "letter" }
    Column(Modifier.fillMaxWidth().padding(bottom = 24.dp)) {
        Column(Modifier.fillMaxWidth().padding(start = 16.dp, end = 16.dp, top = 16.dp, bottom = 24.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(
                listOfNotNull(if (story.day == today) "Today" else Day.within(story.day, today), "From management".takeIf { story.source == "management" }).joinToString(" · "),
                color = Palette.textMuted, style = Type.small,
            )
            Text(story.headline, Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.headline1)
            story.line?.let { Text(it, color = Palette.textBody, style = Type.reading) }
        }
        letter?.let { Letter(it) }
        Column(Modifier.fillMaxWidth().padding(16.dp), verticalArrangement = Arrangement.spacedBy(26.dp)) {
            shown.filter { it.kind != "letter" }.forEach { PieceView(it, today) }
            if (shown.size < story.pieces.size) {
                Text(
                    "Some of this story is only on the web for now. Read it there.",
                    Modifier.heightIn(min = 44.dp).clickable(role = Role.Button) { onWeb(context, address) }.wrapContentHeight(),
                    color = Palette.textLink, style = Type.sans(16),
                )
            }
            if (story.documents.isNotEmpty()) {
                Card(rows = story.documents.mapIndexed { at, title -> { CardRow(title, "PDF") { open(at) } } })
            }
        }
    }
}

/** A letter, set as one: the building's name between its scrollwork, the words, and who signed it. */
@Composable
private fun Letter(letter: Piece) {
    Column(Modifier.fillMaxWidth().background(Palette.surfaceRaised)) {
        Rule()
        Column(Modifier.fillMaxWidth().padding(22.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
            Column(Modifier.fillMaxWidth().padding(vertical = 14.dp).clearAndSetSemantics {}, verticalArrangement = Arrangement.spacedBy(6.dp), horizontalAlignment = Alignment.CenterHorizontally) {
                Ornament(Palette.highlight, Modifier.width(156.dp))
                Text("ESCALA", color = Palette.textStrong, style = Type.marquee(24).copy(letterSpacing = 4.sp))
                Ornament(Palette.highlight, Modifier.width(156.dp), bottom = true)
            }
            letter.words.orEmpty().forEach { words ->
                if (letter.headings?.contains(words) == true) Text(words, Modifier.padding(top = 6.dp).semantics { heading() }, color = Palette.textStrong, style = Type.serif(21, medium = true))
                else Words(words)
            }
            letter.signed?.let { signed ->
                Column(verticalArrangement = Arrangement.spacedBy(2.dp)) { signed.forEach { Text(it, color = Palette.textStrong, style = Type.serifItalic(19)) } }
            }
        }
        Rule()
    }
}

@Composable
private fun PieceView(piece: Piece, today: String) {
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        piece.title?.let { Text(it, Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.title1) }
        when (piece.kind) {
            "dates" -> piece.dates?.let { Dates(it, today) }
            "schedule" -> piece.days?.takeIf { it.isNotEmpty() }?.let { Schedule(it.sortedBy { day -> day.on }, today) }
            else -> piece.words?.forEach { Words(it) }
        }
        piece.contacts?.let { Contacts(it) }
    }
}

/** People to reach, each with a number to call and an address to write to where they have them. */
@Composable
private fun Contacts(contacts: List<Contact>) {
    val context = LocalContext.current
    Card(rows = contacts.map { one ->
        {
            Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 11.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                Text(one.name, color = Palette.textStrong, style = Type.name)
                one.role?.let { Text(it, color = Palette.textMuted, style = Type.small) }
                one.phone?.let { phone ->
                    Reach(phone) {
                        try {
                            context.startActivity(Intent(Intent.ACTION_DIAL, Uri.parse("tel:" + phone.filter { it.isDigit() || it == '+' })))
                        } catch (_: Exception) {
                        }
                    }
                }
                one.email?.let { email -> Reach(email) { follow(context, "mailto:$email") } }
            }
        }
    })
}

/** A number or an address to press. */
@Composable
private fun Reach(words: String, open: () -> Unit) {
    Text(words, Modifier.heightIn(min = 44.dp).clickable(role = Role.Button, onClick = open).wrapContentHeight(), color = Palette.textLink, style = Type.sans(16))
}

/** Things with dates. Those with a day of their own stand beside its number, and those that run for a while go by name. */
@Composable
private fun Dates(dates: List<Dated>, today: String) {
    var earlier by rememberSaveable { mutableStateOf(false) }
    val (coming, over) = Dated.sorted(dates, today)
    val runs = dates.any { it.until != null }
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(14.dp)) {
        coming.forEach { one ->
            if (runs) Named(one, listOf(one.place, one.whenSaid(today)))
            else Row(horizontalArrangement = Arrangement.spacedBy(14.dp), verticalAlignment = Alignment.Top) {
                DayMark(one.on)
                Named(one, listOf(one.detail(today)), Modifier.weight(1f))
            }
        }
        if (over.isNotEmpty()) {
            if (coming.isNotEmpty() && !runs) {
                Text(
                    if (earlier) "Hide earlier" else "Earlier", Modifier.heightIn(min = 44.dp).clickable(role = Role.Button) { earlier = !earlier }.wrapContentHeight(),
                    color = Palette.textLink, style = Type.rowStrong,
                )
            }
            if (coming.isEmpty() || runs || earlier) {
                over.forEach { one -> Named(one, listOf(one.place.takeIf { runs }, one.whenSaid(today), one.detail(today).takeIf { !runs }), Modifier.alpha(0.7f)) }
            }
        }
    }
}

/** One of them by its name, which leads to its page where it has one, over what there is to say of it. */
@Composable
private fun Named(one: Dated, lines: List<String?>, modifier: Modifier = Modifier) {
    val context = LocalContext.current
    Column(modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(2.dp)) {
        val page = one.page
        if (page != null) Text(one.title, Modifier.heightIn(min = 44.dp).clickable(role = Role.Button) { follow(context, page) }.wrapContentHeight(), color = Palette.textLink, style = Type.name)
        else Text(one.title, color = Palette.textStrong, style = Type.name)
        lines.filterNotNull().filter { it.isNotEmpty() }.forEach { Text(it, color = Palette.textMuted, style = Type.sans(15)) }
    }
}

/** 'One', 'One and Two' or 'One, Two and Three'. */
private fun listed(names: List<String>) = if (names.size < 2) names.joinToString() else names.dropLast(1).joinToString(", ") + " and " + names.last()

/** Who is on, by day: a month to press, opened on today. */
@Composable
private fun Schedule(days: List<OnDuty>, today: String) {
    var picked by rememberSaveable { mutableStateOf<String?>(null) }
    val on = days.firstOrNull { it.on == picked } ?: days.firstOrNull { it.on >= today } ?: days.last()
    // Every day from the Sunday before the first one to the last one.
    val cells = remember(days) {
        val first = try { LocalDate.parse(days.first().on) } catch (_: Exception) { return@remember emptyList<String>() }
        generateSequence(first.minusDays((first.dayOfWeek.value % 7).toLong())) { it.plusDays(1) }.map { it.toString() }.takeWhile { it <= days.last().on }.toList()
    }
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Text("${if (on.on == today) "Today, " else ""}${Day.name(on.on)}, ${Day.long(on.on)}", color = Palette.textMuted, style = Type.small)
            Text(listed(on.names), color = Palette.textStrong, style = Type.serif(22, medium = true))
        }
        Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Row(Modifier.clearAndSetSemantics {}, horizontalArrangement = Arrangement.spacedBy(2.dp)) {
                listOf("S", "M", "T", "W", "T", "F", "S").forEach { Text(it, Modifier.weight(1f), color = Palette.textMuted, style = Type.meta, textAlign = TextAlign.Center) }
            }
            cells.chunked(7).forEach { week ->
                Row(horizontalArrangement = Arrangement.spacedBy(2.dp)) {
                    week.forEach { day ->
                        if (days.none { it.on == day }) Box(Modifier.weight(1f).heightIn(min = 44.dp))
                        else {
                            val open = day == on.on
                            Box(
                                Modifier.weight(1f).heightIn(min = 44.dp)
                                    .drawBehind { if (open) drawCircle(Palette.cobalt, minOf(size.width, size.height) / 2) }
                                    .clickable(role = Role.Button) { picked = day }
                                    .clearAndSetSemantics { contentDescription = "${Day.name(day)}, ${Day.long(day)}"; selected = open },
                                contentAlignment = Alignment.Center,
                            ) {
                                Text(
                                    "${Day.number(day)}", color = if (open) Palette.marble050 else if (day == today) Palette.textLink else Palette.textStrong,
                                    style = Type.sans(16, if (open || day == today) FontWeight.Medium else FontWeight.Normal),
                                )
                            }
                        }
                    }
                    repeat(7 - week.size) { Box(Modifier.weight(1f)) }
                }
            }
        }
    }
}
