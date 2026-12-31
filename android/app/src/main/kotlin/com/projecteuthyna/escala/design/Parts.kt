package com.projecteuthyna.escala.design

import android.content.Context
import android.content.Intent
import android.net.Uri
import androidx.browser.customtabs.CustomTabsIntent
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.defaultMinSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.Switch
import androidx.compose.material3.SwitchDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.shadow
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ColorFilter
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.graphics.vector.rememberVectorPainter
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.projecteuthyna.escala.R
import com.projecteuthyna.escala.model.Look
import com.projecteuthyna.escala.model.Model

private val glyphs = mutableMapOf<String, ImageVector>()

private fun glyph(name: String): ImageVector = glyphs.getOrPut(name) {
    ImageVector.Builder(name, 24.dp, 24.dp, 24f, 24f).apply {
        glyphStrokes[name].orEmpty().forEach {
            addPath(PathParser().parsePathString(it).toNodes(), stroke = SolidColor(Color.Black), strokeLineWidth = 2f, strokeLineCap = StrokeCap.Round, strokeLineJoin = StrokeJoin.Round)
        }
    }.build()
}

private fun drawn(name: String): ImageVector = glyphs.getOrPut("drawing:$name") {
    val drawing = drawings.getValue(name)
    ImageVector.Builder(name, drawing.width.dp, drawing.height.dp, drawing.width, drawing.height).apply {
        drawing.paths.forEach {
            addGroup(rotate = it.turn, translationX = it.x, translationY = it.y)
            addPath(PathParser().parsePathString(it.d).toNodes(), fill = SolidColor(Color.Black), pathFillType = if (it.evenOdd) androidx.compose.ui.graphics.PathFillType.EvenOdd else androidx.compose.ui.graphics.PathFillType.NonZero)
            clearGroup()
        }
    }.build()
}

/** One of the building's glyphs, in the ink of what it is in. A screen reader passes over it. */
@Composable
fun Glyph(name: String, size: Dp = 24.dp, tint: Color = LocalContentColor.current, modifier: Modifier = Modifier) {
    Icon(rememberVectorPainter(glyph(name)), null, modifier.size(size), tint)
}

/** The word mark, in the pale ink it has on a dark ground. */
@Composable
fun Wordmark(width: Dp, modifier: Modifier = Modifier, tint: Color = Palette.marble050) {
    val drawing = drawings.getValue("wordmark")
    Icon(rememberVectorPainter(drawn("wordmark")), "Inside Escala", modifier.size(width, width * (drawing.height / drawing.width)), tint)
}

/** The pair of palmettes that marks where what is new begins. */
@Composable
fun Palmettes(width: Dp, tint: Color, modifier: Modifier = Modifier) {
    val drawing = drawings.getValue("palmettes")
    Icon(rememberVectorPainter(drawn("palmettes")), null, modifier.size(width, width * (drawing.height / drawing.width)), tint)
}

/** The scrollwork, in whatever ink it is given. */
@Composable
fun Ornament(tint: Color, modifier: Modifier = Modifier, bottom: Boolean = false) {
    Image(
        painterResource(if (bottom) R.drawable.ornament_bottom_ink else R.drawable.ornament_top_ink), null, modifier,
        contentScale = ContentScale.Fit, colorFilter = ColorFilter.tint(tint),
    )
}

/** The Association's mark. */
@Composable
fun Mark(width: Dp, modifier: Modifier = Modifier) {
    Image(painterResource(R.drawable.mark_cobalt), null, modifier.width(width), contentScale = ContentScale.FillWidth)
}

/** Lifted off the page, as a sheet or a card is. */
fun Modifier.lifted(shape: Shape, open: Boolean = false): Modifier =
    shadow(if (open) 12.dp else 6.dp, shape, clip = false, ambientColor = Palette.charcoal900.copy(alpha = 0.5f), spotColor = Palette.charcoal900.copy(alpha = if (open) 0.5f else 0.35f))

/** Something to press that isn't a button to look at: a row, a card, a line of words. */
fun Modifier.press(enabled: Boolean = true, label: String? = null, onClick: () -> Unit): Modifier = clickable(enabled = enabled, onClickLabel = label, onClick = onClick)

/** Someone, or a room, by their letters. */
@Composable
fun Avatar(id: String, name: String, room: Boolean = false, size: Dp = 46.dp, modifier: Modifier = Modifier) {
    val letters = Color(Look.letters(id))
    Box(
        modifier.size(size).clip(if (room) RoundedCornerShape(if (size > 60.dp) 18.dp else 10.dp) else CircleShape).background(Color(Look.ground(id))).clearAndSetSemantics {},
        contentAlignment = Alignment.Center,
    ) {
        if (room) Glyph("users", size * 0.54f, letters) else {
            // The letters keep to the size of what they are on, whatever size of type someone has chosen.
            Text(Look.initials(name), color = letters, style = Type.sans(1, FontWeight.Medium).copy(fontSize = (size.value * 0.36f).sp, lineHeight = (size.value * 0.4f).sp), maxLines = 1)
        }
    }
}

