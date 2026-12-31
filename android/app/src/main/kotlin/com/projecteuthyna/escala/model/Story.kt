package com.projecteuthyna.escala.model

import kotlinx.serialization.Serializable

@Serializable
data class Headline(
    val slug: String,
    val day: String,
    val source: String = "",
    val glyph: String = "",
    val headline: String,
    val line: String? = null,
    val parts: List<String> = emptyList(),
    val letter: Boolean = false,
    val new: Boolean = false,
    val draft: Boolean = false,
) {
    /** The parts to list, or none where the story is short enough to just read. */
    val listed get() = if (parts.size >= 4) parts else emptyList()

    fun whenSaid(today: String) = listOfNotNull(if (day == today) "Today" else Day.within(day, today), "From management".takeIf { source == "management" }).joinToString(" · ")

    /** The building's glyph for it, by the name the service has for it. */
    val glyphName
        get() = when (glyph) {
            "bell", "calendar", "car", "clock", "key", "landmark", "newspaper", "package", "stairs", "trash", "wine", "wrench" -> glyph
            "concierge" -> "concierge-bell"
            "person" -> "user"
            "people" -> "users"
            "warning" -> "triangle-alert"
            else -> "mail"
        }
}

@Serializable
data class Contact(val name: String, val role: String? = null, val email: String? = null, val phone: String? = null)

/** Something with a date. `until` is its last day, where it runs for more than one. */
@Serializable
data class Dated(
    val on: String,
    val title: String,
    val until: String? = null,
    val time: String? = null,
    val place: String? = null,
    val note: String? = null,
    val page: String? = null,
) {
    val last get() = until ?: on
    fun isOver(today: String) = last < today

    /** What stands beside its number: 'Tomorrow, 5 PM, Wine Cave'. */
    fun detail(today: String) =
        listOfNotNull(if (on == today) "Today" else if (on == Day.on(today, 1)) "Tomorrow" else null, time, place, note).filter { it.isNotEmpty() }.joinToString(", ")

    /** When it is, in words: 'Until December 26', 'January 5 to January 9' or 'December 25'. */
    fun whenSaid(today: String): String {
        if (isOver(today)) return until?.let { "Ended ${Day.within(it, today)}" } ?: Day.within(on, today)
        val days = until?.let { if (on <= today) "Until ${Day.within(it, today)}" else "${Day.within(on, today)} to ${Day.within(it, today)}" }
            ?: if (on == today) "Today" else Day.within(on, today)
        return listOfNotNull(days, time, note).filter { it.isNotEmpty() }.joinToString(", ")
    }

    companion object {
        /** What is still to come, the soonest first, and what is over, the latest first. */
        fun sorted(dates: List<Dated>, today: String): Pair<List<Dated>, List<Dated>> =
            dates.filter { !it.isOver(today) }.sortedBy { it.on } to dates.filter { it.isOver(today) }.sortedByDescending { it.last }
    }
}

@Serializable
data class OnDuty(val on: String, val names: List<String> = emptyList())

@Serializable
data class Piece(
    val kind: String,
    val title: String? = null,
    val words: List<String>? = null,
    val headings: List<String>? = null,
    val signed: List<String>? = null,
    val contacts: List<Contact>? = null,
    val dates: List<Dated>? = null,
    val days: List<OnDuty>? = null,
) {
    /** Whether this app knows how to show it. */
    val known get() = kind in listOf("text", "letter", "dates", "schedule", "contacts")
}

@Serializable
data class Story(
    val slug: String,
    val day: String,
    val source: String = "",
    val headline: String,
    val line: String? = null,
    val pieces: List<Piece> = emptyList(),
    val documents: List<String> = emptyList(),
)

@Serializable
data class Question(
    val slug: String,
    val ask: String,
    val options: List<Option> = emptyList(),
    val taken: Boolean = false,
    val shownAt: Int = 0,
    val counts: List<Tally>? = null,
) {
    @Serializable
    data class Option(val id: String, val label: String)

    @Serializable
    data class Tally(val key: String, val count: Int)
}

@Serializable
data class GoodToKnow(val title: String, val body: String)
