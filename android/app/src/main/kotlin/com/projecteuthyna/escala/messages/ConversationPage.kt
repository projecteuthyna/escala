package com.projecteuthyna.escala.messages

import android.content.ClipData
import android.content.ClipboardManager
import android.util.Patterns
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.gestures.scrollBy
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.runtime.withFrameNanos
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.onLongClick
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.LinkAnnotation
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.TextLinkStyles
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.projecteuthyna.escala.design.Arriving
import com.projecteuthyna.escala.design.Ask
import com.projecteuthyna.escala.design.Avatar
import com.projecteuthyna.escala.design.Glyph
import com.projecteuthyna.escala.design.Ornament
import com.projecteuthyna.escala.design.PageBar
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.Palmettes
import com.projecteuthyna.escala.design.Pill
import com.projecteuthyna.escala.design.PillButton
import com.projecteuthyna.escala.design.Told
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.cobalt
import com.projecteuthyna.escala.design.follow
import com.projecteuthyna.escala.model.Conversation
import com.projecteuthyna.escala.model.Laid
import com.projecteuthyna.escala.model.Listed
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.Said
import com.projecteuthyna.escala.model.Talk
import com.projecteuthyna.escala.model.Unsent
import com.projecteuthyna.escala.model.firstName
import com.projecteuthyna.escala.model.peopleCount
import com.projecteuthyna.escala.model.written
import kotlinx.coroutines.flow.drop
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch

/** A conversation: what has been said in it, and where to write. */
@Composable
fun ConversationPage(id: String) {
    val talk = remember(id) { Model.talk(id) }
    val scope = rememberCoroutineScope()
    var deleting by remember { mutableStateOf<Said?>(null) }
    var reporting by remember { mutableStateOf<Said?>(null) }
    var problem by remember { mutableStateOf("") }
    var told by remember { mutableStateOf(false) }
    var heard by remember { mutableStateOf<String?>(null) }

    DisposableEffect(id) {
        Model.opened(id)
        onDispose { Model.closed(id) }
    }
    LaunchedEffect(id) { talk.open() }
    LaunchedEffect(id) { snapshotFlow { talk.heard }.drop(1).collect { heard = it } }

    Column(Modifier.fillMaxSize().background(Palette.surfaceFlat)) {
        val now = talk.now
        val listed = Model.listing?.conversations?.firstOrNull { it.id == id }
        val title = now?.title ?: listed?.title
        val head: (@Composable () -> Unit)? = if (title == null) null else { { Head(id, title, now, listed) } }
        PageBar(ground = Palette.cobalt, middle = head)
        // What someone else has just said, for a screen reader to say.
        heard?.let { Box(Modifier.size(1.dp).clearAndSetSemantics { liveRegion = LiveRegionMode.Polite; contentDescription = it }) }
        when {
            now != null -> Thread(talk, now, { deleting = it }, { reporting = it }, { problem = it })
            talk.gone -> Box(Modifier.weight(1f).fillMaxWidth().padding(24.dp), contentAlignment = Alignment.Center) {
                Text("This conversation isn’t here anymore.", color = Palette.textBody, style = Type.reading, textAlign = TextAlign.Center)
            }
            else -> Arriving(talk.failed, "The conversation") { scope.launch { talk.open() } }
        }
    }

    deleting?.let { said ->
        Ask(
            "Delete this message?", "It’s deleted for everyone in the conversation. Someone may already have read it.",
            yes = "Delete it", no = "Keep it", danger = true, onNo = { deleting = null },
        ) { scope.launch { if (!talk.delete(said)) problem = "The message wasn’t deleted. Try again in a moment." } }
    }
    reporting?.let { said ->
        Ask(
            "Report this message?", "The people who run Inside Escala will see this message and who reported it. ${firstName(said.byName)} isn’t told.",
            yes = "Report it", danger = true, onNo = { reporting = null },
        ) { scope.launch { if (talk.report(said)) told = true else problem = "The message wasn’t reported. Try again in a moment." } }
    }
    if (problem.isNotEmpty()) Told(problem) { problem = "" }
    if (told) Told("Reported. Inside Escala will look at it.") { told = false }
}

