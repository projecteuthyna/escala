package com.projecteuthyna.escala.governance

import com.projecteuthyna.escala.model.Day
import com.projecteuthyna.escala.model.written

/** A stretch of words said one way: plainly, strongly, slanted, faintly, or as a link to follow. */
data class Run(val text: String, val strong: Boolean = false, val slanted: Boolean = false, val faint: Boolean = false, val link: String? = null)

/**
 * A piece of a page that is read: the site's own pages, kept as Markdown, and
 * the Association's documents, kept as HTML in a small form. Both are turned
 * into these, and drawn by the app itself.
 */
data class Block(
    val id: Int,
    val kind: Kind,
    val text: List<Run> = emptyList(),
    /** What it can be gone to by. */
    val anchor: String? = null,
) {
    sealed interface Kind {
        data class Heading(val level: Int) : Kind
        data object Words : Kind
        data object Note : Kind
        /** An item of a list, how deep it is, and its number where the list has them. */
        data class Item(val depth: Int, val number: String?) : Kind
        data class Table(val rows: List<List<List<Run>>>, val head: Boolean) : Kind
    }

    /** A page of the site's own, and its title, which is its first heading. */
    data class Page(val title: String?, val blocks: List<Block>)

    companion object {
        private val heading = Regex("""(#{1,5})\s+(.+)""")
        private val item = Regex("""(?:[-*+]|(\d+)[.)])\s+(.+)""")

        fun page(markdown: String): Page {
            var title: String? = null
            val blocks = mutableListOf<Block>()
            val words = mutableListOf<String>()
            fun add(kind: Kind, text: String) { blocks += Block(blocks.size, kind, said(text)) }
            fun end() {
                if (words.isNotEmpty()) add(Kind.Words, words.joinToString(" "))
                words.clear()
            }
            for (raw in markdown.split("\n")) {
                val line = raw.trim()
                val head = heading.matchEntire(line)
                val listed = if (head == null) item.matchEntire(line) else null
                when {
                    line.isEmpty() -> end()
                    head != null -> {
                        end()
                        val level = head.groupValues[1].length
                        if (level == 1 && blocks.isEmpty() && title == null) title = head.groupValues[2] else add(Kind.Heading(level), head.groupValues[2])
                    }
                    listed != null -> {
                        end()
                        add(Kind.Item(raw.takeWhile { it == ' ' }.length / 2, listed.groups[1]?.let { "${it.value}." }), listed.groupValues[2])
                    }
                    // A line set in under an item goes on with it.
                    words.isEmpty() && raw.startsWith(" ") && blocks.lastOrNull()?.kind is Kind.Item ->
                        blocks[blocks.lastIndex] = blocks.last().let { it.copy(text = it.text + said(" $line")) }
                    else -> words += line
                }
            }
            end()
            return Page(title, blocks)
        }
    }
}

private val bare = Regex("""<((?:https?://|mailto:)[^>\s]+)>""")

/** A line of Markdown as runs: its strong and slanted words, its links, and what is marked as written exactly. */
fun said(text: String, strong: Boolean = false, slanted: Boolean = false, link: String? = null): List<Run> {
    val runs = mutableListOf<Run>()
    val plain = StringBuilder()
    fun flush() {
        if (plain.isNotEmpty()) runs += Run(plain.toString(), strong, slanted, link = link)
        plain.clear()
    }
    var at = 0
    while (at < text.length) {
        val one = text[at]
        when {
            one == '\\' && at + 1 < text.length && !text[at + 1].isLetterOrDigit() && !text[at + 1].isWhitespace() -> { plain.append(text[at + 1]); at += 2 }
            one == '`' -> {
                val end = text.indexOf('`', at + 1)
                if (end > at) { plain.append(text, at + 1, end); at = end + 1 } else { plain.append(one); at++ }
            }
            one == '<' -> {
                val found = bare.matchAt(text, at)
                if (found != null) {
                    flush()
                    val address = found.groupValues[1]
                    runs += Run(address.removePrefix("mailto:"), strong, slanted, link = address)
                    at = found.range.last + 1
                } else { plain.append(one); at++ }
            }
            one == '[' -> {
                val found = linkAt(text, at)
                if (found != null) {
                    flush()
                    runs += said(found.first, strong, slanted, found.second)
                    at = found.third
                } else { plain.append(one); at++ }
            }
            one == '*' || one == '_' -> {
                val two = at + 1 < text.length && text[at + 1] == one
                val mark = if (two) "$one$one" else "$one"
                val end = closing(text, at, mark)
                if (end < 0) { plain.append(mark); at += mark.length } else {
                    flush()
                    runs += said(text.substring(at + mark.length, end), strong || two, slanted || !two, link)
                    at = end + mark.length
                }
            }
            else -> { plain.append(one); at++ }
        }
    }
    flush()
    return runs
}

