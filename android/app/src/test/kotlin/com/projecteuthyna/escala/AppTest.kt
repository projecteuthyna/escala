package com.projecteuthyna.escala

import com.projecteuthyna.escala.join.SignIn
import com.projecteuthyna.escala.model.Dated
import com.projecteuthyna.escala.model.Day
import com.projecteuthyna.escala.model.Destination
import com.projecteuthyna.escala.model.Held
import com.projecteuthyna.escala.model.Laid
import com.projecteuthyna.escala.model.Look
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.Said
import com.projecteuthyna.escala.model.Service
import com.projecteuthyna.escala.model.Showing
import com.projecteuthyna.escala.model.Tab
import com.projecteuthyna.escala.model.codeIn
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File
import java.time.Instant

/** The people, rooms and units are made up. */
class AppTest {
    private val ada = "11111111-1111-4111-8111-111111111111"

    private fun said(id: Int, by: String, at: Instant, mine: Boolean = false, kind: String = "said", invitedBy: String? = null) =
        Said(id = id, kind = kind, by = by, byName = by, mine = mine, text = "Line $id", at = at, invitedBy = invitedBy)

    private fun laid(messages: List<Said>, newAfter: Int?, now: Instant) = Laid.out(messages, newAfter, now, Day.seattle)

    // How a conversation is laid out

    @Test fun whatOnePersonSaysInARunIsTogether() {
        val noon = Day.moment("2027-01-12")
        val laid = laid(listOf(said(1, "Ada", noon), said(2, "Ada", noon.plusSeconds(60)), said(3, "Ada", noon.plusSeconds(361)), said(4, "Grace", noon.plusSeconds(370))), null, noon)
        assertEquals(listOf("d1", "g1", "g3", "g4"), laid.map { it.key })
        assertEquals(Laid.DayMark(1, "Today"), laid[0])
    }

    @Test fun whatIsNewIsMarkedOnceAndNotAtOnesOwnMessage() {
        val noon = Day.moment("2027-01-12")
        val messages = listOf(said(1, "Ada", noon), said(2, "Me", noon, mine = true), said(3, "Ada", noon), said(4, "Ada", noon))
        assertEquals(listOf("d1", "g1", "g2", "new", "g3"), laid(messages, 1, noon).map { it.key })
    }

    @Test fun thoseWhoJoinAreToldInOneLine() {
        val noon = Day.moment("2027-01-12")
        fun joined(id: Int, who: String, by: String? = null) = said(id, who, noon, kind = "joined", invitedBy = by)
        assertEquals(Laid.Joined(1, "Ada and 2 others joined"), laid(listOf(joined(1, "Ada"), joined(2, "Grace"), joined(3, "Linus")), null, noon).last())
        assertEquals(Laid.Joined(1, "Ada joined, invited by Grace"), laid(listOf(joined(1, "Ada", "Grace")), null, noon).last())
    }

    @Test fun aKindTheAppDoesNotKnowIsPassedOver() {
        val noon = Day.moment("2027-01-12")
        assertEquals(listOf("d2", "g2"), laid(listOf(said(1, "Ada", noon, kind = "danced"), said(2, "Ada", noon)), null, noon).map { it.key })
    }

    // Links

    @Test fun addressesOnTheSiteLeadToTheirPages() {
        fun to(text: String) = Destination.of(if (text.startsWith("/")) "https://insideescala.com$text" else text, "https://insideescala.com")
        assertEquals(Destination.Page(Route.Conversation(ada)), to("https://insideescala.com/messages?c=$ada"))
        assertEquals(Destination.Page(Route.Room(ada)), to("/rooms/$ada"))
        assertEquals(Destination.Governance(Showing.Date("2027-01-12")), to("/governance/meetings/2027-01-12"))
        assertEquals(Destination.Governance(Showing.Date(null)), to("/governance"))
        assertEquals(Destination.Governance(Showing.How), to("/governance/how-it-works"))
        assertEquals(Destination.Governance(Showing.Archive), to("/governance/archive"))
        assertEquals(Destination.OfTab(Tab.Home), to("/"))
        assertEquals(Destination.OfTab(Tab.Living), to("/living-here"))
        assertEquals(Destination.Page(Route.Invite), to("/invite"))
        assertEquals(Destination.Page(Route.Document("declaration", "s4.4")), to("/governance/declaration#s4.4"))
        assertEquals(Destination.Page(Route.Rule("pets", null)), to("/governance/rules/pets"))
        assertEquals(Destination.Page(Route.Role("board")), to("/governance/board"))
        assertEquals(Destination.Page(Route.Story("a-story")), to("/news/a-story"))
        assertEquals(Destination.Invitation("ABCD1234"), to("https://insideescala.com/join/ABCD-1234"))
        for (other in listOf("https://example.com/messages", "/surveys/one", "/admin", "/rooms/not-an-id", "/governance/meetings/soon")) assertNull(other, to(other))
    }

