package com.projecteuthyna.escala.design

import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInHorizontally
import androidx.compose.animation.slideOutHorizontally
import androidx.compose.animation.togetherWith
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.defaultMinSize
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.isImeVisible
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Text
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.model.Destination
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.Tab
import kotlinx.coroutines.launch

/**
 * The frame around the apps, as the site has it on a phone: a charcoal head
 * with the word mark and whoever is here, the open app, and the apps along
 * the bottom. `front` is an app's first page and `page` one opened from it.
 */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun Shell(front: @Composable (Tab) -> Unit, page: @Composable (Route) -> Unit) {
    val tab = Model.tab
    val path = Model.path(tab)
    val kept = rememberSaveableStateHolder()
    // Back goes to the page before, then to the home page, then out of the app.
    BackHandler(path.isNotEmpty() || tab != Tab.Home) { if (!Model.back()) Model.tab = Tab.Home }
    Column(Modifier.fillMaxSize().background(Palette.surfaceInk)) {
        AnimatedContent(
            Triple(tab, path.size, path.lastOrNull()), Modifier.weight(1f).fillMaxWidth().background(Palette.surfaceFlat),
            transitionSpec = {
                val (wasTab, wasDeep) = initialState
                val (isTab, isDeep) = targetState
                when {
                    wasTab != isTab || wasDeep == isDeep -> fadeIn() togetherWith fadeOut()
                    isDeep > wasDeep -> slideInHorizontally { it } togetherWith slideOutHorizontally { -it / 4 } + fadeOut()
                    else -> slideInHorizontally { -it / 4 } + fadeIn() togetherWith slideOutHorizontally { it }
                }
            },
            label = "page",
        ) { (shown, deep, route) ->
            // Each page keeps what it had, such as how far down it was read, while it is behind another.
            kept.SaveableStateProvider("$shown/$deep/$route") {
                Box(Modifier.fillMaxSize().imePadding()) { if (route == null) front(shown) else page(route) }
            }
        }
        // A conversation has the whole screen, and so does whatever is being typed.
        if (!WindowInsets.isImeVisible && Model.reading == null) AppsBar() else Box(Modifier.fillMaxWidth().background(Palette.surfaceFlat).navigationBarsPadding())
    }
}

/** The charcoal head: the word mark, which leads home, and whoever is here, which leads to their account. */
@Composable
fun ShellHead() {
    Row(
        Modifier.fillMaxWidth().background(Palette.surfaceInk).statusBarsPadding().height(56.dp).padding(start = 16.dp, end = 10.dp),
        horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically,
    ) {
        Box(Modifier.clickable(role = Role.Button) { Model.jump(Destination.OfTab(Tab.Home)) }.clearAndSetSemantics { contentDescription = "Inside Escala, home" }) { Wordmark(102.dp) }
        val me = Model.me
        Box(
            Modifier.size(44.dp).clip(CircleShape).clickable(role = Role.Button) { Model.go(Route.Account) }.clearAndSetSemantics { contentDescription = "Your account, ${me?.name.orEmpty()}" },
            contentAlignment = Alignment.Center,
        ) { Avatar(me?.id.orEmpty(), me?.name.orEmpty(), size = 32.dp, modifier = Modifier.border(1.dp, Palette.charcoal500, CircleShape)) }
    }
}

