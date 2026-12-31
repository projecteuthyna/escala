package com.projecteuthyna.escala.join

import android.net.Uri
import androidx.activity.ComponentActivity
import androidx.browser.auth.AuthTabIntent
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Service
import kotlinx.coroutines.CancellableContinuation
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.serialization.Serializable
import java.security.MessageDigest
import java.security.SecureRandom
import kotlin.coroutines.resume

/**
 * Signing in on the site's own pages, in a tab the phone keeps apart from the
 * app, which is handed a code at the end and trades it for a token.
 */
class SignIn(activity: ComponentActivity) {
    /** Whoever was signing in closed the page. */
    class Left : Exception()
    class Failed : Exception()

    @Serializable
    private class Token(val token: String)

    private var waiting: CancellableContinuation<Uri?>? = null
    private val tab = AuthTabIntent.registerActivityResultLauncher(activity) { result ->
        if (result.resultCode == AuthTabIntent.RESULT_OK) returned(result.resultUri) else {
            // A browser that can't keep a tab for signing in opens an ordinary one, and the
            // address comes back to the app a moment after that tab is seen to close.
            Model.scope.launch { delay(800); returned(null) }
        }
    }

    /** The address the sign-in came back to, by whichever way it came. */
    fun returned(address: Uri?) {
        val to = waiting ?: return
        waiting = null
        if (to.isActive) to.resume(address)
    }

    suspend fun token(creating: Boolean, site: String): String {
        val verifier = verifier()
        val page = Uri.parse(Service(site).address("/app/signin?challenge=${challenge(verifier)}${if (creating) "&create=1" else ""}"))
        val back = suspendCancellableCoroutine<Uri?> { answer ->
            waiting?.cancel()
            waiting = answer
            val asked = AuthTabIntent.Builder().build()
            // Only the site's own address will do, which the phone checks with the site. A developer's machine has none it can check.
            if (site.startsWith("https")) asked.launch(tab, page, Uri.parse(site).host!!, "/app/signed-in") else asked.launch(tab, page, "insideescala-dev")
        } ?: throw Left()
        val code = back.getQueryParameter("code") ?: throw Failed()
        return try { Service(site).ask<Token>("/api/app/token", "code" to code, "verifier" to verifier).token } catch (error: kotlinx.coroutines.CancellationException) { throw error } catch (_: Exception) { throw Failed() }
    }

    companion object {
        private fun base64(bytes: ByteArray) = java.util.Base64.getUrlEncoder().withoutPadding().encodeToString(bytes)
        fun verifier(): String = base64(ByteArray(32).also { SecureRandom().nextBytes(it) })
        /** The challenge for a verifier (RFC 7636, S256). */
        fun challenge(verifier: String): String = base64(MessageDigest.getInstance("SHA-256").digest(verifier.toByteArray(Charsets.US_ASCII)))
    }
}
