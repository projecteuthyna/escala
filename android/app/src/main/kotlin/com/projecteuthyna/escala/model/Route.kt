package com.projecteuthyna.escala.model

import java.net.URI
import java.net.URLDecoder

/** The apps, and the home page, which the word mark leads to. */
enum class Tab { Home, News, Living, Messages, Governance }

/**
 * What Governance has open under its band: a date, how it works, or the
 * archive. With no date named it is the next one there is.
 */
sealed interface Showing {
    data class Date(val day: String?) : Showing
    data object How : Showing
    data object Archive : Showing
}

/** A page there is to open from another, a notification or a link. */
sealed interface Route {
    data class Conversation(val id: String) : Route
    data class Room(val id: String) : Route
    data class Neighbor(val id: String) : Route
    data class Story(val slug: String) : Route
    data class Role(val slug: String) : Route
    data class Document(val slug: String, val at: String? = null) : Route
    data object Rules : Route
    data class Rule(val slug: String, val at: String? = null) : Route
    data object Account : Route
    data object Profile : Route
    data object Invite : Route

    val tab: Tab?
        get() = when (this) {
            is Conversation, is Room, is Neighbor -> Tab.Messages
            is Story -> Tab.News
            Account, Profile, Invite -> null
            else -> Tab.Governance
        }
}

/** Where an address on the site leads in the app. */
sealed interface Destination {
    data class OfTab(val tab: Tab) : Destination
    data class Page(val route: Route) : Destination
    data class Governance(val showing: Showing) : Destination
    data class Invitation(val code: String) : Destination

    companion object {
        val roles = listOf("your-part", "association", "board", "management-company")
        private val id = Regex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")
        private val name = Regex("[a-z0-9-]{1,120}")
        private val day = Regex("\\d{4}-\\d\\d-\\d\\d")

        fun isID(text: String) = id.matches(text)
        fun isName(text: String) = name.matches(text)

        /** Nothing, for an address the app has no page for, which opens on the web. */
        fun of(address: String, site: String): Destination? {
            val url = try { URI(address) } catch (_: Exception) { return null }
            val host = url.host
            if (host != null && host != URI(site).host && host != "insideescala.com" && host != "www.insideescala.com") return null
            val query = url.rawQuery.orEmpty().split("&").filter { it.isNotEmpty() }.associate {
                val (key, value) = (it.split("=", limit = 2) + "").take(2)
                key to URLDecoder.decode(value, "UTF-8")
            }
            return of(url.path.orEmpty(), query, url.fragment)
        }

        fun of(path: String, query: Map<String, String> = emptyMap(), fragment: String? = null): Destination? {
            val parts = path.split("/").filter { it.isNotEmpty() }
            val second = parts.getOrNull(1)
            return when {
                parts.isEmpty() -> OfTab(Tab.Home)
                parts.size == 1 -> when (parts[0]) {
                    "living-here" -> OfTab(Tab.Living)
                    "account" -> Page(Route.Account)
                    "invite" -> Page(Route.Invite)
                    "messages" -> query["c"]?.takeIf(::isID)?.let { Page(Route.Conversation(it.lowercase())) } ?: OfTab(Tab.Messages)
                    "news" -> OfTab(Tab.News)
                    "governance" -> Governance(Showing.Date(null))
                    else -> null
                }
                parts.size == 2 && parts[0] == "rooms" && isID(second!!) -> Page(Route.Room(second.lowercase()))
                parts.size == 2 && parts[0] == "neighbors" && isID(second!!) -> Page(Route.Neighbor(second.lowercase()))
                parts.size == 2 && parts[0] == "join" -> Invitation(codeIn(second!!))
                parts.size == 2 && parts[0] == "news" && isName(second!!) -> Page(Route.Story(second))
                parts.size == 2 && parts[0] == "governance" -> when (second) {
                    "how-it-works" -> Governance(Showing.How)
                    "archive" -> Governance(Showing.Archive)
                    "rules" -> Page(Route.Rules)
                    "declaration", "bylaws" -> Page(Route.Document(second, fragment))
                    in roles -> Page(Route.Role(second!!))
                    else -> null
                }
                parts.size == 3 && parts[0] == "governance" && second == "meetings" && day.matches(parts[2]) -> Governance(Showing.Date(parts[2]))
                parts.size == 3 && parts[0] == "governance" && second == "rules" && isName(parts[2]) -> Page(Route.Rule(parts[2], fragment))
                else -> null
            }
        }
    }
}

/**
 * The invitation code in what someone typed or pasted: a link, the message a
 * link came in, or the code itself, however it was spaced.
 */
fun codeIn(written: String): String {
    val link = Regex("(?i)/join/([^\\s/?#]+)").find(written)?.groupValues?.get(1)
    return (link ?: written).filter { it.code < 128 && it.isLetterOrDigit() }.uppercase().take(32)
}

/** What to say when an invitation didn't let someone in. */
fun refused(status: Int): String = when (status) {
    400 -> "That invitation code didn’t match. Check it and try again."
    410 -> "That invitation can’t be used anymore."
    429 -> "That’s too many tries. Try again later."
    else -> "Something went wrong. Try again in a moment."
}