enum class Pill { Filled, Outlined, Inverse, Danger }

/** A round-ended button. One on a page is filled; the rest are cut into it. */
@Composable
fun PillButton(
    text: String, kind: Pill = Pill.Filled, modifier: Modifier = Modifier, small: Boolean = false, wide: Boolean = false, enabled: Boolean = true,
    glyph: String? = null, onClick: () -> Unit,
) {
    val ground = when (kind) { Pill.Filled -> Palette.accent; Pill.Danger -> Palette.critical; Pill.Outlined -> Palette.surfaceRecessed; Pill.Inverse -> Palette.surfaceRaised }
    val ink = when (kind) { Pill.Filled, Pill.Danger -> Palette.marble050; Pill.Outlined -> Palette.textStrong; Pill.Inverse -> Palette.cobalt }
    Row(
        modifier.then(if (wide) Modifier.fillMaxWidth() else Modifier).alpha(if (enabled) 1f else 0.45f)
            .defaultMinSize(minWidth = 44.dp, minHeight = if (small) 44.dp else 50.dp).clip(CircleShape).background(ground)
            .then(if (kind == Pill.Outlined) Modifier.border(BorderStroke(1.dp, Palette.borderDefault), CircleShape) else Modifier)
            .clickable(enabled = enabled, role = androidx.compose.ui.semantics.Role.Button, onClick = onClick).padding(horizontal = if (small) 18.dp else 22.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.CenterHorizontally), verticalAlignment = Alignment.CenterVertically,
    ) {
        glyph?.let { Glyph(it, 18.dp, ink) }
        Text(text, color = ink, style = Type.sans(if (small) 15 else 16, FontWeight.Medium), maxLines = 1, overflow = TextOverflow.Ellipsis)
    }
}

@Composable
fun SectionLabel(text: String, modifier: Modifier = Modifier) {
    Text(text.uppercase(), modifier.fillMaxWidth().semantics { heading(); contentDescription = text }, color = Palette.textMuted, style = Type.label)
}

/** A hairline. */
@Composable
fun Rule(modifier: Modifier = Modifier, color: Color = Palette.borderDefault) = HorizontalDivider(modifier, 1.dp, color)

/** A card that holds rows, with a line between each. */
@Composable
fun Card(modifier: Modifier = Modifier, rows: List<@Composable () -> Unit>) {
    val shape = RoundedCornerShape(14.dp)
    Column(modifier.fillMaxWidth().clip(shape).background(Palette.surfaceRaised).border(1.dp, Palette.borderFaint, shape)) {
        rows.forEachIndexed { at, row ->
            row()
            if (at < rows.lastIndex) Rule(Modifier.padding(start = 16.dp), Palette.borderFaint)
        }
    }
}

@Composable
fun Card(vararg rows: @Composable () -> Unit) = Card(rows = rows.toList())

/** A line to press in a card. */
@Composable
fun CardRow(title: String, line: String? = null, tone: Color = Palette.textStrong, goes: Boolean = true, onClick: (() -> Unit)? = null) {
    Row(
        Modifier.fillMaxWidth().then(if (onClick != null) Modifier.clickable(onClick = onClick) else Modifier).heightIn(min = 54.dp).padding(horizontal = 16.dp, vertical = 12.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(1.dp)) {
            Text(title, color = tone, style = Type.sans(17))
            line?.let { Text(it, color = Palette.textMuted, style = Type.small) }
        }
        if (goes) Chevron()
    }
}

@Composable
fun Chevron() = Glyph("chevron-right", 18.dp, Palette.textMuted)

/** A round field to search a list with, cut into the surface it sits on. */
@Composable
fun SearchBox(prompt: String, text: String, onText: (String) -> Unit, modifier: Modifier = Modifier, onSubmit: () -> Unit = {}) {
    Row(
        modifier.fillMaxWidth().heightIn(min = 44.dp).clip(CircleShape).background(Palette.surfaceRecessed).padding(start = 14.dp, end = if (text.isEmpty()) 14.dp else 4.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Glyph("search", 18.dp, Palette.textMuted)
        BasicTextField(
            text, onText, Modifier.weight(1f).semantics { contentDescription = prompt }, singleLine = true,
            textStyle = Type.sans(16).copy(color = Palette.textStrong), cursorBrush = SolidColor(Palette.accent),
            keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search, autoCorrectEnabled = false), keyboardActions = KeyboardActions(onSearch = { onSubmit() }),
            decorationBox = { field -> Box { if (text.isEmpty()) Text(prompt, color = Palette.textMuted, style = Type.sans(16), maxLines = 1); field() } },
        )
        if (text.isNotEmpty()) {
            Box(Modifier.size(32.dp, 44.dp).clickable(onClickLabel = "Clear") { onText(""); onSubmit() }, contentAlignment = Alignment.Center) { Glyph("x", 16.dp, Palette.textMuted) }
        }
    }
}

