package com.projecteuthyna.escala.governance

import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.LinkAnnotation
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.TextLinkStyles
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.text.withLink
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.Rule
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.follow
import kotlin.math.max

/** Runs as words to draw: the strong ones heavier, the slanted ones italic, and each link to press. */
@Composable
internal fun shown(runs: List<Run>): AnnotatedString {
    val context = LocalContext.current
    return remember(runs) {
        val look = TextLinkStyles(SpanStyle(color = Palette.textLink, textDecoration = TextDecoration.Underline))
        buildAnnotatedString {
            runs.forEach { run ->
                val style = SpanStyle(
                    color = if (run.faint) Palette.textMuted else Color.Unspecified,
                    fontWeight = if (run.strong) FontWeight.Medium else null, fontStyle = if (run.slanted) FontStyle.Italic else null,
                )
                val link = run.link
                if (link == null) withStyle(style) { append(run.text) }
                else withLink(LinkAnnotation.Clickable(link, look) { follow(context, link) }) { withStyle(style) { append(run.text) } }
            }
        }
    }
}

/** One piece of a page that is read, drawn as what it is. */
@Composable
internal fun BlockView(block: Block, modifier: Modifier = Modifier) {
    when (val kind = block.kind) {
        is Block.Kind.Heading -> Text(
            shown(block.text),
            modifier.fillMaxWidth().padding(top = if (block.id == 0) 0.dp else if (kind.level <= 2) 26.dp else 14.dp, bottom = 2.dp).semantics { heading() },
            color = Palette.textStrong, style = if (kind.level <= 2) Type.title1 else if (kind.level == 3) Type.serif(21, medium = true) else Type.serifItalic(19),
        )
        Block.Kind.Words -> Text(shown(block.text), modifier.fillMaxWidth().padding(bottom = 8.dp), color = Palette.textBody, style = Type.reading)
        Block.Kind.Note -> Text(shown(block.text), modifier.fillMaxWidth().padding(bottom = 8.dp), color = Palette.textMuted, style = Type.small)
        is Block.Kind.Item -> Row(modifier.fillMaxWidth().padding(start = 22.dp * kind.depth.coerceAtMost(4), bottom = 4.dp), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            Text(
                kind.number ?: "•", Modifier.widthIn(min = 16.dp).alignByBaseline().then(if (kind.number == null) Modifier.clearAndSetSemantics {} else Modifier),
                color = Palette.textMuted, style = Type.reading, textAlign = TextAlign.End,
            )
            Text(shown(block.text), Modifier.weight(1f).alignByBaseline(), color = Palette.textBody, style = Type.reading)
        }
        is Block.Kind.Table -> Tabled(kind.rows, kind.head, modifier)
    }
}

/** A table, its columns as wide as what is in them, with a line under each row. It runs off the side when it is wider than the page. */
@Composable
private fun Tabled(rows: List<List<List<Run>>>, head: Boolean, modifier: Modifier = Modifier) {
    Layout(
        {
            rows.forEachIndexed { at, row ->
                val heads = head && at == 0
                row.forEach { Text(shown(it), color = if (heads) Palette.textMuted else Palette.textBody, style = Type.sans(15, if (heads) FontWeight.Medium else FontWeight.Normal)) }
            }
            rows.forEach { _ -> Rule() }
        },
        modifier.horizontalScroll(rememberScrollState()).padding(vertical = 8.dp),
    ) { measurables, _ ->
        val across = 18.dp.roundToPx()
        val down = 9.dp.roundToPx()
        val count = rows.sumOf { it.size }
        val cells = measurables.take(count).map { it.measure(Constraints(maxWidth = 240.dp.roundToPx())) }
        val widths = IntArray(rows.maxOfOrNull { it.size } ?: 0)
        val heights = IntArray(rows.size)
        var at = 0
        rows.forEachIndexed { r, row ->
            row.indices.forEach { c ->
                val cell = cells[at++]
                widths[c] = max(widths[c], cell.width)
                heights[r] = max(heights[r], cell.height)
            }
        }
        val wide = widths.sum() + across * (widths.size - 1).coerceAtLeast(0)
        val lines = measurables.drop(count).map { it.measure(Constraints.fixedWidth(wide)) }
        layout(wide, heights.sum() + lines.sumOf { it.height } + down * (rows.size * 2 - 1).coerceAtLeast(0)) {
            var y = 0
            var next = 0
            rows.forEachIndexed { r, row ->
                var x = 0
                row.indices.forEach { c ->
                    cells[next++].place(x, y)
                    x += widths[c] + across
                }
                y += heights[r] + down
                lines[r].place(0, y)
                y += lines[r].height + down
            }
        }
    }
}