/** Who the conversation is with, in its bar. It leads to their page, or the room's. */
@Composable
private fun Head(id: String, title: String, now: Conversation?, listed: Listed?) {
    val isRoom = now?.isRoom ?: listed?.isRoom ?: true
    Row(
        Modifier.fillMaxWidth().heightIn(min = 44.dp).clip(RoundedCornerShape(10.dp)).clickable(enabled = now?.away != true, onClickLabel = "Open details", role = Role.Button) {
            if (isRoom) Model.go(Route.Room(id)) else now?.with?.let { Model.go(Route.Neighbor(it.id)) }
        },
        horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Avatar(now?.face ?: listed?.face ?: id, title, isRoom, 36.dp)
        Column(Modifier.weight(1f)) {
            Row(horizontalArrangement = Arrangement.spacedBy(5.dp), verticalAlignment = Alignment.CenterVertically) {
                Text(
                    if (isRoom) title.uppercase() else title, Modifier.weight(1f, fill = false).semantics { heading(); contentDescription = title }, color = Palette.marble050,
                    style = if (isRoom) Type.marquee(18).copy(letterSpacing = 1.sp) else Type.serif(19, medium = true), maxLines = 1, overflow = TextOverflow.Ellipsis,
                )
                if (now?.muted ?: listed?.muted ?: false) Muted(13.dp, Palette.marble050)
            }
            if (isRoom) Text(peopleCount(now?.people?.size ?: listed?.people ?: 0), color = Palette.cobalt200, style = Type.sans(13, height = 1.2f), maxLines = 1)
        }
    }
}