/** A line of text to fill in, under its name. With more lines than one it grows as it is written in. */
@Composable
fun Entry(
    label: String, text: String, onText: (String) -> Unit, modifier: Modifier = Modifier, hint: String = "", most: Int = 80, lines: Int = 1,
    options: KeyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Sentences),
) {
    val shape = RoundedCornerShape(12.dp)
    Column(modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text(label, color = Palette.textStrong, style = Type.rowStrong)
        BasicTextField(
            text, { onText(it.take(most)) }, Modifier.fillMaxWidth().semantics { contentDescription = label }, singleLine = lines == 1, minLines = lines,
            textStyle = Type.sans(17).copy(color = Palette.textStrong), cursorBrush = SolidColor(Palette.accent), keyboardOptions = options,
            decorationBox = { field ->
                Box(
                    Modifier.fillMaxWidth().heightIn(min = 50.dp).clip(shape).background(Palette.surfaceRaised).border(1.dp, Palette.borderStrong, shape).padding(horizontal = 14.dp, vertical = 12.dp),
                    contentAlignment = if (lines == 1) Alignment.CenterStart else Alignment.TopStart,
                ) {
                    if (text.isEmpty()) Text(hint, color = Palette.textMuted, style = Type.sans(17))
                    field()
                }
            },
        )
    }
}

@Composable
fun SwitchRow(title: String, line: String, on: Boolean, modifier: Modifier = Modifier, enabled: Boolean = true, onChange: (Boolean) -> Unit) {
    Row(modifier.fillMaxWidth().clickable(enabled = enabled) { onChange(!on) }.padding(horizontal = 16.dp, vertical = 12.dp), horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) {
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(1.dp)) {
            Text(title, color = Palette.textStrong, style = Type.sans(17))
            Text(line, color = Palette.textMuted, style = Type.small)
        }
        Switch(on, null, enabled = enabled, colors = SwitchDefaults.colors(
            checkedTrackColor = Palette.accent, checkedThumbColor = Palette.marble050, uncheckedTrackColor = Palette.surfaceRecessed,
            uncheckedThumbColor = Palette.charcoal450, uncheckedBorderColor = Palette.borderStrong,
        ))
    }
}

/** Something that didn't work. A screen reader says it as it appears. */
@Composable
fun Problem(text: String, modifier: Modifier = Modifier) {
    Text(text, modifier.fillMaxWidth().semantics { liveRegionPolite() }, color = Palette.criticalStrong, style = Type.sans(15))
}

private fun androidx.compose.ui.semantics.SemanticsPropertyReceiver.liveRegionPolite() {
    with(androidx.compose.ui.semantics.SemanticsProperties) { this@liveRegionPolite[LiveRegion] = androidx.compose.ui.semantics.LiveRegionMode.Polite }
}

@Composable
fun Quiet(text: String, modifier: Modifier = Modifier) {
    Text(text, modifier.fillMaxWidth(), color = Palette.textMuted, style = Type.sans(15))
}

@Composable
fun Spinner(modifier: Modifier = Modifier) = CircularProgressIndicator(modifier.size(28.dp), color = Palette.accent, strokeWidth = 3.dp, trackColor = Color.Transparent)

/** What a page is while it is read for the first time, or when it can't be. */
@Composable
fun Arriving(failed: Boolean, what: String, again: () -> Unit) {
    Column(Modifier.fillMaxWidth().padding(top = 80.dp, start = 24.dp, end = 24.dp), verticalArrangement = Arrangement.spacedBy(16.dp), horizontalAlignment = Alignment.CenterHorizontally) {
        if (failed) {
            Text("$what didn’t open just now.", color = Palette.textBody, style = Type.reading, textAlign = TextAlign.Center)
            PillButton("Try again", Pill.Outlined, onClick = again)
        } else Spinner()
    }
}

/** A gap of so much, down or across. */
@Composable
fun Gap(size: Dp) = Spacer(Modifier.size(size))

/**
 * Follows a link: to a page of the app where it has one, and otherwise to the
 * web, in a tab over the app. A phone number or an address for mail goes to
 * whatever on the phone takes those.
 */
fun follow(context: Context, address: String) {
    val whole = if (address.startsWith("/")) Model.service.address(address) else address
    if (whole.startsWith("http") && Model.open(whole)) return
    try {
        if (whole.startsWith("http")) CustomTabsIntent.Builder().setShowTitle(true).build().launchUrl(context, Uri.parse(whole))
        else context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(whole)).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
    } catch (_: Exception) {
    }
}