    @Test fun theCodeIsFoundInWhateverWasPasted() {
        assertEquals("ABCD1234EFGH5678", codeIn("Here’s your invitation: https://insideescala.com/join/abcd1234efgh5678?to=x"))
        assertEquals("ABCD1234EFGH", codeIn(" abcd 1234-efgh "))
        assertEquals("", codeIn("  "))
    }

    // What the service says

    @Test fun timesAreReadHoweverManyPlacesTheyHave() {
        val whole = Service.moment("2027-01-12T20:00:00+00:00")!!
        assertEquals(Day.moment("2027-01-12"), whole)
        assertEquals(123_456_700L, java.time.Duration.between(whole, Service.moment("2027-01-12T20:00:00.1234567Z")!!).toNanos())
        assertNull(Service.moment("yesterday"))
    }

    @Test fun facesAreTheOnesOnTheSite() {
        assertEquals("AM", Look.initials("Ada Made-Up"))
        assertEquals("A", Look.initials("ada"))
        assertEquals("?", Look.initials("  "))
        assertEquals(97 % 4, Look.hue("a"))
        assertEquals((97 * 31 + 98) % 4, Look.hue("ab"))
    }

    @Test fun theChallengeIsTheVerifiersHash() {
        // The example in RFC 7636.
        assertEquals("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM", SignIn.challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"))
        assertEquals(43, SignIn.verifier().length)
        assertNotEquals(SignIn.verifier(), SignIn.verifier())
    }

    // Dates

    @Test fun aMeetingStandsWhereTheBuildingsClockSays() {
        val board = Held(date = "2027-01-12", kind = "board", time = "17:00", zoom = true)
        assertEquals(Held.Stage.Before, board.stage(Day.moment("2027-01-11", "23:59")))
        assertEquals(Held.Stage.Today, board.stage(Day.moment("2027-01-12", "19:59")))
        assertEquals(Held.Stage.Over, board.stage(Day.moment("2027-01-12", "20:00")))
        assertEquals("5:00 PM", board.says(Day.moment("2027-01-11")))
        val closes = Held(date = "2027-01-15", kind = "nominations", time = "17:00")
        assertEquals(Held.Stage.Over, closes.stage(Day.moment("2027-01-15", "17:00")))
        assertEquals("Close today at 5:00 PM", closes.says(Day.moment("2027-01-15")))
    }

    @Test fun theRowOfDatesIsTheLastMeetingAndWhatIsToCome() {
        fun held(date: String, kind: String = "board") = Held(date = date, kind = kind, time = "17:00")
        val list = listOf(held("2026-11-17"), held("2026-12-22"), held("2026-12-28", "nominations"), held("2027-01-12"), held("2027-01-26"))
        val now = Day.moment("2027-01-05")
        assertEquals("2027-01-12", Held.next(list, now)?.date)
        assertEquals(listOf("2026-12-22", "2027-01-12", "2027-01-26"), Held.row(list, "2027-01-12", now).map { it.date })
        assertEquals(listOf("2026-11-17", "2026-12-22", "2027-01-12", "2027-01-26"), Held.row(list, "2026-11-17", now).map { it.date })
        assertEquals(listOf("2027-01-12", "2027-01-26"), Held.comingUp(list, now).map { it.date })
        // With nothing to come, Governance opens on the last there was.
        assertEquals("2027-01-26", Held.next(list, Day.moment("2027-02-01"))?.date)
    }

    @Test fun theColorsAreTheSites() {
        // Palette.kt is written from the site's tokens by sync-design.mjs; this fails when the two have parted.
        val android = generateSequence(File("").absoluteFile) { it.parentFile }.first { File(it, "sync-design.mjs").isFile }
        val tokens = File(android, "../src/web/design/tokens.css").readText()
        val palette = File(android, "app/src/main/kotlin/com/projecteuthyna/escala/design/Palette.kt").readText()
        val plain = Regex("""--([a-z0-9-]+):\s*#([0-9a-fA-F]{6})\s*;""").findAll(tokens).associate { it.groupValues[1] to it.groupValues[2].lowercase() }
        assertTrue(plain.size > 20)
        for ((name, hex) in plain) {
            val parts = name.split("-")
            val kotlin = parts[0] + parts.drop(1).joinToString("") { it.replaceFirstChar(Char::uppercase) }
            assertTrue("$name is not $hex in Palette.kt", palette.contains("val $kotlin = Color(0xFF$hex)"))
        }
    }

    @Test fun daysInAStoryAreSaidForTheDayTheyAreRead() {
        val run = Dated(on = "2027-01-05", title = "Painting", until = "2027-01-09")
        assertEquals("January 5 to January 9", run.whenSaid("2027-01-01"))
        assertEquals("Until January 9", run.whenSaid("2027-01-06"))
        assertEquals("Ended January 9", run.whenSaid("2027-01-10"))
        assertEquals("Tomorrow, 5 PM, Wine Cave", Dated(on = "2027-01-07", title = "Wine", time = "5 PM", place = "Wine Cave").detail("2027-01-06"))
        assertEquals("2027-03-14", Day.on("2027-03-13", 1))
        assertEquals("2027-03-15", Day.on("2027-03-14", 1))
        assertFalse(run.isOver("2027-01-09"))
    }
}
