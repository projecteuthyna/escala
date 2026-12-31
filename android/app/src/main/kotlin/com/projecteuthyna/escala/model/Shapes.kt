package com.projecteuthyna.escala.model

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import java.time.Instant

// What the service answers with, as the app reads it. A field an older app
// doesn't know of is passed over, and so is a kind it can't show.

@Serializable
data class Me(val id: String? = null, val name: String, val email: String, val messages: Boolean, val member: Boolean, val news: Boolean? = null)

@Serializable
data class Person(val id: String, val name: String)

@Serializable
data class Listed(
    val id: String,
    val kind: String,
    val name: String = "",
    val purpose: String = "",
    val people: Int = 0,
    val with: Person? = null,
    val lastText: String? = null,
    val lastBy: String? = null,
    val lastMine: Boolean = false,
    @Serializable(with = MomentSerializer::class) val lastAt: Instant,
    val unread: Int = 0,
    val muted: Boolean = false,
) {
    val isRoom get() = kind == "room"
    val title get() = if (isRoom) name else with?.name ?: "A neighbor"
    /** Whose letters and color stand for it. */
    val face get() = with?.id ?: id
    val line: String
        get() {
            if (lastText.isNullOrEmpty()) return if (isRoom) purpose.ifEmpty { peopleCount(people) } else "Not started yet"
            val by = if (lastMine) "You: " else if (isRoom) lastBy?.let { "${firstName(it)}: " } ?: "" else ""
            return by + lastText
        }
}

@Serializable
data class Invited(val id: String, val name: String, val purpose: String = "", val people: Int = 0, val invitedBy: String = "")

@Serializable
data class Listing(val me: Person, val conversations: List<Listed> = emptyList(), val invitations: List<Invited> = emptyList())

@Serializable
data class Member(val id: String, val name: String, val role: String = "")

@Serializable
data class Said(
    val id: Int,
    val kind: String,
    val by: String = "",
    val byName: String = "",
    val mine: Boolean = false,
    val text: String = "",
    @Serializable(with = MomentSerializer::class) val at: Instant,
    val invitedBy: String? = null,
)

@Serializable
data class Conversation(
    val id: String,
    val kind: String,
    val name: String = "",
    val purpose: String = "",
    val open: Boolean = false,
    val role: String = "",
    val with: Person? = null,
    val people: List<Member> = emptyList(),
    val messages: List<Said> = emptyList(),
    val readTo: Int = 0,
    val more: Boolean = false,
    val away: Boolean = false,
    val muted: Boolean = false,
) {
    val isRoom get() = kind == "room"
    val title get() = if (isRoom) name else with?.name ?: "A neighbor"
    val face get() = with?.id ?: id
}

@Serializable
data class FoundRoom(val id: String, val name: String, val purpose: String = "", val people: Int = 0)

@Serializable
data class FoundPerson(val id: String, val name: String, val unit: String = "")

@Serializable
data class Found(val people: List<FoundPerson> = emptyList(), val rooms: List<FoundRoom> = emptyList())

@Serializable
data class Neighbor(
    val id: String, val name: String, val unit: String = "", val email: String = "", val phone: String = "", val about: String = "",
    val blocked: Boolean = false, val rooms: List<FoundRoom> = emptyList(),
)

@Serializable
data class RoomPage(
    val id: String, val name: String, val purpose: String = "", val open: Boolean = false, val count: Int = 0, val role: String = "",
    val invitedBy: String? = null, val people: List<Member> = emptyList(), val standing: Boolean = false,
)

@Serializable
data class Started(val id: String)

/** A room the site keeps, and whether whoever is here is in it. */
@Serializable
data class StandingRoom(val id: String, val name: String, val purpose: String = "", @SerialName("in") val isIn: Boolean = false)

@Serializable
data class Count(val count: Int)

@Serializable
data class Profile(val name: String = "", val unit: String = "", val email: String = "", val phone: String = "", val about: String = "")

@Serializable
data class Wants(val messages: Boolean, val news: Boolean, val governance: Boolean)

@Serializable
data class SignUpLink(val code: String, val name: String = "", val named: Boolean = false, val joined: Int = 0)

@Serializable
data class Standing(val standing: String, val by: String? = null)

/** A message a phone was told of, as the service says it to whoever it is for. */
@Serializable
data class Noticed(val id: Int, val conversation: String, val kind: String, val room: String = "", val by: String, val byName: String, val text: String)

/** A message there is still a notice of. */
@Serializable
data class Waiting(val id: Int, val conversation: String)

/** Something else a phone was told of, and the page it is about. */
@Serializable
data class Announced(val kind: String, val title: String, val text: String, val path: String)

fun peopleCount(n: Int) = if (n == 1) "1 person" else "$n people"
fun firstName(name: String) = name.split(" ").firstOrNull { it.isNotEmpty() } ?: name
/** Nothing, where there is only space. */
fun written(text: String): String? = text.trim().ifEmpty { null }

/**
 * How a person or a room is drawn where there is no picture: letters, and one
 * of four colors, always the same for the same one and the same as on the site.
 */
object Look {
    fun initials(name: String): String {
        val words = name.split(Regex("\\s+")).mapNotNull { word -> word.firstOrNull { it.isLetterOrDigit() } }
        val first = words.firstOrNull() ?: return "?"
        return if (words.size > 1) "$first${words.last()}".uppercase() else first.toString().uppercase()
    }

    /** Verdigris, cobalt, charcoal or amber. */
    fun hue(id: String): Int = id.fold(0) { sum, each -> (sum * 31 + each.code) % 9973 } % 4

    private val grounds = longArrayOf(0xFF1a5255, 0xFF16307a, 0xFF62676f, 0xFFb06f22)
    fun ground(id: String): Long = grounds[hue(id)]
    fun letters(id: String): Long = if (hue(id) == 3) 0xFF141518 else 0xFFfdfdfb
}

/** What goes with an invitation when it is sent, and where it leads. */
object Invite {
    const val says = "Come join me on Inside Escala. It’s a place for neighbors to get to know each other, swap recommendations, and hear what’s going on in the building. Here’s your invitation:"
    fun address(link: SignUpLink): String = Model.service.address("/join/${link.code}")
}