/** The apps along the bottom: a glyph over its name. The one that is open is lit. */
@Composable
private fun AppsBar() {
    val apps = listOf(Triple(Tab.News, "News", "newspaper"), Triple(Tab.Living, "Living Here", "house"), Triple(Tab.Messages, "Messages", "message-circle"), Triple(Tab.Governance, "Governance", "landmark"))
    Row(Modifier.fillMaxWidth().background(Palette.surfaceInk).navigationBarsPadding().padding(horizontal = 8.dp, vertical = 6.dp), horizontalArrangement = Arrangement.spacedBy(4.dp)) {
        apps.forEach { (tab, name, glyph) ->
            val current = Model.tab == tab
            val ink = if (current) Palette.marble100 else Palette.charcoal300
            val said = when {
                tab == Tab.Messages && Model.unread > 0 -> "$name, ${Model.unread} new"
                tab == Tab.News && Model.newsIsNew -> "$name, new stories"
                else -> name
            }
            Box(Modifier.weight(1f), contentAlignment = Alignment.Center) {
                Column(
                    Modifier.widthIn(max = 104.dp).fillMaxWidth().clip(RoundedCornerShape(10.dp)).background(if (current) Palette.charcoal750 else Color.Transparent)
                        .clickable(role = Role.Tab) { if (current) Model.paths[tab] = emptyList() else Model.tab = tab }
                        .clearAndSetSemantics { contentDescription = said; selected = current }.padding(top = 10.dp, bottom = 9.dp),
                    verticalArrangement = Arrangement.spacedBy(6.dp), horizontalAlignment = Alignment.CenterHorizontally,
                ) {
                    Box {
                        Glyph(glyph, 24.dp, ink)
                        // What is new rides the glyph's shoulder, ringed in the ground so it reads as its own thing: a count
                        // where someone may be waiting for an answer, and a dot on News, which only says there is some.
                        val ring = if (current) Palette.charcoal750 else Palette.surfaceInk
                        if (tab == Tab.Messages && Model.unread > 0) {
                            Box(
                                Modifier.align(Alignment.TopEnd).offset(12.dp, (-8).dp).background(ring, CircleShape).padding(2.dp).defaultMinSize(20.dp, 20.dp).background(Palette.highlight, CircleShape).padding(horizontal = 6.dp),
                                contentAlignment = Alignment.Center,
                            ) { Text(if (Model.unread > 99) "99+" else "${Model.unread}", color = Palette.highlightOn, style = Type.sans(12, FontWeight.Medium, height = 1.2f), maxLines = 1) }
                        } else if (tab == Tab.News && Model.newsIsNew && !current) {
                            Box(Modifier.align(Alignment.TopEnd).offset(3.dp, (-2).dp).background(ring, CircleShape).padding(2.dp).size(8.dp).background(Palette.highlight, CircleShape))
                        }
                    }
                    Text(name, color = ink, style = Type.sans(12, if (current) FontWeight.Medium else FontWeight.Normal, height = 1.2f), maxLines = 1, overflow = TextOverflow.Ellipsis)
                }
            }
        }
    }
}

/** Something pulled down to be read again. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun Refreshing(refresh: (suspend () -> Unit)?, modifier: Modifier = Modifier, content: @Composable () -> Unit) {
    if (refresh == null) return Box(modifier) { content() }
    var busy by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    PullToRefreshBox(busy, { busy = true; scope.launch { try { refresh() } finally { busy = false } } }, modifier) { content() }
}

/** An app's first page: under the shell's head, and scrolling as one. */
@Composable
fun Front(refresh: (suspend () -> Unit)? = null, content: @Composable ColumnScope.() -> Unit) {
    Column(Modifier.fillMaxSize().background(Palette.surfaceFlat)) {
        ShellHead()
        Refreshing(refresh, Modifier.weight(1f).fillMaxWidth()) { Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()), content = content) }
    }
}

/** A round mark to press in a page's dark bar. */
@Composable
fun BarButton(glyph: String, says: String, onClick: () -> Unit) {
    Box(
        Modifier.size(44.dp).clip(CircleShape).clickable(role = Role.Button, onClick = onClick).clearAndSetSemantics { contentDescription = says },
        contentAlignment = Alignment.Center,
    ) { Box(Modifier.size(36.dp).background(Color.White.copy(alpha = 0.14f), CircleShape), contentAlignment = Alignment.Center) { Glyph(glyph, 20.dp, Palette.marble050) } }
}

/** The bar of a page opened from another: the way back, its name, and what can be done there. */
@Composable
fun PageBar(title: String = "", ground: Color = Palette.surfaceInk, back: () -> Unit = { Model.back() }, middle: (@Composable () -> Unit)? = null, actions: @Composable RowScope.() -> Unit = {}) {
    Row(Modifier.fillMaxWidth().background(ground).statusBarsPadding().height(56.dp).padding(horizontal = 8.dp), verticalAlignment = Alignment.CenterVertically) {
        BarButton("chevron-left", "Back", back)
        Box(Modifier.weight(1f).padding(horizontal = 8.dp), contentAlignment = if (middle != null) Alignment.CenterStart else Alignment.Center) {
            if (middle != null) middle() else Text(title, Modifier.semantics { heading() }, color = Palette.textOnInk, style = Type.serif(21), maxLines = 1, overflow = TextOverflow.Ellipsis)
        }
        Row(Modifier.defaultMinSize(minWidth = 44.dp), horizontalArrangement = Arrangement.End, content = actions)
    }
}

