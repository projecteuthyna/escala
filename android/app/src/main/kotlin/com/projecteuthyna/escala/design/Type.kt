package com.projecteuthyna.escala.design

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.em
import androidx.compose.ui.unit.sp
import com.projecteuthyna.escala.R

// The design system's colors are in Palette.kt, written from the site's
// tokens. What is here is what the tokens don't name by themselves: the colors
// a surface takes on cobalt, and the type.

/** The cobalt of a Band, and of one's own words. */
val Palette.cobalt get() = cobalt900
/** On cobalt: what is cut into it, and its edges. */
val Palette.cobaltRecessed get() = cobalt200.copy(alpha = 0.10f)
val Palette.cobaltBorder get() = cobalt200.copy(alpha = 0.45f)
/** The scrollwork's pale ink. */
val Palette.scrollworkPale get() = cobalt200.copy(alpha = 0.5f)
/** The ground of a glyph that stands for something: cobalt-200 at 60% over the raised surface. */
val Palette.glyphGround get() = Color(0xFFdde4f6)

/** The type. Each size grows with the size someone has chosen on their phone. */
object Type {
    val garamond = FontFamily(
        Font(R.font.escala_garamond_regular, FontWeight.Normal),
        Font(R.font.escala_garamond_medium, FontWeight.Medium),
        Font(R.font.escala_garamond_italic, FontWeight.Normal, FontStyle.Italic),
    )
    val jost = FontFamily(
        Font(R.font.escala_jost_regular, FontWeight.Normal),
        Font(R.font.escala_jost_medium, FontWeight.Medium),
        Font(R.font.escala_jost_semibold, FontWeight.SemiBold),
    )
    val forum = FontFamily(Font(R.font.escala_forum_regular))

    fun serif(size: Int, medium: Boolean = false, height: Float = 1.25f) =
        TextStyle(fontFamily = garamond, fontWeight = if (medium) FontWeight.Medium else FontWeight.Normal, fontSize = size.sp, lineHeight = (size * height).sp)
    fun serifItalic(size: Int) = serif(size).copy(fontStyle = FontStyle.Italic)
    fun sans(size: Int, weight: FontWeight = FontWeight.Normal, height: Float = 1.4f) =
        TextStyle(fontFamily = jost, fontWeight = weight, fontSize = size.sp, lineHeight = (size * height).sp)
    fun marquee(size: Int) = TextStyle(fontFamily = forum, fontSize = size.sp, lineHeight = (size * 1.2f).sp)

    /** An app's name on its Band. */
    val band = serif(38, height = 1.1f)
    /** How a page begins. */
    val opening = serif(38, height = 1.1f).copy(letterSpacing = (-0.01).em)
    val headline1 = serif(34, height = 1.15f)
    /** The name of a part of a page. */
    val title1 = serif(26, height = 1.2f)
    val part = serif(24, height = 1.2f)
    val lead = serif(20, height = 1.5f)
    val reading = serif(19, height = 1.5f)
    val name = serif(19, medium = true)
    val row = sans(16)
    val rowStrong = sans(16, FontWeight.Medium)
    val small = sans(14)
    val meta = sans(13)
    /** A small word in capitals over what it names. */
    val label = sans(12, FontWeight.Medium).copy(letterSpacing = 0.12.em)
}
