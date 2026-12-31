package com.projecteuthyna.escala.design

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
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
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.model.Day
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.status
import com.projecteuthyna.escala.model.written
import kotlinx.coroutines.launch

// The design system's forms for a page, as they are on a phone: the Band, its
// Pills, the Carousel of DateCards, the Page under them with its Opening and
// Sheet, and the foot.

/**
 * The cobalt across the top of an app: the app's name, the scrollwork, and
 * the pills for what can be opened at any time. What is given to `over` sits
 * across its bottom edge, half on the cobalt and half on the page below.
 */
@Composable
fun Band(title: String, pills: (@Composable RowScope.() -> Unit)? = null, over: (@Composable () -> Unit)? = null) {
    Column(Modifier.fillMaxWidth()) {
        Box(Modifier.fillMaxWidth().background(Palette.cobalt)) {
            Ornament(Palette.scrollworkPale, Modifier.align(Alignment.TopEnd).padding(top = 16.dp, end = 16.dp).width(160.dp))
            Column(Modifier.fillMaxWidth().padding(start = 16.dp, end = 16.dp, top = 20.dp, bottom = if (over != null) 72.dp else 20.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(title, Modifier.semantics { heading() }, color = Palette.marble050, style = Type.band)
                pills?.let { Row(horizontalArrangement = Arrangement.spacedBy(8.dp), content = it) }
            }
        }
        // Drawn 60 higher than where it is laid out, so it lies across the band's edge.
        over?.let { Box(Modifier.layout { measurable, constraints ->
            val placed = measurable.measure(constraints)
            val up = 60.dp.roundToPx()
            layout(placed.width, (placed.height - up).coerceAtLeast(0)) { placed.place(0, -up) }
        }) { it() } }
    }
}

/**
 * What can be opened in an app at any time: a small round-ended button on the
 * Band. The one that is open is outlined there, as a date card is.
 */
@Composable
fun BandPill(glyph: String, words: String, current: Boolean, open: () -> Unit) {
    Row(
        Modifier.heightIn(min = 44.dp).clip(CircleShape).background(Palette.cobaltRecessed)
            .border(if (current) 2.dp else 1.dp, if (current) Palette.marble050 else Palette.cobaltBorder, CircleShape)
            .clickable(role = Role.Tab, onClick = open).semantics { selected = current }.padding(start = 12.dp, end = 16.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Glyph(glyph, 18.dp, if (current) Palette.marble050 else Palette.cobalt200)
        Text(words, color = Palette.marble050, style = Type.sans(16), maxLines = 1)
    }
}

/**
 * A short row of cards that runs off its edge, the next one peeking in. It
 * starts where the card that is open can be seen.
 */
@Composable
fun <T> Carousel(items: List<T>, key: (T) -> String, current: String?, card: @Composable (T) -> Unit) {
    val row = rememberLazyListState(items.indexOfFirst { key(it) == current }.coerceAtLeast(0))
    LaunchedEffect(current, items.size) {
        val at = items.indexOfFirst { key(it) == current }
        if (at >= 0) row.animateScrollToItem(at)
    }
    // The room above and below the cards is for their shadows.
    LazyRow(state = row, contentPadding = PaddingValues(start = 16.dp, end = 16.dp, top = 4.dp, bottom = 20.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        items(items, key = key) { Box(Modifier.width(248.dp)) { card(it) } }
    }
}

/**
 * Something with a date, on a raised card: the day as a tear-off calendar
 * shows it, what it is, and one line about it. The one that is open is edged
 * in cobalt.
 */
@Composable
fun DateCard(day: String, title: String, line: String, current: Boolean = false, open: () -> Unit) {
    val shape = RoundedCornerShape(14.dp)
    Row(
        Modifier.fillMaxWidth().lifted(shape, current).clip(shape).background(Palette.surfaceRaised)
            .then(if (current) Modifier.border(2.dp, Palette.accent, shape) else Modifier)
            .clickable(role = Role.Button, onClick = open)
            .clearAndSetSemantics { contentDescription = "${Day.long(day)}, $title, $line"; selected = current }
            .heightIn(min = 96.dp).padding(horizontal = 16.dp, vertical = 12.dp),
        horizontalArrangement = Arrangement.spacedBy(16.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.width(52.dp), horizontalAlignment = Alignment.CenterHorizontally) {
            Text(Day.month(day), color = Palette.textMuted, style = Type.sans(12, FontWeight.Medium))
            Text("${Day.number(day)}", color = Palette.cobalt, style = Type.serif(28, height = 1.1f))
        }
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(3.dp)) {
            Text(title, color = Palette.textStrong, style = Type.serif(20, medium = true, height = 1.2f))
            Text(line, color = Palette.textMuted, style = Type.meta)
        }
    }
}

/** The light page under a Band: how it opens, the one thing beside that, and the rest, in that order. */
@Composable
fun PageUnder(content: @Composable ColumnScope.() -> Unit) {
    Column(Modifier.fillMaxWidth().padding(start = 16.dp, end = 16.dp, top = 32.dp, bottom = 48.dp), verticalArrangement = Arrangement.spacedBy(32.dp), content = content)
}

/**
 * How a page begins: when it is, what happens in one plain sentence, a line
 * or two about it, and what the reader can do now.
 */
@Composable
fun Opening(title: String, whenSaid: String? = null, say: String? = null, actions: (@Composable () -> Unit)? = null) {
    Column(Modifier.fillMaxWidth()) {
        if (!whenSaid.isNullOrEmpty()) Text(whenSaid, Modifier.padding(bottom = 8.dp), color = Palette.textLink, style = Type.rowStrong)
        Text(title, Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.opening)
        say?.let { Text(it, Modifier.padding(top = 12.dp), color = Palette.textBody, style = Type.lead) }
        actions?.let { Box(Modifier.padding(top = 20.dp)) { it() } }
    }
}

/** One thing, lifted off the page. */
@Composable
fun Sheet(title: String? = null, modifier: Modifier = Modifier, content: @Composable ColumnScope.() -> Unit) {
    val shape = RoundedCornerShape(14.dp)
    Column(modifier.fillMaxWidth().lifted(shape).clip(shape).background(Palette.surfaceRaised).padding(20.dp)) {
        title?.let { Text(it, Modifier.padding(bottom = 12.dp).semantics { heading() }, color = Palette.textStrong, style = Type.part) }
        content()
    }
}

/** The name of a part of a page. */
@Composable
fun PartTitle(text: String, modifier: Modifier = Modifier) {
    Text(text, modifier.fillMaxWidth().semantics { heading() }, color = Palette.textStrong, style = Type.part)
}

/**
 * Where a note is written: a sheet's own box, with a round mark to send it. A
 * note that didn't go in stays in the box. With no `page` the note is the home page's.
 */
@Composable
fun NoteBox(page: String? = null) {
    var note by rememberSaveable { mutableStateOf("") }
    var sent by remember { mutableStateOf(false) }
    var problem by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val ready = written(note) != null && !busy
    val shape = RoundedCornerShape(10.dp)
    Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Column(Modifier.fillMaxWidth().clip(shape).background(Palette.surfaceRaised).border(1.dp, Palette.borderDefault, shape).padding(start = 16.dp, end = 8.dp, top = 14.dp, bottom = 8.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
            BasicTextField(
                note, { note = it.take(4000); if (it.isNotEmpty()) { sent = false; problem = "" } },
                Modifier.fillMaxWidth().padding(end = 8.dp).semantics { contentDescription = "Your note" }, minLines = 3, maxLines = 12,
                textStyle = Type.serif(18, height = 1.4f).copy(color = Palette.textBody), cursorBrush = SolidColor(Palette.accent),
                keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Sentences),
                decorationBox = { field -> Box { if (note.isEmpty()) Text("Write a note.", color = Palette.textFaint, style = Type.serifItalic(18)); field() } },
            )
            Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.Bottom) {
                Text(
                    if (sent) "Your note is in." else "We don’t keep your name with your note. To stay anonymous, leave out your name and unit.",
                    Modifier.weight(1f), color = if (sent) Palette.secondaryStrong else Palette.textFaint, style = if (sent) Type.sans(14, FontWeight.Medium) else Type.small,
                )
                Box(
                    Modifier.size(40.dp).clip(CircleShape).background(if (ready) Palette.accent else Palette.surfaceRecessed).clickable(enabled = ready, onClickLabel = "Send", role = Role.Button) {
                        busy = true
                        scope.launch {
                            try {
                                Model.service.post("/api/notes", "note" to note, "page" to page)
                                note = ""
                                sent = true
                            } catch (stopped: kotlinx.coroutines.CancellationException) {
                                throw stopped
                            } catch (error: Exception) {
                                problem = if (error.status == 429) "The box has had a lot from here today. Try again tomorrow." else "Your note didn’t go through. Try again in a moment."
                            } finally {
                                busy = false
                            }
                        }
                    }.semantics { contentDescription = "Send" },
                    contentAlignment = Alignment.Center,
                ) { Glyph("arrow-up", 18.dp, if (ready) Palette.onAccent else Palette.textFaint) }
            }
        }
        if (problem.isNotEmpty()) Problem(problem)
    }
}