/** What has been said, the newest at the foot, over where the next is written. */
@Composable
private fun androidx.compose.foundation.layout.ColumnScope.Thread(talk: Talk, now: Conversation, delete: (Said) -> Unit, report: (Said) -> Unit, trouble: (String) -> Unit) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    val laid = remember(now.messages, talk.newAfter) { Laid.out(now.messages, talk.newAfter) }
    val top = now.more || now.isRoom
    val empty = laid.isEmpty() && talk.unsent.isEmpty()
    // How many rows come before what was said.
    val lead = (if (top) 1 else 0) + (if (empty) 1 else 0)
    // It opens at the end.
    val list = rememberLazyListState(lead + laid.size + talk.unsent.size)
    var bringing by remember { mutableStateOf(false) }
    var tall by remember { mutableIntStateOf(0) }
    // The mark of what is new that has been brought into view.
    val settled = remember { arrayOfNulls<Int>(1) }
    val slack = with(LocalDensity.current) { 140.dp.roundToPx() }

    // Opens at what is new, or at the end.
    LaunchedEffect(talk.newAfter) {
        val mark = talk.newAfter ?: return@LaunchedEffect
        settled[0] = mark
        val at = laid.indexOfFirst { it is Laid.New }
        if (at < 0) return@LaunchedEffect
        val high = snapshotFlow { list.layoutInfo.viewportSize.height }.first { it > 0 }
        list.scrollToItem(lead + at, -(high * 0.12f).toInt())
    }
    // Once what was just added has been laid out.
    LaunchedEffect(Unit) { snapshotFlow { talk.toEnd }.drop(1).collect { list.toEnd() } }
    // What is said while the end is in view is followed.
    LaunchedEffect(Unit) {
        snapshotFlow { talk.now?.messages?.lastOrNull()?.id }.drop(1).collect {
            val mark = talk.newAfter
            if ((mark == null || mark == settled[0]) && list.nearEnd(slack)) list.toEnd()
        }
    }

    fun bring() {
        val first = laid.firstOrNull { it is Laid.Group }?.key
        bringing = true
        scope.launch {
            talk.earlier()
            // What was at the top stays there, under what came in above it.
            val still = talk.now
            if (first != null && still != null) {
                val at = Laid.out(still.messages, talk.newAfter).indexOfFirst { it.key == first }
                if (at >= 0) list.requestScrollToItem((if (still.more || still.isRoom) 1 else 0) + at)
            }
            bringing = false
        }
    }

    fun menu(said: Said): List<Act> = buildList {
        add(Act("Copy") { context.getSystemService(ClipboardManager::class.java)?.setPrimaryClip(ClipData.newPlainText("", said.text)) })
        if (said.mine) add(Act("Delete", danger = true) { delete(said) }) else {
            if (now.isRoom) add(Act("Message ${firstName(said.byName)}") { Model.scope.launch { if (!Model.write(said.by)) trouble("That didn’t work. Try again in a moment.") } })
            add(Act("Report to Inside Escala", danger = true) { report(said) })
        }
    }

    LazyColumn(
        // When the keyboard comes up, what was at the foot stays in view over it.
        Modifier.weight(1f).fillMaxWidth().onSizeChanged {
            val less = tall - it.height
            tall = it.height
            if (less > 0) scope.launch { list.scrollBy(less.toFloat()) }
        },
        state = list, contentPadding = PaddingValues(start = 14.dp, end = 14.dp, bottom = 7.dp), verticalArrangement = Arrangement.Bottom,
    ) {
        if (top) item(key = "top") {
            Box(Modifier.fillMaxWidth().padding(top = 14.dp), contentAlignment = Alignment.Center) {
                if (now.more) PillButton("Earlier messages", Pill.Outlined, small = true, enabled = !bringing) { bring() } else Start(now)
            }
        }
        if (empty) item(key = "empty") {
            Text(
                if (now.isRoom) "Nothing has been said here yet." else "This is the start of your conversation with ${now.title}.",
                Modifier.fillMaxWidth().padding(top = 54.dp), color = Palette.textMuted, style = Type.sans(15), textAlign = TextAlign.Center,
            )
        }
        items(laid, key = { it.key }, contentType = { it::class }) { item ->
            Box(Modifier.fillMaxWidth().padding(top = 14.dp)) {
                when (item) {
                    is Laid.DayMark -> Text(
                        item.label.uppercase(), Modifier.fillMaxWidth().padding(top = 8.dp).semantics { heading(); contentDescription = item.label },
                        color = Palette.textMuted, style = Type.label.copy(letterSpacing = 1.4.sp), textAlign = TextAlign.Center,
                    )
                    is Laid.Joined -> Text(item.text, Modifier.fillMaxWidth(), color = Palette.textMuted, style = Type.meta, textAlign = TextAlign.Center)
                    Laid.New -> NewMark()
                    is Laid.Group -> Group(item.said, now.isRoom, ::menu)
                }
            }
        }
        items(talk.unsent, key = { "unsent ${it.id}" }) { one ->
            Box(Modifier.fillMaxWidth().padding(top = 14.dp)) {
                UnsentBubble(one, { talk.again(one) }) { talk.unsent = talk.unsent.filter { it.id != one.id } }
            }
        }
        item(key = "end") { Spacer(Modifier.height(1.dp)) }
    }
    if (now.away) {
        Text(
            "${now.title} isn’t in Messages right now, so you can’t write to them.", Modifier.fillMaxWidth().background(Palette.surfaceFlat).padding(14.dp),
            color = Palette.textMuted, style = Type.sans(15), textAlign = TextAlign.Center,
        )
    } else Writer(now.title, talk.draft, { talk.draft = it }) { talk.send() }
}

/** Brings the end into view, once what was just added has been laid out. */
private suspend fun LazyListState.toEnd() {
    withFrameNanos { }
    val rows = layoutInfo.totalItemsCount
    if (rows > 0) animateScrollToItem(rows - 1)
}

/** Whether the end is in view, or within `slack` of it. */
private fun LazyListState.nearEnd(slack: Int): Boolean {
    val info = layoutInfo
    val shown = info.visibleItemsInfo.lastOrNull() ?: return true
    if (shown.index >= info.totalItemsCount - 1) return true
    return shown.index == info.totalItemsCount - 2 && shown.offset + shown.size - info.viewportEndOffset < slack
}

/** How a room begins: its name, what it is for, and who can come in. */
@Composable
private fun Start(now: Conversation) {
    Column(Modifier.fillMaxWidth().padding(vertical = 16.dp), verticalArrangement = Arrangement.spacedBy(6.dp), horizontalAlignment = Alignment.CenterHorizontally) {
        Ornament(Palette.accent.copy(alpha = 0.7f), Modifier.width(150.dp))
        Text(now.name, color = Palette.textStrong, style = Type.title1, textAlign = TextAlign.Center)
        if (now.purpose.isNotEmpty()) Text(now.purpose, color = Palette.textBody, style = Type.reading, textAlign = TextAlign.Center)
        Text("${peopleCount(now.people.size)} · ${if (now.open) "Open to any resident" else "By invitation"}", color = Palette.textMuted, style = Type.small, textAlign = TextAlign.Center)
    }
}

