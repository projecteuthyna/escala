package com.projecteuthyna.escala.join

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.systemBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.unit.dp
import com.projecteuthyna.escala.account.DeletesAccount
import com.projecteuthyna.escala.design.Entry
import com.projecteuthyna.escala.design.Modal
import com.projecteuthyna.escala.design.Ornament
import com.projecteuthyna.escala.design.Palette
import com.projecteuthyna.escala.design.Pill
import com.projecteuthyna.escala.design.PillButton
import com.projecteuthyna.escala.design.Problem
import com.projecteuthyna.escala.design.Quiet
import com.projecteuthyna.escala.design.Type
import com.projecteuthyna.escala.design.Wordmark
import com.projecteuthyna.escala.design.cobalt
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Standing
import com.projecteuthyna.escala.model.attempt
import com.projecteuthyna.escala.model.codeIn
import com.projecteuthyna.escala.model.refused
import com.projecteuthyna.escala.model.status
import com.projecteuthyna.escala.model.written
import kotlinx.coroutines.launch

/** The first page, for someone not signed in. */
@Composable
fun Welcome(signIn: SignIn) {
    var problem by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    var creating by rememberSaveable { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    fun go(create: Boolean) {
        busy = true
        problem = ""
        scope.launch {
            try {
                val token = signIn.token(create, Model.site)
                // This page goes as soon as there is a sign-in, and arriving must outlast it.
                Model.scope.launch { Model.signedIn(token) }
            } catch (_: SignIn.Left) {
            } catch (stopped: kotlinx.coroutines.CancellationException) {
                throw stopped
            } catch (_: Exception) {
                problem = "Signing in didn’t work just now. Try again in a moment."
            } finally {
                busy = false
            }
        }
    }
    LaunchedEffect(Model.invitation) { if (Model.invitation != null) creating = true }

    // As tall as the screen, so the words sit in its middle, and taller where they don't fit.
    BoxWithConstraints(Modifier.fillMaxSize().background(Palette.cobalt).systemBarsPadding()) {
        val tall = maxHeight
        Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()), horizontalAlignment = Alignment.CenterHorizontally) {
        Column(Modifier.widthIn(max = 480.dp).fillMaxWidth().heightIn(min = tall).padding(start = 24.dp, end = 24.dp, bottom = 16.dp), horizontalAlignment = Alignment.CenterHorizontally) {
            Wordmark(140.dp, Modifier.padding(top = 36.dp))
            Spacer(Modifier.weight(1f).heightIn(min = 28.dp))
            Column(verticalArrangement = Arrangement.spacedBy(24.dp), horizontalAlignment = Alignment.CenterHorizontally) {
                Ornament(Palette.cobalt200.copy(alpha = 0.55f), Modifier.width(270.dp))
                Text("Talk with your neighbors.", Modifier.semantics { heading() }, color = Palette.marble050, style = Type.serif(40, height = 1.1f), textAlign = TextAlign.Center)
                Ornament(Palette.cobalt200.copy(alpha = 0.55f), Modifier.width(270.dp), bottom = true)
                Text("Swap recommendations, and hear what’s going on in the building.", color = Palette.cobalt200, style = Type.reading, textAlign = TextAlign.Center)
            }
            Spacer(Modifier.weight(1f).heightIn(min = 28.dp))
            Column(verticalArrangement = Arrangement.spacedBy(14.dp), horizontalAlignment = Alignment.CenterHorizontally) {
                if (problem.isNotEmpty()) Text(problem, color = Palette.marble050, style = Type.sans(15), textAlign = TextAlign.Center)
                PillButton("Sign in", Pill.Inverse, wide = true, enabled = !busy) { go(false) }
                Row(horizontalArrangement = Arrangement.spacedBy(5.dp), verticalAlignment = Alignment.CenterVertically) {
                    Text("Have an invitation?", color = Palette.cobalt200, style = Type.row)
                    Text(
                        "Create an account", Modifier.heightIn(min = 44.dp).clickable(role = Role.Button) { creating = true }.padding(vertical = 10.dp),
                        color = Palette.marble050, style = Type.rowStrong.copy(textDecoration = TextDecoration.Underline),
                    )
                }
            }
        }
        }
    }
    if (creating) Invitation(close = { creating = false }, create = { go(true) }, signIn = { go(false) })
}

