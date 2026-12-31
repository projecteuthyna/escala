package com.projecteuthyna.escala.model

import kotlinx.serialization.Serializable
import java.time.Instant
import java.time.LocalDate
import java.time.LocalTime
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.util.Locale

/**
 * A day on the building's own clock, as the service writes it: '2027-01-12'.
 * Days compare as they are written.
 */
object Day {
    val seattle: ZoneId = ZoneId.of("America/Los_Angeles")

    fun today(now: Instant = Instant.now()): String = now.atZone(seattle).toLocalDate().toString()

    /** The moment it is so many minutes into a day in Seattle. */
    fun moment(day: String, time: String = "12:00"): Instant = try {
        val at = time.split(":").map(String::toInt)
        LocalDate.parse(day).atTime(LocalTime.of(at[0], at[1])).atZone(seattle).toInstant()
    } catch (_: Exception) { Instant.MIN }

    fun on(day: String, plus: Long): String = LocalDate.parse(day).plusDays(plus).toString()
    fun number(day: String): Int = day.takeLast(2).toIntOrNull() ?: 0

    private fun said(day: String, pattern: String): String =
        try { LocalDate.parse(day).format(DateTimeFormatter.ofPattern(pattern, Locale.US)) } catch (_: Exception) { day }

    /** 'January 12', 'Tuesday', 'Jan', 'September 15, 2026' and 'Sep 15'. */
    fun long(day: String) = said(day, "MMMM d")
    fun name(day: String) = said(day, "EEEE")
    fun month(day: String) = said(day, "MMM")
    fun full(day: String) = said(day, "MMMM d, yyyy")
    fun short(day: String) = said(day, "MMM d")

    /** 'December 18', with its year when that isn't this one. */
    fun within(day: String, today: String) = if (day.take(4) == today.take(4)) long(day) else full(day)

    /** '17:00' as '5:00 PM'. */
    fun hour(time: String): String {
        val part = time.split(":").mapNotNull(String::toIntOrNull)
        if (part.size < 2) return time
        return "${if (part[0] % 12 == 0) 12 else part[0] % 12}:${"%02d".format(part[1])} ${if (part[0] < 12) "AM" else "PM"}"
    }
}

/** What anyone may know of a date in Governance. */
@Serializable
data class Held(
    val date: String,
    val kind: String,
    val time: String? = null,
    val line: String? = null,
    val agenda: Boolean = false,
    val zoom: Boolean = false,
    val minutes: Boolean = false,
) {
    enum class Stage { Before, Today, Over }

    val closes get() = kind == "nominations"
    val name get() = when (kind) { "annual" -> "Annual meeting"; "nominations" -> "Nominations"; else -> "Board meeting" }

    fun stage(now: Instant = Instant.now()): Stage {
        val today = Day.today(now)
        if (date != today) return if (date < today) Stage.Over else Stage.Before
        val time = time ?: return Stage.Today
        // A meeting is still on three hours after it starts. Nominations are over the minute they close.
        return if (now < Day.moment(date, time).plusSeconds(if (closes) 0 else 3 * 3600)) Stage.Today else Stage.Over
    }

    /** What its row says under its name. */
    fun says(now: Instant = Instant.now()): String {
        val stage = stage(now)
        val hour = time?.let(Day::hour)
        if (closes) return if (stage == Stage.Over) "Closed" else listOfNotNull("Close", "today".takeIf { stage == Stage.Today }, hour?.let { "at $it" }).joinToString(" ")
        return when (stage) {
            Stage.Over -> if (minutes) "The minutes are in" else "Minutes to come"
            Stage.Today -> hour?.let { "Today, $it" } ?: "Today"
            Stage.Before -> hour ?: "Time to come"
        }
    }

    /** The headline of its page, and a line under it. */
    fun headline(now: Instant = Instant.now()): Pair<String, String?> {
        val stage = stage(now)
        val day = if (stage == Stage.Today) "today" else Day.long(date)
        if (closes) return if (stage == Stage.Over) "Nominations closed $day." to null else "Nominations close $day." to line
        if (stage == Stage.Over) return (if (kind == "annual") "The annual meeting was $day." else "The Board met $day.") to (if (minutes) "The minutes are in." else "Minutes to come.")
        return if (kind == "annual") "The annual meeting is $day." to line else "The Board meets $day." to (line ?: "Owners can speak at the start and near the end.")
    }

    companion object {
        /** The date Governance opens on: the next one, or the last there was. */
        fun next(list: List<Held>, now: Instant = Instant.now()): Held? = list.firstOrNull { it.stage(now) != Stage.Over } ?: list.lastOrNull()

        /** The row of dates: the last meeting there was, what is to come, and the one that is open. */
        fun row(list: List<Held>, open: String?, now: Instant = Instant.now()): List<Held> {
            val last = list.lastOrNull { !it.closes && it.stage(now) == Stage.Over }
            return list.filter { it == last || it.date == open || it.stage(now) != Stage.Over }
        }

        /** The next dates there are, three at most. */
        fun comingUp(list: List<Held>, now: Instant = Instant.now()): List<Held> = list.filter { it.stage(now) != Stage.Over }.take(3)
    }
}

@Serializable
data class Matter(val title: String, val note: String? = null, val speak: Boolean? = null, val outcome: String? = null)

@Serializable
data class Zoom(val link: String, val number: String = "", val passcode: String = "", val phone: String = "")

@Serializable
data class Meeting(
    val place: String? = null,
    val email: String? = null,
    val form: Boolean = false,
    val `package`: Boolean = false,
    val earlier: String? = null,
    val parts: List<Part> = emptyList(),
    val agenda: List<Matter> = emptyList(),
    val usual: Boolean = false,
    val decided: List<Matter>? = null,
    val raised: String? = null,
    val zoom: Zoom? = null,
) {
    @Serializable
    data class Part(val title: String, val text: String? = null, val items: List<Matter>? = null)
}

/** A meeting's document in the archive. */
@Serializable
data class Paper(val id: String, val title: String, val date: String, val kind: String, val blocked: Boolean? = null) {
    companion object {
        fun meeting(kind: String) = when (kind) {
            "special" -> "Special Board meeting"
            "organizational" -> "Organizational meeting"
            "annual" -> "Annual meeting"
            "budget" -> "Budget meeting"
            "board" -> "Board meeting"
            "governing" -> "Governing document"
            else -> "Meeting"
        }

        /** The documents of the meeting a page is about. A budget meeting has no page. */
        fun of(papers: List<Paper>, held: Held): List<Paper> = papers.filter {
            it.date == held.date && (if (held.kind == "annual") it.kind == "annual" else held.kind == "board" && it.kind in listOf("board", "special", "organizational"))
        }
    }
}

@Serializable
data class Passage(
    val document: String, val title: String, val date: String? = null, val kind: String, val href: String? = null, val page: Int? = null,
    val heading: String? = null, val body: String,
)

@Serializable
data class Search(val found: List<Passage> = emptyList(), val words: Boolean = false)

@Serializable
data class Rule(val slug: String, val name: String, val blurb: String = "")

@Serializable
data class Overview(val title: String, val lead: String, val sections: List<Section> = emptyList()) {
    @Serializable
    data class Brief(val label: String? = null, val title: String, val about: String, val href: String? = null, val link: String? = null)

    @Serializable
    data class Section(val id: String, val title: String, val note: String? = null, val href: String? = null, val link: String? = null, val briefs: List<Brief> = emptyList())
}