/** A link that starts here: its words, where it leads, and where it ends. */
private fun linkAt(text: String, at: Int): Triple<String, String, Int>? {
    var deep = 0
    var close = -1
    var i = at
    while (i < text.length) {
        if (text[i] == '\\') { i += 2; continue }
        if (text[i] == '[') deep++
        if (text[i] == ']' && --deep == 0) { close = i; break }
        i++
    }
    if (close < 0 || close + 1 >= text.length || text[close + 1] != '(') return null
    val end = text.indexOf(')', close + 2)
    if (end < 0) return null
    val address = text.substring(close + 2, end).trim().substringBefore(" ").removeSurrounding("<", ">")
    if (address.isEmpty()) return null
    return Triple(text.substring(at + 1, close), address, end + 1)
}

/** Where the mark that opens at `at` closes, or -1 where it is only a mark. */
private fun closing(text: String, at: Int, mark: String): Int {
    val one = mark[0]
    val from = at + mark.length
    if (from >= text.length || text[from].isWhitespace()) return -1
    if (one == '_' && at > 0 && text[at - 1].isLetterOrDigit()) return -1
    var i = from + 1
    while (i < text.length) {
        if (text[i] == '\\') { i += 2; continue }
        if (text[i] == one) {
            val pair = i + 1 < text.length && text[i + 1] == one
            // A pair inside a single mark belongs to the strong words within it.
            if (mark.length == 1 && pair) { i += 2; continue }
            if ((mark.length == 1 || pair) && !text[i - 1].isWhitespace()) {
                val after = i + mark.length
                if (one != '_' || after >= text.length || !text[after].isLetterOrDigit()) return i
            }
        }
        i++
    }
    return -1
}

/** Runs without the space before the first word and after the last. */
internal fun trimmed(runs: List<Run>): List<Run> {
    val kept = runs.toMutableList()
    while (kept.isNotEmpty()) {
        val last = kept.last().let { it.copy(text = it.text.trimEnd { each -> each.isWhitespace() || each == '\u00a0' }) }
        if (last.text.isEmpty()) kept.removeAt(kept.lastIndex) else { kept[kept.lastIndex] = last; break }
    }
    while (kept.isNotEmpty()) {
        val first = kept.first().let { it.copy(text = it.text.trimStart { each -> each.isWhitespace() || each == '\u00a0' }) }
        if (first.text.isEmpty()) kept.removeAt(0) else { kept[0] = first; break }
    }
    return kept
}