/** A page opened from another, scrolling under its bar. */
@Composable
fun Page(title: String = "", refresh: (suspend () -> Unit)? = null, actions: @Composable RowScope.() -> Unit = {}, content: @Composable ColumnScope.() -> Unit) {
    Column(Modifier.fillMaxSize().background(Palette.surfaceFlat)) {
        PageBar(title, actions = actions)
        Refreshing(refresh, Modifier.weight(1f).fillMaxWidth()) { Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()), content = content) }
    }
}

/** A page that comes up over the app for one piece of work, and is closed when it is done or given up. */
@Composable
fun Modal(title: String = "", onClose: () -> Unit, actions: @Composable RowScope.() -> Unit = {}, content: @Composable ColumnScope.() -> Unit) {
    androidx.compose.ui.window.Dialog(onClose, androidx.compose.ui.window.DialogProperties(usePlatformDefaultWidth = false, decorFitsSystemWindows = false)) {
        Column(Modifier.fillMaxSize().background(Palette.surfaceFlat).imePadding()) {
            Row(Modifier.fillMaxWidth().background(Palette.surfaceInk).statusBarsPadding().height(56.dp).padding(horizontal = 8.dp), verticalAlignment = Alignment.CenterVertically) {
                BarButton("x", "Close", onClose)
                Text(title, Modifier.weight(1f).padding(horizontal = 8.dp).semantics { heading() }, color = Palette.textOnInk, style = Type.serif(21), maxLines = 1, overflow = TextOverflow.Ellipsis)
                Row(horizontalArrangement = Arrangement.End, content = actions)
            }
            Column(Modifier.weight(1f).fillMaxWidth().navigationBarsPadding(), content = content)
        }
    }
}

/** A question to answer before something is done, such as leaving or deleting. */
@Composable
fun Ask(title: String, text: String? = null, yes: String, no: String = "Cancel", danger: Boolean = false, onNo: () -> Unit, onYes: () -> Unit) {
    androidx.compose.material3.AlertDialog(
        onDismissRequest = onNo,
        title = { Text(title, color = Palette.textStrong, style = Type.serif(24, height = 1.2f)) },
        text = text?.let { { Text(it, Modifier.verticalScroll(rememberScrollState()), color = Palette.textBody, style = Type.row) } },
        confirmButton = { Text(yes, Modifier.clickable(role = Role.Button) { onNo(); onYes() }.padding(12.dp), color = if (danger) Palette.criticalStrong else Palette.textLink, style = Type.rowStrong) },
        dismissButton = { Text(no, Modifier.clickable(role = Role.Button, onClick = onNo).padding(12.dp), color = Palette.textLink, style = Type.rowStrong) },
        containerColor = Palette.surfaceRaised, shape = RoundedCornerShape(14.dp),
    )
}

/** Something to be told, with nothing to choose. */
@Composable
fun Told(title: String, onOk: () -> Unit) {
    androidx.compose.material3.AlertDialog(
        onDismissRequest = onOk, title = { Text(title, color = Palette.textStrong, style = Type.row) },
        confirmButton = { Text("OK", Modifier.clickable(role = Role.Button, onClick = onOk).padding(12.dp), color = Palette.textLink, style = Type.rowStrong) },
        containerColor = Palette.surfaceRaised, shape = RoundedCornerShape(14.dp),
    )
}

/** Something to do in a page's dark bar that is said in a word. */
@Composable
fun BarWord(words: String, enabled: Boolean = true, onClick: () -> Unit) {
    Text(
        words, Modifier.defaultMinSize(minHeight = 44.dp).clip(CircleShape).clickable(enabled = enabled, role = Role.Button, onClick = onClick).padding(horizontal = 12.dp, vertical = 11.dp),
        color = if (enabled) Palette.marble050 else Palette.charcoal300, style = Type.rowStrong, maxLines = 1,
    )
}
