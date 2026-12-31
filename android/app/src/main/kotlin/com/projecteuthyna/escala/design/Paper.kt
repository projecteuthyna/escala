package com.projecteuthyna.escala.design

import android.content.Intent
import android.graphics.Bitmap
import android.graphics.pdf.PdfRenderer
import android.os.ParcelFileDescriptor
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectTransformGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.LinkAnnotation
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.TextLinkStyles
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.unit.IntSize
import androidx.compose.ui.unit.dp
import androidx.core.content.FileProvider
import com.projecteuthyna.escala.model.Day
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Paper
import com.projecteuthyna.escala.model.piece
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import java.io.File
import java.util.UUID

/** A PDF to open: where it is, what it is called, and the page to open at. */
data class Opened(val path: String, val title: String, val page: Int? = null)

/** A PDF, read as whoever is signed in and shown in the app, over whatever opened it. Shown while `opened` is something. */
@Composable
fun PaperSheet(opened: Opened?, close: () -> Unit) {
    if (opened == null) return
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    var file by remember(opened) { mutableStateOf<File?>(null) }
    var paper by remember(opened) { mutableStateOf<PdfRenderer?>(null) }
    var failed by remember(opened) { mutableStateOf(false) }

    suspend fun arrive() {
        if (paper != null) return
        failed = false
        try {
            val data = Model.service.data(opened.path)
            val (kept, read) = withContext(Dispatchers.IO) {
                val folder = File(context.cacheDir, "papers/${UUID.randomUUID()}").apply { mkdirs() }
                val kept = File(folder, opened.title.replace(Regex("[/:\\\\]"), "-") + ".pdf").apply { writeBytes(data) }
                kept to PdfRenderer(ParcelFileDescriptor.open(kept, ParcelFileDescriptor.MODE_READ_ONLY))
            }
            file = kept
            paper = read
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (error: Exception) {
            failed = true
            Model.heard(error)
        }
    }
    LaunchedEffect(opened) { arrive() }
    // What was opened isn't left on the phone.
    DisposableEffect(opened) { onDispose { runCatching { paper?.close() }; file?.parentFile?.deleteRecursively() } }

    Modal(opened.title, close, actions = {
        file?.let { kept ->
            BarWord("Share") {
                val address = FileProvider.getUriForFile(context, "${context.packageName}.papers", kept)
                val send = Intent(Intent.ACTION_SEND).setType("application/pdf").putExtra(Intent.EXTRA_STREAM, address).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
                context.startActivity(Intent.createChooser(send, null))
            }
        }
    }) {
        val read = paper
        if (read == null) Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState())) { Arriving(failed, "The document") { scope.launch { arrive() } } }
        else Pdf(read, opened.page)
    }
}

/** The pages of a PDF, one under another, drawn as each comes into view. Two fingers make them larger. */
@Composable
private fun Pdf(paper: PdfRenderer, page: Int?) {
    val pages = remember(paper) { paper.pageCount }
    // A PdfRenderer has one page open at a time.
    val turn = remember(paper) { Mutex() }
    val shapes = remember(paper) { mutableMapOf<Int, Float>() }
    val list = rememberLazyListState((page ?: 1).coerceIn(1, pages.coerceAtLeast(1)) - 1)
    var scale by remember { mutableFloatStateOf(1f) }
    var moved by remember { mutableStateOf(Offset.Zero) }
    var size by remember { mutableStateOf(IntSize.Zero) }
    Box(
        Modifier.fillMaxSize().background(Palette.surfaceRecessed).clipToBounds().onSizeChanged { size = it }.pointerInput(Unit) {
            detectTransformGestures { _, pan, zoom, _ ->
                if (scale == 1f && zoom == 1f) return@detectTransformGestures
                scale = (scale * zoom).coerceIn(1f, 5f)
                val most = size.width * (scale - 1) / 2
                moved = if (scale == 1f) Offset.Zero else Offset((moved.x + pan.x).coerceIn(-most, most), 0f)
                if (scale > 1f) list.dispatchRawDelta(-pan.y / scale)
            }
        },
    ) {
        LazyColumn(
            Modifier.fillMaxSize().graphicsLayer { scaleX = scale; scaleY = scale; translationX = moved.x },
            state = list, contentPadding = PaddingValues(12.dp), verticalArrangement = Arrangement.spacedBy(12.dp), horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            items(pages) { at ->
                val drawn by produceState<Bitmap?>(null, paper, at, size.width) {
                    if (size.width == 0) return@produceState
                    value = withContext(Dispatchers.IO) {
                        turn.withLock {
                            runCatching {
                                paper.openPage(at).use { leaf ->
                                    val wide = (size.width * 2).coerceAtMost(2400)
                                    shapes[at] = leaf.width.toFloat() / leaf.height
                                    Bitmap.createBitmap(wide, wide * leaf.height / leaf.width, Bitmap.Config.ARGB_8888).also {
                                        it.eraseColor(android.graphics.Color.WHITE)
                                        leaf.render(it, null, null, PdfRenderer.Page.RENDER_MODE_FOR_DISPLAY)
                                    }
                                }
                            }.getOrNull()
                        }
                    }
                }
                val shown = drawn
                val room = Modifier.widthIn(max = 900.dp).fillMaxWidth().aspectRatio(shapes[at] ?: (8.5f / 11f)).background(androidx.compose.ui.graphics.Color.White)
                if (shown == null) Box(room) else Image(shown.asImageBitmap(), "Page ${at + 1} of $pages", room)
            }
        }
    }
}

/** A day as its month over its number. */
@Composable
fun DayMark(day: String, modifier: Modifier = Modifier) {
    Column(modifier.widthIn(min = 40.dp).clearAndSetSemantics { contentDescription = Day.long(day) }, horizontalAlignment = Alignment.CenterHorizontally) {
        Text(Day.month(day), color = Palette.textMuted, style = Type.sans(13, FontWeight.Medium, height = 1.1f))
        Text("${Day.number(day)}", color = Palette.cobalt, style = Type.serif(25, height = 1.1f))
    }
}

@Composable
fun BlockedNote() {
    Quiet("Records marked “blocked” were found to include sensitive data, so they can’t be opened here. You can ask for them by sending a records request to the General Manager.")
}

/** Documents of the archive's, each of which opens in the app unless it is blocked. */
@Composable
fun Papers(papers: List<Paper>) {
    var opened by remember { mutableStateOf<Opened?>(null) }
    Card(rows = papers.map { paper ->
        {
            if (paper.blocked == true) CardRow("${paper.title} (blocked)", tone = Palette.textMuted, goes = false)
            else CardRow(paper.title) { opened = Opened("/api/governance/archive/files/${paper.id.piece}", paper.title) }
        }
    })
    PaperSheet(opened) { opened = null }
}

private val email = Regex("""[\w.+-]+@[\w-]+(?:\.[\w-]+)+""")

/** Words with an email address to press where there is one. */
fun linked(words: String): AnnotatedString = buildAnnotatedString {
    append(words)
    val look = TextLinkStyles(SpanStyle(color = Palette.textLink, textDecoration = TextDecoration.Underline))
    email.findAll(words).forEach { addLink(LinkAnnotation.Url("mailto:${it.value}", look), it.range.first, it.range.last + 1) }
}

/** A paragraph to read, with any email address in it to press. */
@Composable
fun Words(words: String, modifier: Modifier = Modifier) {
    Text(linked(words), modifier.fillMaxWidth(), color = Palette.textBody, style = Type.reading)
}