/** An Association document as it is shown. */
data class Official(
    val title: String,
    /** When it took effect and which revision it is, where the document says. */
    val meta: String?,
    val blocks: List<Block>,
    /** Its articles and exhibits, for a document that has them. */
    val parts: List<Part>,
) {
    data class Part(val id: String, val label: String)

    companion object {
        private val tag = Regex("""<(/?)([a-zA-Z][a-zA-Z0-9]*)((?:\s+[a-zA-Z][a-zA-Z0-9-]*(?:\s*=\s*"[^"]*")?)*)\s*>""")
        private val attribute = Regex("""([a-zA-Z][a-zA-Z0-9-]*)(?:\s*=\s*"([^"]*)")?""")
        private val entity = Regex("""&(?:#(\d{1,7})|#x([0-9a-fA-F]{1,6})|([a-zA-Z]+));""")
        private val space = Regex("""[\s\u00a0]+""")
        private val day = Regex("""\d{4}-\d\d-\d\d""")
        private val named = mapOf(
            "amp" to "&", "lt" to "<", "gt" to ">", "quot" to "\"", "apos" to "'", "nbsp" to "\u00a0", "rsquo" to "’", "lsquo" to "‘",
            "rdquo" to "”", "ldquo" to "“", "mdash" to "—", "ndash" to "–",
        )

        /** Words with what stands for a character in them turned into it. */
        fun plain(kept: String): String {
            if (!kept.contains('&')) return kept
            return entity.replace(kept) { found ->
                val name = found.groups[3]?.value
                if (name != null) return@replace named[name] ?: found.value
                val code = found.groups[1]?.value?.toIntOrNull() ?: found.groups[2]?.value?.toIntOrNull(16)
                if (code != null && Character.isValidCodePoint(code) && code !in 0xD800..0xDFFF) String(Character.toChars(code)) else found.value
            }
        }

        private fun attributes(kept: String): Map<String, String> =
            attribute.findAll(kept).associate { it.groupValues[1].lowercase() to (it.groups[2]?.let { said -> plain(said.value) } ?: "") }

        fun of(html: String, fallback: String): Official {
            var title = fallback
            var meta: String? = null
            val blocks = mutableListOf<Block>()
            val parts = mutableListOf<Part>()
            val kinds = mutableListOf<String>()
            val lists = mutableListOf<Int?>()
            var anchor: String? = null
            var part: String? = null
            var text = mutableListOf<Run>()
            var kind: Block.Kind? = null
            var strong = false
            var slanted = false
            var numbered = false
            var rows = mutableListOf<MutableList<List<Run>>>()
            var hasHead = false

            fun end() {
                val now = trimmed(text)
                text = mutableListOf()
                val its = kind ?: return
                kind = null
                if (now.isEmpty()) return
                blocks += Block(blocks.size, its, now, anchor)
                anchor = null
                val id = part
                if (its == Block.Kind.Heading(2) && id != null) {
                    parts += Part(id, now.joinToString("") { it.text })
                    part = null
                }
            }
            fun item(): Block.Kind = Block.Kind.Item((lists.size - 1).coerceAtLeast(0), lists.lastOrNull()?.let { "$it." })
            fun say(kept: String) {
                val words = space.replace(plain(kept), " ")
                if (words.isEmpty()) return
                if (kind == null && words == " ") return
                if (kind == null) kind = Block.Kind.Words
                val run = if (text.isEmpty()) words.trimStart(' ') else words
                if (run.isNotEmpty()) text.add(Run(run, strong, slanted, numbered))
            }

            var rest = 0
            while (true) {
                val found = tag.find(html, rest) ?: break
                say(html.substring(rest, found.range.first))
                rest = found.range.last + 1
                val closing = found.groupValues[1] == "/"
                val name = found.groupValues[2].lowercase()
                val said = if (closing) emptyMap() else attributes(found.groupValues[3])
                when (name) {
                    "article" ->
                        if (!closing) {
                            title = said["data-title"]?.let(::written) ?: title
                            val effective = said["data-effective"]?.takeIf { day.matches(it) }?.let { "In effect ${Day.full(it)}" }
                            val lines = listOfNotNull(effective, said["data-revision"]?.let(::written)?.let { "Revision $it" }, "As amended".takeIf { "data-amended-by" in said })
                            meta = lines.ifEmpty { null }?.joinToString(" · ")
                        } else end()
                    "section" -> {
                        end()
                        if (closing) kinds.removeLastOrNull() else {
                            kinds += said["data-kind"].orEmpty()
                            anchor = said["id"] ?: anchor
                            if (kinds.last() in listOf("article", "exhibit")) said["id"]?.let { part = it }
                        }
                    }
                    "h2", "h3", "h4", "h5" -> {
                        end()
                        if (!closing) kind = Block.Kind.Heading(name.drop(1).toInt())
                    }
                    "p" -> {
                        // The first paragraph of an item is the item's own.
                        if (lists.isNotEmpty() && !closing && kind is Block.Kind.Item && text.isEmpty()) continue
                        end()
                        if (!closing) kind = if (said["class"] == "note") Block.Kind.Note else Block.Kind.Words
                    }
                    "ul", "ol" -> {
                        end()
                        if (closing) lists.removeLastOrNull() else lists += if (name == "ol") 0 else null
                    }
                    "li" -> {
                        end()
                        if (!closing) {
                            lists.lastOrNull()?.let { lists[lists.lastIndex] = it + 1 }
                            kind = item()
                        }
                    }
                    "table" -> {
                        end()
                        if (closing && rows.isNotEmpty()) {
                            blocks += Block(blocks.size, Block.Kind.Table(rows, hasHead), anchor = anchor)
                            anchor = null
                        }
                        rows = mutableListOf()
                        hasHead = false
                    }
                    "tr" -> if (!closing) rows.add(mutableListOf())
                    "th", "td" ->
                        if (closing) {
                            rows.lastOrNull()?.add(trimmed(text))
                            text = mutableListOf()
                            kind = null
                        } else {
                            if (name == "th" && rows.size == 1) hasHead = true
                            kind = Block.Kind.Words
                        }
                    "strong", "b" -> strong = !closing
                    "em", "i" -> slanted = !closing
                    "span" -> numbered = !closing && said["class"] == "num"
                    "thead", "tbody" -> {}
                    // Anything outside the documents' form is shown as text.
                    else -> say(found.value)
                }
            }
            say(html.substring(rest))
            end()
            return Official(title, meta, blocks, parts)
        }
    }
}
