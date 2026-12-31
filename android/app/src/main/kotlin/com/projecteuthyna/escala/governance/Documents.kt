package com.projecteuthyna.escala.governance

import android.content.Context
import android.content.Intent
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
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.wrapContentHeight
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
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
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.design.Arriving
import com.projecteuthyna.escala.design.BarButton
import com.projecteuthyna.escala.design.BarWord
import com.projecteuthyna.escala.design.Chevron
import com.projecteuthyna.escala.design.Mark
import com.projecteuthyna.escala.design.Page
import com.projecteuthyna.escala.design.PageBar
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.Rule
import com.projecteuthyna.escala.design.SectionLabel
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.model.Destination
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.Showing
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.serialization.Serializable

@Serializable
private data class KeptPage(val markdown: String)

@Serializable
private data class KeptRules(val rules: List<com.projecteuthyna.escala.model.Rule> = emptyList())

@Serializable
private data class KeptDocument(val html: String)

/** Hands the address of a page on the site to whatever on the phone can send it on. */
private fun share(context: Context, path: String) {
    try {
        context.startActivity(Intent.createChooser(Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, Model.service.address(path)), null))
    } catch (_: Exception) {
    }
}

/** One of the pages on who does what: owners, the Association, the Board and the management company. */
@Composable
fun RoleView(slug: String) {
    var page by remember { mutableStateOf<Block.Page?>(null) }
    var failed by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val context = LocalContext.current

    suspend fun arrive() {
        failed = false
        try {
            val kept = Model.service.get<KeptPage>("/api/governance/roles/$slug")
            page = withContext(Dispatchers.Default) { Block.page(kept.markdown) }
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (_: Exception) {
            failed = true
        }
    }
    LaunchedEffect(slug) { arrive() }

    Page(actions = { BarWord("Share") { share(context, "/governance/$slug") } }) {
        val shown = page
        if (shown == null) Arriving(failed, "This page") { scope.launch { arrive() } }
        else Column(Modifier.fillMaxWidth().padding(16.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Text(shown.title ?: "Governance", Modifier.padding(bottom = 8.dp).semantics { heading() }, color = Palette.textStrong, style = Type.headline1)
            shown.blocks.forEach { BlockView(it) }
        }
    }
}

/** The rules, each to open. */
@Composable
fun RulesView() {
    var rules by rememberKept<KeptRules>()
    var failed by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    suspend fun arrive() {
        failed = false
        try {
            rules = Model.service.get<KeptRules>("/api/governance/rules")
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (_: Exception) {
            failed = rules == null
        }
    }
    LaunchedEffect(Unit) { arrive() }

    Page {
        Column(Modifier.fillMaxWidth().padding(16.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
            Text("The rules", Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.headline1)
            Text(
                "The rules cover daily life in the building. The Board adopts each one as a policy and can change it without a vote of the owners, but a rule has to fit within the Declaration and the Bylaws. A new or changed rule is delivered to every owner before it takes effect.",
                color = Palette.textBody, style = Type.reading,
            )
            val kept = rules
            if (kept == null) Arriving(failed, "The list") { scope.launch { arrive() } }
            else kept.rules.forEach { rule ->
                val shape = RoundedCornerShape(16.dp)
                Row(
                    Modifier.fillMaxWidth().clip(shape).background(Palette.surfaceRaised).border(1.dp, Palette.borderFaint, shape)
                        .clickable(role = Role.Button) { Model.go(Route.Rule(rule.slug)) }.padding(16.dp),
                    horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically,
                ) {
                    Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        Text(rule.name, color = Palette.textStrong, style = Type.serif(21, medium = true))
                        Text(rule.blurb, color = Palette.textBody, style = Type.sans(16))
                    }
                    Chevron()
                }
            }
        }
    }
}

/** Where a governing document stands: under how it works, among the documents Escala is governed by. `open` is its address, or a rule's. */
@Composable
private fun Beside(open: String) {
    val rule = open.startsWith("/governance/rules/")
    val governing = listOf(
        Triple("The Declaration", "/governance/declaration", Route.Document("declaration")), Triple("The Bylaws", "/governance/bylaws", Route.Document("bylaws")),
        Triple("The rules", "/governance/rules", Route.Rules),
    )
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(20.dp)) {
        Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
            val leads = Modifier.heightIn(min = 44.dp).wrapContentHeight()
            Text("How it works", leads.clickable(role = Role.Button) { Model.jump(Destination.Governance(Showing.How)) }, color = Palette.textLink, style = Type.small)
            Text("/", Modifier.clearAndSetSemantics {}, color = Palette.textMuted, style = Type.small)
            if (rule) Text("The rules", leads.clickable(role = Role.Button) { Model.jump(Destination.Page(Route.Rules)) }, color = Palette.textLink, style = Type.small)
            else Text("The governing documents", color = Palette.textMuted, style = Type.small)
        }
        Column {
            SectionLabel("The governing documents", Modifier.padding(bottom = 4.dp))
            governing.forEach { (name, address, route) ->
                val current = open == address || (rule && address == "/governance/rules")
                Text(
                    name,
                    Modifier.fillMaxWidth().heightIn(min = 44.dp).clickable(role = Role.Button) { if (open != address) Model.jump(Destination.Page(route)) }
                        .semantics { selected = current }.wrapContentHeight(),
                    color = if (current) Palette.textStrong else Palette.textBody, style = Type.sans(16, if (current) FontWeight.Medium else FontWeight.Normal),
                )
            }
        }
    }
}

/** A stretch of a document's sheet: its ground and its edges, with the cobalt across the top of the first and the line under the last. */
private fun Modifier.leaf(first: Boolean = false, last: Boolean = false): Modifier =
    fillMaxWidth().padding(horizontal = 16.dp).background(Palette.surfaceRaised).drawBehind {
        val line = 1.dp.toPx()
        drawRect(Palette.borderFaint, Offset.Zero, Size(line, size.height))
        drawRect(Palette.borderFaint, Offset(size.width - line, 0f), Size(line, size.height))
        if (first) drawRect(Palette.cobalt700, Offset.Zero, Size(size.width, 4.dp.toPx()))
        if (last) drawRect(Palette.borderFaint, Offset(0f, size.height - line), Size(size.width, line))
    }.padding(horizontal = 20.dp)

/** The Declaration, the Bylaws or a rule, under the Association's mark. With `at`, it opens at that passage. */
@Composable
fun OfficialView(path: String, web: String, fallback: String, at: String?) {
    var official by remember { mutableStateOf<Official?>(null) }
    var failed by remember { mutableStateOf(false) }
    var went by rememberSaveable { mutableStateOf(false) }
    var listing by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val context = LocalContext.current

    suspend fun arrive() {
        if (official != null) return
        failed = false
        try {
            val kept = Model.service.get<KeptDocument>(path)
            official = withContext(Dispatchers.Default) { Official.of(kept.html, fallback) }
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (_: Exception) {
            failed = true
        }
    }
    LaunchedEffect(path) { arrive() }

    val shown = official
    // What is before the document's first block in the list: where it stands, and its head.
    val before = 2
    val list = if (shown != null) rememberLazyListState() else null
    fun go(anchor: String) {
        val block = shown?.blocks?.indexOfFirst { it.anchor == anchor } ?: -1
        if (block >= 0) scope.launch { list?.scrollToItem(block + before) }
    }
    LaunchedEffect(shown) {
        if (shown != null && at != null && !went) {
            went = true
            val block = shown.blocks.indexOfFirst { it.anchor == at }
            if (block >= 0) list?.scrollToItem(block + before)
        }
    }

    Column(Modifier.fillMaxSize().background(Palette.surfaceFlat)) {
        PageBar(if (shown == null) "" else if (fallback == "A rule") "The rules" else fallback, actions = {
            if (shown != null && shown.parts.isNotEmpty()) Box {
                BarButton("list-checks", "In this document") { listing = true }
                DropdownMenu(listing, { listing = false }, containerColor = Palette.surfaceRaised) {
                    shown.parts.forEach { part ->
                        DropdownMenuItem({ Text(part.label, color = Palette.textStrong, style = Type.row) }, { listing = false; go(part.id) })
                    }
                }
            }
            BarWord("Share") { share(context, web) }
        })
        if (shown == null || list == null) {
            Column(Modifier.weight(1f).fillMaxWidth().verticalScroll(rememberScrollState())) { Arriving(failed, "The document") { scope.launch { arrive() } } }
            return@Column
        }
        LazyColumn(Modifier.weight(1f).fillMaxWidth(), state = list, contentPadding = PaddingValues(top = 24.dp, bottom = 48.dp)) {
            item { Box(Modifier.padding(start = 16.dp, end = 16.dp, bottom = 24.dp)) { Beside(web) } }
            item {
                Column(Modifier.leaf(first = true).padding(top = 24.dp, bottom = 20.dp), verticalArrangement = Arrangement.spacedBy(20.dp)) {
                    Row(horizontalArrangement = Arrangement.spacedBy(20.dp), verticalAlignment = Alignment.CenterVertically) {
                        Mark(80.dp)
                        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                            Text(shown.title, Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.serif(28, height = 1.2f))
                            shown.meta?.let { Text(it, color = Palette.textMuted, style = Type.small) }
                        }
                    }
                    Rule()
                }
            }
            items(shown.blocks, key = { it.id }) { block -> BlockView(block, Modifier.leaf().padding(bottom = 4.dp)) }
            item { Box(Modifier.leaf(last = true).height(24.dp)) }
        }
    }
}
