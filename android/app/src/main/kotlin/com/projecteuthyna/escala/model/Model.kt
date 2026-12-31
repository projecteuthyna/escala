package com.projecteuthyna.escala.model

import android.content.Context
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.projecteuthyna.escala.BuildConfig
import com.projecteuthyna.escala.phone.Phone
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.MainScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.suspendCancellableCoroutine
import java.net.HttpURLConnection
import kotlin.concurrent.thread
import kotlin.coroutines.resume

/** Who is here, where they are in the app, and what every page shares. */
object Model {
    enum class Where { Out, Arriving, Unreached, Uninvited, Here, Outdated }

    val scope: CoroutineScope = MainScope()
    lateinit var app: Context
        private set

    var standing by mutableStateOf(Where.Arriving)
        private set
    var me by mutableStateOf<Me?>(null)
        private set
    var service = Service(BuildConfig.SITE)
        private set
    var tab by mutableStateOf(Tab.Home)
    var governing by mutableStateOf<Showing>(Showing.Date(null))
    val paths = mutableStateMapOf<Tab, List<Route>>()
    /** An invitation someone followed a link to, until it is entered. */
    var invitation by mutableStateOf<String?>(null)
    var listing by mutableStateOf<Listing?>(null)
    /** Whether the last look at the list failed. */
    var listFailed by mutableStateOf(false)
        private set
    var newsIsNew by mutableStateOf(false)
    private val talks = mutableMapOf<String, Talk>()
    /** The conversation on the screen. */
    var reading by mutableStateOf<String?>(null)
        private set
    var active = true
        set(value) { if (field != value) { field = value; activeChanged() } }
    /** Whether a notification may show what was written. */
    var showsWords by mutableStateOf(true)
        private set

    val phone = Phone()
    private var live: Job? = null
    var kept: Kept? = null
        private set

    /** The site, which a build for a developer's machine can be told is elsewhere. */
    var site: String = BuildConfig.SITE
        private set

    private val plain get() = app.getSharedPreferences("app", Context.MODE_PRIVATE)

    /** Called once, as the app starts. A debug build can be told of another site and handed a sign-in. */
    fun start(context: Context, server: String? = null, token: String? = null) {
        if (!::app.isInitialized) {
            app = context.applicationContext
            showsWords = plain.getBoolean("showsWords", true)
            kept = Kept.read(app)
        }
        if (BuildConfig.DEBUG) {
            server?.let { site = it }
            token?.let { kept = Kept(it, site).also { made -> made.keep(app) } }
        }
        service = Service(kept?.server ?: site, kept?.token)
        if (standing == Where.Arriving || token != null) standing = if (kept == null) Where.Out else Where.Arriving
    }

    private fun keep(now: Kept?) {
        kept = now
        service = Service(now?.server ?: site, now?.token)
        if (now != null) now.keep(app) else Kept.forget(app)
    }

    fun show(words: Boolean) {
        showsWords = words
        plain.edit().putBoolean("showsWords", words).apply()
    }

    // Coming and going

    suspend fun arrive() {
        if (kept == null) { standing = Where.Out; return }
        try {
            val now: Me = service.get("/api/me")
            me = now
            newsIsNew = now.news ?: false
            standing = if (now.member) Where.Here else Where.Uninvited
            if (!now.member) return
            phone.arrived()
            if (now.messages) {
                refreshList()
                listen()
            } else {
                stopListening()
                listing = null
            }
        } catch (stopped: kotlinx.coroutines.CancellationException) {
            throw stopped
        } catch (error: Exception) {
            heard(error)
            if (standing == Where.Arriving) standing = Where.Unreached
        }
    }

    suspend fun signedIn(token: String) {
        keep(Kept(token, site))
        standing = Where.Arriving
        arrive()
    }

    suspend fun signOut() {
        phone.forget()
        attempt { service.post("/api/app/signout") }
        leave()
    }

    /** Forgets everything of whoever was here. */
    fun leave() {
        stopListening()
        keep(null)
        me = null
        listing = null
        talks.clear()
        paths.clear()
        reading = null
        newsIsNew = false
        tab = Tab.Home
        governing = Showing.Date(null)
        standing = Where.Out
        phone.left()
    }

    /** What any answer may say about the sign-in itself. */
    fun heard(error: Throwable) {
        when (error.status) {
            401 -> if (kept != null) leave()
            426 -> standing = Where.Outdated
        }
    }