/** Where what is new begins. */
@Composable
private fun NewMark() {
    Column(
        Modifier.fillMaxWidth().clearAndSetSemantics { heading(); contentDescription = "New" },
        verticalArrangement = Arrangement.spacedBy(5.dp), horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Row(horizontalArrangement = Arrangement.spacedBy(4.dp), verticalAlignment = Alignment.CenterVertically) {
            Box(Modifier.weight(1f).height(1.dp).background(Palette.cobalt200))
            Palmettes(57.dp, Palette.textLink)
            Box(Modifier.weight(1f).height(1.dp).background(Palette.cobalt200))
        }
        Text("NEW", color = Palette.textLink, style = Type.label.copy(letterSpacing = 1.4.sp))
    }
}

/** What one person said in a run, under their name in a room. */
@Composable
private fun Group(said: List<Said>, isRoom: Boolean, menu: (Said) -> List<Act>) {
    val first = said[0]
    val mine = first.mine
    val haptic = LocalHapticFeedback.current
    Row(
        Modifier.fillMaxWidth().padding(start = if (mine) 64.dp else 0.dp, end = if (mine) 0.dp else 48.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp, if (mine) Alignment.End else Alignment.Start), verticalAlignment = Alignment.Bottom,
    ) {
        if (!mine && isRoom) Avatar(first.by, first.byName, size = 30.dp, modifier = Modifier.padding(bottom = 22.dp))
        Column(Modifier.weight(1f, fill = false), verticalArrangement = Arrangement.spacedBy(2.dp), horizontalAlignment = if (mine) Alignment.End else Alignment.Start) {
            if (!mine && isRoom) Text(first.byName, Modifier.padding(start = 13.dp).clearAndSetSemantics {}, color = Palette.textBody, style = Type.serif(16, medium = true))
            said.forEach { one ->
                var open by remember(one.id) { mutableStateOf(false) }
                Box {
                    // Inside a run the corners toward the speaker tighten.
                    Bubble(
                        one.text, mine, follows = one.id != first.id, leads = one.id != said.last().id,
                        modifier = Modifier.pointerInput(one.id) {
                            detectTapGestures(onLongPress = { haptic.performHapticFeedback(HapticFeedbackType.LongPress); open = true })
                        }.clearAndSetSemantics {
                            contentDescription = "${if (mine) "You" else one.byName}: ${one.text}"
                            stateDescription = Laid.hour(one.at)
                            onLongClick("Options") { open = true; true }
                        },
                    )
                    Acts(open, { open = false }, if (open) menu(one) else emptyList())
                }
            }
            Text(Laid.hour(said.last().at), Modifier.padding(start = 13.dp, end = 13.dp, top = 2.dp).clearAndSetSemantics {}, color = Palette.textFaint, style = Type.sans(12))
        }
    }
}

/** Something to do, as a line in a list of them. */
class Act(val words: String, val danger: Boolean = false, val act: () -> Unit)

/** A short list of things to do, which opens over what it is about. */
@Composable
fun Acts(open: Boolean, close: () -> Unit, acts: List<Act>) {
    DropdownMenu(open, close, containerColor = Palette.surfaceRaised, shape = RoundedCornerShape(14.dp)) {
        acts.forEach { one ->
            DropdownMenuItem(
                text = { Text(one.words, color = if (one.danger) Palette.criticalStrong else Palette.textStrong, style = Type.row) },
                onClick = { close(); one.act() },
            )
        }
    }
}

/** What was said, with any address in it to press. */
private fun words(text: String, ink: Color, press: (String) -> Unit): AnnotatedString = buildAnnotatedString {
    append(text)
    val look = TextLinkStyles(SpanStyle(color = ink, textDecoration = TextDecoration.Underline))
    val taken = mutableListOf<IntRange>()
    fun mark(pattern: java.util.regex.Pattern, address: (String) -> String) {
        val found = pattern.matcher(text)
        while (found.find()) {
            val range = found.start() until found.end()
            if (taken.any { it.first <= range.last && range.first <= it.last }) continue
            taken += range
            val to = address(found.group())
            addLink(LinkAnnotation.Url(to, look) { press(to) }, found.start(), found.end())
        }
    }
    mark(Patterns.EMAIL_ADDRESS) { "mailto:$it" }
    mark(Patterns.WEB_URL) { if (it.contains("://")) it else "https://$it" }
}

