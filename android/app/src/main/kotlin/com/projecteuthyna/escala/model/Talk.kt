package com.projecteuthyna.escala.model

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch
import java.time.Instant
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.time.temporal.ChronoUnit
import java.util.Locale
import java.util.UUID

/** Something written that the service hasn't said it has. */
data class Unsent(val text: String, val failed: Boolean = false, val id: String = UUID.randomUUID().toString())

/**
 * One conversation as it is being read and written in. It is kept while the
 * app is open, so going back to it shows it at once.
 */
class Talk(val id: String) {
    var now by mutableStateOf<Conversation?>(null)
        private set
    var failed by mutableStateOf(false)
        private set
    var gone by mutableStateOf(false)
        private set
    /** The last message read before this visit, where something came after it. */
    var newAfter by mutableStateOf<Int?>(null)
        private set
    var unsent by mutableStateOf(listOf<Unsent>())
    var draft by mutableStateOf("")
    var stale = false
    /** Goes up when the end should be brought into view. */
    var toEnd by mutableIntStateOf(0)
        private set
    /** What was just said by someone else, for a screen reader to say. */
    var heard by mutableStateOf<String?>(null)
        private set
    private var sending = false
    private var asked = 0
    /** It has been opened and not yet read. Whichever look lands first marks what is new. */
    private var opening = false

    private val api get() = "/api/messages/conversations/$id"
    private val service get() = Model.service

    /** Reads it again on opening it, and marks where what is new begins. */
    suspend fun open() {
        newAfter = null
        opening = true
        refresh()
    }

    suspend fun refresh() {
        asked += 1
        val mine = asked
        try {
            var latest: Conversation = service.get(api)
            // Earlier pages on the screen are read again too, since something in them may have been deleted.
            val oldest = now?.messages?.firstOrNull()?.id
            if (!opening && oldest != null) {
                while (latest.more) {
                    val first = latest.messages.firstOrNull()?.id ?: break
                    if (first <= oldest) break
                    val page: Conversation = service.get("$api?before=$first")
                    latest = latest.copy(messages = page.messages + latest.messages, more = page.more)
                }
                // No more than was there, so what is on the screen stays where it is.
                if (latest.messages.any { it.id < oldest }) latest = latest.copy(messages = latest.messages.filter { it.id >= oldest }, more = true)
            }
            // A later look has already said more.
            if (mine != asked) return
            val last = now?.messages?.lastOrNull()?.id ?: 0
            if (opening && latest.messages.any { it.kind == "said" && !it.mine && it.id > latest.readTo }) newAfter = latest.readTo
            if (!opening && Model.reading == id) {
                latest.messages.lastOrNull { it.kind == "said" && !it.mine && it.id > last }?.let { heard = "${it.byName}: ${it.text}" }
            }
            now = latest
            opening = false
            failed = false
            stale = false
            read()
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (error: Exception) {
            if (mine != asked) return
            Model.heard(error)
            if (error.status == 404) gone = true else failed = true
        }
    }

    /** What is on the screen has been read. */
    private suspend fun read() {
        val now = now ?: return
        val last = now.messages.lastOrNull()?.id ?: return
        if (Model.reading != id || !Model.active || last <= now.readTo) return
        attempt { service.post("$api/read", "to" to last) } ?: return
        this.now?.let { if (it.readTo < last) this.now = it.copy(readTo = last) }
        Model.phone.clear(id)
        Model.refreshList()
    }

    suspend fun earlier() {
        val first = now?.messages?.firstOrNull()?.id ?: return
        if (now?.more != true) return
        val page: Conversation = attempt { service.get<Conversation>("$api?before=$first") } ?: return
        val still = now ?: return
        if (still.messages.firstOrNull()?.id != first) return
        now = still.copy(messages = page.messages + still.messages, more = page.more)
    }

    // Writing

    fun send() {
        val text = written(draft) ?: return
        draft = ""
        newAfter = null
        unsent = unsent + Unsent(text)
        toEnd += 1
        Model.scope.launch { deliver() }
    }

    fun again(one: Unsent) {
        unsent = unsent.map { if (it.id == one.id) it.copy(failed = false) else it }
        Model.scope.launch { deliver() }
    }

    /** Sends what is waiting, one at a time and in the order it was written. */
    private suspend fun deliver() {
        if (sending) return
        sending = true
        try {
            while (true) {
                val one = unsent.firstOrNull { !it.failed } ?: break
                val before = now?.messages?.lastOrNull()?.id ?: 0
                var went = false
                try {
                    service.post("$api/messages", "text" to one.text)
                    went = true
                } catch (error: Trouble) {
                    if (error.unreachable) {
                        // It may have arrived with only the answer lost, and must not be said twice.
                        refresh()
                        went = !failed && now?.messages?.any { it.id > before && it.mine && it.text == one.text } == true
                    } else Model.heard(error)
                }
                if (went) {
                    refresh()
                    unsent = unsent.filter { it.id != one.id }
                    toEnd += 1
                    Model.refreshList()
                } else {
                    unsent = unsent.map { it.copy(failed = true) }
                }
            }
        } finally {
            sending = false
        }
    }

    suspend fun delete(said: Said): Boolean {
        try { service.post("$api/messages/${said.id}/delete") } catch (error: Trouble) { if (error.status != 404) return false }
        now = now?.let { it.copy(messages = it.messages.filter { each -> each.id != said.id }) }
        Model.refreshList()
        return true
    }

    suspend fun report(said: Said): Boolean = attempt { service.post("$api/messages/${said.id}/report") } != null

    suspend fun mute(on: Boolean): Boolean {
        attempt { service.post("$api/mute", "on" to on) } ?: return false
        now = now?.copy(muted = on)
        Model.refreshList()
        return true
    }
}

/** A conversation as it is laid out to be read. */
sealed interface Laid {
    val key: String

