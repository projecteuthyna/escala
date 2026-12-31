package com.projecteuthyna.escala.news

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.design.Arriving
import com.projecteuthyna.escala.design.Band
import com.projecteuthyna.escala.design.FeedbackLine
import com.projecteuthyna.escala.design.Foot
import com.projecteuthyna.escala.design.Front
import com.projecteuthyna.escala.design.Glyph
import com.projecteuthyna.escala.design.Opening
import com.projecteuthyna.escala.design.PageUnder
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.Rule
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.glyphGround
import com.projecteuthyna.escala.home.Seen
import com.projecteuthyna.escala.model.Day
import com.projecteuthyna.escala.model.Headline
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Route
import com.projecteuthyna.escala.model.attempt
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch

/** The stories, and which of them were new when the app was opened: those stay marked for this visit. */
private data class News(val stories: List<Headline>, val fresh: Set<String>)

private val seen = Seen<News>()

/** The building's news, the newest first. */
@Composable
fun NewsTab() {
    var news by remember { mutableStateOf(seen.last) }
    var failed by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    suspend fun arrive() {
        try {
            val now: List<Headline> = Model.service.get("/api/news")
            news = News(now, news?.fresh.orEmpty() + now.filter { it.new }.map { it.slug }).also { seen.last = it }
            failed = false
            if (attempt { Model.service.post("/api/news/opened") } != null) Model.newsIsNew = false
        } catch (stopped: CancellationException) {
            throw stopped
        } catch (error: Exception) {
            failed = news == null
            Model.heard(error)
        }
    }
    LaunchedEffect(Unit) { arrive() }

    Front(refresh = { arrive() }) {
        Band("News")
        val shown = news
        if (shown == null) Arriving(failed, "News") { scope.launch { arrive() } }
        else {
            Stories(shown)
            FeedbackLine("/news")
            Foot()
        }
    }
}

@Composable
private fun Stories(news: News) {
    val today = Day.today()
    if (news.stories.isEmpty()) {
        PageUnder {
            Opening(
                "The building’s news is coming here.",
                say = "Notices from management will appear here, along with reports on what’s before the Board, news from the committees, and events in the building.",
            )
        }
    } else {
        Column(Modifier.fillMaxWidth().padding(bottom = 16.dp)) {
            news.stories.forEachIndexed { at, story ->
                if (at > 0) Rule(Modifier.padding(horizontal = 16.dp))
                StoryRow(story, story.slug in news.fresh, today) { Model.go(Route.Story(story.slug)) }
            }
        }
    }
}

@Composable
private fun StoryRow(story: Headline, fresh: Boolean, today: String, open: () -> Unit) {
    Row(
        Modifier.fillMaxWidth().clickable(role = Role.Button, onClick = open).semantics(mergeDescendants = true) {}.padding(horizontal = 16.dp, vertical = 32.dp),
        horizontalArrangement = Arrangement.spacedBy(16.dp), verticalAlignment = Alignment.Top,
    ) {
        Box(Modifier.size(44.dp).background(Palette.glyphGround, CircleShape), contentAlignment = Alignment.Center) { Glyph(story.glyphName, 22.dp, Palette.cobalt700) }
        Column(Modifier.weight(1f)) {
            Row(Modifier.padding(bottom = 4.dp), horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                if (fresh) {
                    Text(
                        "New", Modifier.background(Palette.highlight, CircleShape).padding(horizontal = 8.dp, vertical = 1.dp),
                        color = Palette.highlightOn, style = Type.sans(12, FontWeight.Medium),
                    )
                }
                Text(story.whenSaid(today), color = Palette.textMuted, style = Type.small)
            }
            Text(story.headline, color = Palette.textStrong, style = Type.serif(28, height = 1.2f))
            story.line?.let { Text(it, Modifier.padding(top = 12.dp), color = Palette.textBody, style = Type.serif(18, height = 1.4f)) }
            if (story.listed.isNotEmpty()) Text(story.listed.joinToString("   "), Modifier.padding(top = 12.dp), color = Palette.textLink, style = Type.row)
            else if (story.letter) Text("Read the letter", Modifier.padding(top = 12.dp), color = Palette.textLink, style = Type.rowStrong)
        }
    }
}