/** An invitation, before there is an account: its code is checked first, so no one signs up for nothing. */
@Composable
private fun Invitation(close: () -> Unit, create: () -> Unit, signIn: () -> Unit) {
    var typed by rememberSaveable { mutableStateOf("") }
    var problem by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    var by by remember { mutableStateOf<String?>(null) }
    var good by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    suspend fun check(code: String) {
        if (code.isEmpty() || busy) return
        busy = true
        problem = ""
        try {
            val answer: Standing? = attempt { Model.service.get<Standing>("/api/invitations/$code") }
            when (answer?.standing) {
                null -> problem = refused(0)
                "good" -> { Model.invitation = code; by = answer.by?.let(::written); good = true }
                "over" -> problem = refused(410)
                else -> problem = refused(400)
            }
        } finally {
            busy = false
        }
    }
    LaunchedEffect(Unit) { Model.invitation?.let { typed = it; check(it) } }

    Modal(onClose = close) {
        Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(24.dp), verticalArrangement = Arrangement.spacedBy(20.dp)) {
            Text(if (good) "${by ?: "A neighbor"} invited you to Inside Escala." else "Create an account.", Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.headline1)
            Text(
                if (good) "Get to know your neighbors, swap recommendations, and hear what’s going on in the building." else "Inside Escala is by invitation, from one neighbor to another.",
                color = Palette.textBody, style = Type.reading,
            )
            if (good) PillButton("Create an account", wide = true) { close(); create() }
            else InvitationEntry(typed, { typed = it }, problem, busy) { scope.launch { check(codeIn(typed)) } }
            Row(horizontalArrangement = Arrangement.spacedBy(5.dp), verticalAlignment = Alignment.CenterVertically) {
                Text("Have an account?", color = Palette.textMuted, style = Type.row)
                Text("Sign in", Modifier.heightIn(min = 44.dp).clickable(role = Role.Button) { close(); signIn() }.padding(vertical = 10.dp), color = Palette.textLink, style = Type.rowStrong)
            }
        }
    }
}

@Composable
private fun InvitationEntry(typed: String, onTyped: (String) -> Unit, problem: String, busy: Boolean, enter: () -> Unit) {
    Entry("Invitation link or code", typed, onTyped, most = 2000, options = KeyboardOptions(capitalization = KeyboardCapitalization.None, autoCorrectEnabled = false, imeAction = ImeAction.Done))
    if (problem.isNotEmpty()) Problem(problem)
    PillButton("Continue", wide = true, enabled = !busy && codeIn(typed).isNotEmpty(), onClick = enter)
}

/** Someone who has an account and hasn't entered an invitation. */
@Composable
fun Uninvited() {
    var typed by rememberSaveable { mutableStateOf("") }
    var problem by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    var deleting by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    suspend fun enter() {
        val code = codeIn(typed)
        if (code.isEmpty() || busy) return
        busy = true
        problem = ""
        try {
            try {
                Model.service.post("/api/membership/invitation", "code" to code)
            } catch (stopped: kotlinx.coroutines.CancellationException) {
                throw stopped
            } catch (error: Exception) {
                // Someone who has entered one already is in.
                if (error.status != 409) {
                    Model.invitation = null
                    Model.heard(error)
                    problem = refused(error.status)
                    return
                }
            }
            Model.invitation = null
            // This page goes once the invitation is in, and arriving must outlast it.
            Model.scope.launch { Model.arrive() }
        } finally {
            busy = false
        }
    }
    LaunchedEffect(Model.invitation) { Model.invitation?.let { typed = it; enter() } }

    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(start = 24.dp, end = 24.dp, top = 48.dp, bottom = 24.dp), verticalArrangement = Arrangement.spacedBy(20.dp)) {
        Text("Enter your invitation.", Modifier.semantics { heading() }, color = Palette.textStrong, style = Type.headline1)
        Text("Inside Escala is by invitation, from one neighbor to another.", color = Palette.textBody, style = Type.reading)
        InvitationEntry(typed, { typed = it }, problem, busy) { scope.launch { enter() } }
        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Model.me?.email?.takeIf { it.isNotEmpty() }?.let { Quiet("You’re signed in as $it.") }
            Text("Sign out", Modifier.heightIn(min = 44.dp).clickable(role = Role.Button) { scope.launch { Model.signOut() } }.padding(vertical = 10.dp), color = Palette.textLink, style = Type.row)
            Text("Delete my account", Modifier.heightIn(min = 44.dp).clickable(role = Role.Button) { deleting = true }.padding(vertical = 10.dp), color = Palette.criticalStrong, style = Type.row)
        }
    }
    DeletesAccount(deleting) { deleting = false }
}