    data class DayMark(val id: Int, val label: String) : Laid { override val key get() = "d$id" }
    data object New : Laid { override val key get() = "new" }
    data class Joined(val id: Int, val text: String) : Laid { override val key get() = "j$id" }
    data class Group(val said: List<Said>) : Laid { override val key get() = "g${said[0].id}" }

    companion object {
        /**
         * A mark at each new day, one where what is new begins, the people who
         * joined one after another told in one line, and what one person said
         * in a run gathered under their name.
         */
        fun out(messages: List<Said>, newAfter: Int?, now: Instant = Instant.now(), zone: ZoneId = ZoneId.systemDefault()): List<Laid> {
            val laid = mutableListOf<Laid>()
            var day: java.time.LocalDate? = null
            var marked = false
            var joining = listOf<String>()
            for (said in messages) {
                if (said.kind != "said" && said.kind != "joined") continue
                var broke = false
                val its = said.at.atZone(zone).toLocalDate()
                if (its != day) {
                    day = its
                    laid += DayMark(said.id, dayLabel(said.at, now, zone))
                    broke = true
                }
                if (!marked && newAfter != null && said.id > newAfter && said.kind == "said" && !said.mine) {
                    marked = true
                    laid += New
                    broke = true
                }
                val last = laid.lastOrNull()
                if (said.kind == "joined") {
                    if (!broke && joining.isNotEmpty() && said.invitedBy == null && last is Joined) {
                        joining = joining + said.byName
                        laid[laid.size - 1] = Joined(last.id, joinedText(joining))
                    } else {
                        joining = if (said.invitedBy == null) listOf(said.byName) else emptyList()
                        laid += Joined(said.id, joinedText(listOf(said.byName), said.invitedBy))
                    }
                    continue
                }
                joining = emptyList()
                if (!broke && last is Group && last.said[0].by == said.by && ChronoUnit.SECONDS.between(last.said.last().at, said.at) < 5 * 60) {
                    laid[laid.size - 1] = Group(last.said + said)
                } else {
                    laid += Group(listOf(said))
                }
            }
            return laid
        }

        fun joinedText(names: List<String>, invitedBy: String? = null): String {
            val who = when (names.size) { 1 -> names[0]; 2 -> "${names[0]} and ${names[1]}"; else -> "${names[0]} and ${names.size - 1} others" }
            return "$who joined" + if (names.size == 1) invitedBy?.let { ", invited by $it" } ?: "" else ""
        }

        private fun said(at: Instant, zone: ZoneId, pattern: String) = at.atZone(zone).format(DateTimeFormatter.ofPattern(pattern, Locale.US))

        fun dayLabel(at: Instant, now: Instant = Instant.now(), zone: ZoneId = ZoneId.systemDefault()): String {
            val its = at.atZone(zone).toLocalDate()
            val today = now.atZone(zone).toLocalDate()
            return when (its) { today -> "Today"; today.minusDays(1) -> "Yesterday"; else -> said(at, zone, "EEEE, MMMM d") }
        }

        /** A time of day, as '5:12 PM'. */
        fun hour(at: Instant, zone: ZoneId = ZoneId.systemDefault()) = said(at, zone, "h:mm a")

        /** When a conversation was last spoken in, as short as it can be said. */
        fun listWhen(at: Instant, now: Instant = Instant.now(), zone: ZoneId = ZoneId.systemDefault()): String {
            val its = at.atZone(zone).toLocalDate()
            val today = now.atZone(zone).toLocalDate()
            return when {
                its == today -> hour(at, zone)
                its == today.minusDays(1) -> "Yesterday"
                !its.isBefore(today.minusDays(6)) -> said(at, zone, "EEE")
                else -> said(at, zone, "MMM d")
            }
        }
    }
}