/** Asking what people would like to see: the mark and the words, the same everywhere. */
@Composable
fun AskMark(words: String, style: androidx.compose.ui.text.TextStyle, color: androidx.compose.ui.graphics.Color, modifier: Modifier = Modifier) {
    Row(modifier, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        Glyph("lightbulb", 20.dp, Palette.accent, Modifier.offset(y = 3.dp))
        Text(words, color = color, style = style)
    }
}

/** The line at the end of a page that has something to read, which opens the box in place. */
@Composable
fun FeedbackLine(page: String) {
    var open by rememberSaveable { mutableStateOf(false) }
    Column(Modifier.fillMaxWidth().padding(start = 16.dp, end = 16.dp, bottom = 32.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        AskMark("What else would you like to see here?", Type.rowStrong, Palette.textLink, Modifier.heightIn(min = 44.dp).clickable(role = Role.Button) { open = !open }.padding(vertical = 10.dp))
        AnimatedVisibility(open) { Sheet { NoteBox(page) } }
    }
}

/** The foot of a page, which leads to the pages about the site itself. They open on the web. */
@Composable
fun Foot() {
    val context = LocalContext.current
    Column(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 24.dp), verticalArrangement = Arrangement.spacedBy(4.dp), horizontalAlignment = Alignment.CenterHorizontally) {
        Row(horizontalArrangement = Arrangement.spacedBy(20.dp)) {
            listOf("About" to "/about", "Terms" to "/terms", "Privacy" to "/privacy", "Accessibility" to "/accessibility").forEach { (name, path) ->
                Text(name, Modifier.heightIn(min = 44.dp).clickable(role = Role.Button) { follow(context, path) }.padding(vertical = 12.dp), color = Palette.textMuted, style = Type.small)
            }
        }
        Text("1920 Fourth Avenue · Seattle", color = Palette.textMuted, style = Type.small, textAlign = TextAlign.Center)
    }
}