    private fun activeChanged() {
        if (active) scope.launch { arrive(); reading?.let { talks[it]?.refresh() } } else stopListening()
    }

    // Going to a page

    fun path(tab: Tab): List<Route> = paths[tab].orEmpty()

    fun go(route: Route) {
        val to = route.tab ?: tab
        tab = to
        if (path(to).lastOrNull() != route) paths[to] = path(to) + route
    }

    /** Back to the page before, where there is one. */
    fun back(): Boolean {
        val here = path(tab)
        if (here.isEmpty()) return false
        paths[tab] = here.dropLast(1)
        return true
    }

    /** Goes to a page from outside the app, with only its tab behind it. */
    fun jump(destination: Destination) {
        when (destination) {
            is Destination.OfTab -> { tab = destination.tab; paths[destination.tab] = emptyList() }
            is Destination.Page -> { tab = destination.route.tab ?: tab; paths[tab] = listOf(destination.route) }
            is Destination.Governance -> { tab = Tab.Governance; paths[Tab.Governance] = emptyList(); governing = destination.showing }
            is Destination.Invitation -> if (me?.member != true) invitation = destination.code
        }
    }

    /** Whether the app has a page for an address, which it then opens. */
    fun open(address: String): Boolean {
        val destination = Destination.of(address, service.server) ?: return false
        if (destination is Destination.Page) go(destination.route) else jump(destination)
        return true
    }

    // Messages

    val unread: Int get() = listing?.let { it.conversations.sumOf { each -> each.unread } + it.invitations.size } ?: 0

    suspend fun refreshList() {
        try {
            listing = service.get("/api/messages")
            listFailed = false
        } catch (stopped: kotlinx.coroutines.CancellationException) {
            throw stopped
        } catch (error: Exception) {
            listFailed = true
            heard(error)
        }
    }

    fun talk(id: String): Talk = talks.getOrPut(id) { Talk(id) }

    fun opened(id: String) { reading = id; phone.clear(id) }
    fun closed(id: String) { if (reading == id) reading = null }
    fun forgetTalk(id: String) {
        talks.remove(id)
        paths[Tab.Messages] = emptyList()
    }

    /** Writes to a neighbor, in the conversation there is with them or a new one. */
    suspend fun write(person: String): Boolean {
        val started: Started = attempt { service.ask<Started>("/api/messages/direct", "person" to person) } ?: return false
        refreshList()
        jump(Destination.Page(Route.Conversation(started.id)))
        return true
    }

    suspend fun join(room: String): Boolean {
        val joined = attempt { service.post("/api/messages/conversations/$room/join") } != null
        refreshList()
        if (joined) jump(Destination.Page(Route.Conversation(room)))
        return joined
    }

    // Hearing of changes as they happen

    private fun listen() {
        if (live != null || !active) return
        live = scope.launch {
            var wait = 1L
            while (isActive) {
                val began = System.currentTimeMillis()
                hear()
                wait = if (System.currentTimeMillis() - began > 30_000) 1 else minOf(wait * 2, 30)
                delay(wait * 1000)
                // What was said while no one was listening.
                refreshList()
                reading?.let { talks[it]?.refresh() }
            }
        }
    }

    private fun stopListening() {
        live?.cancel()
        live = null
    }

    private suspend fun hear() {
        // The service says something at least this often, if only that it is there.
        val asked: HttpURLConnection = service.open("/api/messages/events", accept = "text/event-stream", wait = 90_000)
        suspendCancellableCoroutine { done ->
            // Reading waits on the line and can't be stopped but by closing it.
            done.invokeOnCancellation { thread { asked.disconnect() } }
            thread(name = "events") {
                try {
                    if (asked.responseCode == 200) {
                        asked.inputStream.bufferedReader().forEachLine { line ->
                            if (line.startsWith("data: ")) scope.launch { told(line.drop(6)) }
                        }
                    }
                } catch (_: Exception) {
                } finally {
                    asked.disconnect()
                    if (done.isActive) done.resume(Unit)
                }
            }
        }
    }

    /** Something was said in a conversation, or changed in it. */
    private suspend fun told(what: String) {
        if (live == null) return
        refreshList()
        talks[what]?.let { if (what == reading) it.refresh() else it.stale = true }
    }
}