@Composable
private fun Bubble(text: String, mine: Boolean, modifier: Modifier = Modifier, follows: Boolean = false, leads: Boolean = false) {
    val context = LocalContext.current
    val top = if (follows) 6.dp else 18.dp
    val bottom = if (leads) 6.dp else 18.dp
    val shape = if (mine) RoundedCornerShape(18.dp, top, bottom, 18.dp) else RoundedCornerShape(top, 18.dp, 18.dp, bottom)
    val said = remember(text, mine) { words(text, if (mine) Palette.marble050 else Palette.textLink) { follow(context, it) } }
    Text(
        said,
        modifier.clip(shape).background(if (mine) Palette.cobalt else Palette.surfaceRaised)
            .then(if (mine) Modifier else Modifier.border(1.dp, Palette.borderDefault, shape)).padding(horizontal = 14.dp, vertical = 9.dp),
        color = if (mine) Palette.marble050 else Palette.textStrong, style = Type.sans(17),
    )
}

/** Something written that hasn't gone yet, or didn't. */
@Composable
private fun UnsentBubble(one: Unsent, again: () -> Unit, discard: () -> Unit) {
    Column(Modifier.fillMaxWidth().padding(start = 64.dp), verticalArrangement = Arrangement.spacedBy(4.dp), horizontalAlignment = Alignment.End) {
        Bubble(one.text, true, Modifier.alpha(0.6f))
        if (one.failed) {
            Row(Modifier.padding(horizontal = 13.dp), horizontalArrangement = Arrangement.spacedBy(14.dp), verticalAlignment = Alignment.CenterVertically) {
                val style = Type.sans(14, FontWeight.Medium)
                Text("Didn’t send", color = Palette.criticalStrong, style = style)
                Text("Try again", Modifier.heightIn(min = 44.dp).clickable(role = Role.Button, onClick = again).padding(vertical = 12.dp), color = Palette.textLink, style = style)
                Text("Discard", Modifier.heightIn(min = 44.dp).clickable(role = Role.Button, onClick = discard).padding(vertical = 12.dp), color = Palette.textLink, style = style)
            }
        } else {
            Text("Sending…", Modifier.padding(horizontal = 13.dp), color = Palette.textMuted, style = Type.sans(12))
        }
    }
}

/** Where a message is written. */
@Composable
private fun Writer(to: String, text: String, onText: (String) -> Unit, send: () -> Unit) {
    val ready = written(text) != null
    val shape = RoundedCornerShape(23.dp)
    Row(Modifier.fillMaxWidth().background(Palette.surfaceFlat).padding(horizontal = 12.dp, vertical = 8.dp), horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.Bottom) {
        BasicTextField(
            text, { onText(it.take(4000)) }, Modifier.weight(1f).semantics { contentDescription = "Message $to" }, maxLines = 6,
            textStyle = Type.sans(17).copy(color = Palette.textStrong), cursorBrush = SolidColor(Palette.accent),
            keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Sentences),
            decorationBox = { field ->
                Box(
                    Modifier.fillMaxWidth().heightIn(min = 46.dp).clip(shape).background(Palette.surfaceRaised).border(1.dp, Palette.borderDefault, shape).padding(horizontal = 18.dp, vertical = 11.dp),
                    contentAlignment = Alignment.CenterStart,
                ) {
                    if (text.isEmpty()) Text("Message $to", color = Palette.textMuted, style = Type.serifItalic(18), maxLines = 1, overflow = TextOverflow.Ellipsis)
                    field()
                }
            },
        )
        Box(
            Modifier.size(46.dp).clip(CircleShape).background(if (ready) Palette.accent else Palette.surfaceRecessed).clickable(enabled = ready, role = Role.Button, onClick = send)
                .clearAndSetSemantics { contentDescription = "Send" },
            contentAlignment = Alignment.Center,
        ) { Glyph("arrow-up", 20.dp, if (ready) Palette.marble050 else Palette.textFaint) }
    }
}
