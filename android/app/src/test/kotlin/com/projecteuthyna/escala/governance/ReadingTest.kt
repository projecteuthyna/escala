package com.projecteuthyna.escala.governance

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

/** The pages and documents here are made up. */
class ReadingTest {
    private fun words(block: Block) = block.text.joinToString("") { it.text }

    // The site's own pages

    @Test fun aPagesFirstHeadingIsItsTitle() {
        val page = Block.page("# The Board\n\nFive owners,\nchosen by owners.\n\n## What it does\n\nIt meets.")
        assertEquals("The Board", page.title)
        assertEquals(listOf(Block.Kind.Words, Block.Kind.Heading(2), Block.Kind.Words), page.blocks.map { it.kind })
        assertEquals("Five owners, chosen by owners.", words(page.blocks[0]))
        assertEquals(listOf(0, 1, 2), page.blocks.map { it.id })
    }

    @Test fun listsKeepTheirDepthAndNumbers() {
        val page = Block.page("- One\n  - Under one\n    goes on\n1. First\n2) Second")
        assertEquals(
            listOf(Block.Kind.Item(0, null), Block.Kind.Item(1, null), Block.Kind.Item(0, "1."), Block.Kind.Item(0, "2.")),
            page.blocks.map { it.kind },
        )
        assertEquals("Under one goes on", words(page.blocks[1]))
        assertNull(page.title)
    }

    @Test fun wordsAreStrongSlantedAndLinked() {
        assertEquals(
            listOf(Run("A "), Run("strong", strong = true), Run(" and "), Run("slanted", slanted = true), Run(" word, and "), Run("a link", link = "/governance/bylaws#a-3"), Run(".")),
            said("A **strong** and *slanted* word, and [a link](/governance/bylaws#a-3)."),
        )
        assertEquals(listOf(Run("2 * 3 * 4 and snake_case and a \\ and *")), said("2 * 3 * 4 and snake_case and a \\ and \\*"))
        assertEquals(listOf(Run("Read "), Run("the ", link = "/a"), Run("rules", strong = true, link = "/a")), said("Read [the **rules**](/a)"))
        assertEquals(listOf(Run("Write to "), Run("desk@example.com", link = "mailto:desk@example.com")), said("Write to <mailto:desk@example.com>"))
    }

    // The Association's documents

    @Test fun aDocumentIsReadFromItsForm() {
        val official = Official.of(
            """
            <article data-title="The Bylaws" data-effective="2027-01-12" data-revision="3" data-amended-by="x">
            <section id="a-1" data-kind="article"><h2>Article 1 &mdash; Name</h2>
            <section id="a-1-1"><h3>1.1</h3><p><span class="num">1.1</span> The <strong>name</strong> is <em>made up</em>.</p>
            <p class="note">A note.</p>
            <ol><li><p>First</p><ul><li>Under it</li></ul></li><li>Second</li></ol>
            </section></section>
            <table><thead><tr><th>What</th><th>How much</th></tr></thead><tbody><tr><td>Dues</td><td>&#36;1 &amp; up</td></tr></tbody></table>
            <section id="e-a" data-kind="exhibit"><h2>Exhibit A</h2><p>A <blink>plan</blink>.</p></section>
            </article>
            """.trimIndent(),
            "A rule",
        )
        assertEquals("The Bylaws", official.title)
        assertEquals("In effect January 12, 2027 · Revision 3 · As amended", official.meta)
        assertEquals(listOf(Official.Part("a-1", "Article 1 — Name"), Official.Part("e-a", "Exhibit A")), official.parts)
        assertEquals(
            listOf(
                Block.Kind.Heading(2), Block.Kind.Heading(3), Block.Kind.Words, Block.Kind.Note, Block.Kind.Item(0, "1."), Block.Kind.Item(1, null), Block.Kind.Item(0, "2."),
                Block.Kind.Table(listOf(listOf(listOf(Run("What")), listOf(Run("How much"))), listOf(listOf(Run("Dues")), listOf(Run("$1 & up")))), head = true),
                Block.Kind.Heading(2), Block.Kind.Words,
            ),
            official.blocks.map { it.kind },
        )
        assertEquals(listOf("a-1", "a-1-1", null, null, null, null, null, null, "e-a", null), official.blocks.map { it.anchor })
        assertEquals(listOf(Run("1.1", faint = true), Run(" The "), Run("name", strong = true), Run(" is "), Run("made up", slanted = true), Run(".")), official.blocks[2].text)
        assertEquals("A <blink>plan</blink>.", words(official.blocks.last()))
    }

    @Test fun aDocumentWithNothingSaidOfItKeepsItsFallback() {
        val official = Official.of("<article><p>Only this.</p></article>", "The Declaration")
        assertEquals("The Declaration", official.title)
        assertNull(official.meta)
        assertEquals(emptyList<Official.Part>(), official.parts)
        assertEquals("Only this.", words(official.blocks.single()))
    }
}
