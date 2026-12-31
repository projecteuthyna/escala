package com.projecteuthyna.escala.account

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import com.projecteuthyna.escala.design.Ask
import com.projecteuthyna.escala.design.Told
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Trouble
import kotlinx.coroutines.launch

/** Asks before deleting an account, and says so if it couldn't be done. Shown while `asking`. */
@Composable
fun DeletesAccount(asking: Boolean, done: () -> Unit) {
    var failed by remember { mutableStateOf(false) }
    if (asking) {
        Ask(
            "Delete your account?",
            "This deletes your Inside Escala account for good and signs you out. Your profile and everything you’ve written in Messages go with it.\n\n" +
                "Your private conversations are deleted for the other person too.\n\n" +
                "Survey answers and suggestions stay. They’re kept without your name, so we can’t tell which were yours.\n\n" +
                "If you’ve used Sign in with Apple, Apple keeps Inside Escala on its list until you remove it. Go to account.apple.com and choose Sign-In & Security, then Sign in with Apple.",
            yes = "Delete my account", no = "Keep my account", danger = true, onNo = done,
        ) {
            Model.scope.launch {
                try { Model.service.post("/api/me/delete") } catch (error: Trouble) { if (error.status != 401) { failed = true; return@launch } }
                Model.leave()
            }
        }
    }
    if (failed) Told("The account wasn’t deleted. Try again in a moment.") { failed = false }
}
