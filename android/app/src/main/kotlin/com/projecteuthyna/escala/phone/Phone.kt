package com.projecteuthyna.escala.phone

import android.Manifest
import android.app.NotificationChannel
import android.app.NotificationManager
import android.content.Context
import android.content.pm.PackageManager
import android.os.Build
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.core.app.NotificationManagerCompat
import androidx.core.content.ContextCompat
import com.google.firebase.FirebaseApp
import com.google.firebase.FirebaseOptions
import com.google.firebase.messaging.FirebaseMessaging
import com.projecteuthyna.escala.BuildConfig
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Service
import com.projecteuthyna.escala.model.Waiting
import com.projecteuthyna.escala.model.attempt
import kotlinx.coroutines.launch
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlin.coroutines.resume

/** The names of things in what the service sends to a phone, and in the notifications made of them. */
object Notice {
    const val CONVERSATION = "conversation"
    const val MESSAGE = "message"
    const val ANNOUNCEMENT = "announcement"
    /** How many messages there are still to read, everywhere. */
    const val NEW = "new"
    /** The page a notification opens. */
    const val PATH = "path"
    const val REPLY = "com.projecteuthyna.escala.REPLY"
    const val READ = "com.projecteuthyna.escala.READ"
    const val TEXT = "text"

    /** The kinds of notification, which someone can turn on and off apart in the phone's settings. */
    const val MESSAGES = "messages"
    const val NEWS = "news"
    const val GOVERNANCE = "governance"
}

/**
 * This phone, as something that is told of things: whether its owner allows
 * it, the token Google knows it by, and the notifications it is showing.
 */
class Phone {
    enum class Allowed { NotAsked, Yes, No }

    var allowed by mutableStateOf(Allowed.NotAsked)
        private set
    private var token: String? = null
    private val app get() = Model.app
    private val asked get() = app.getSharedPreferences("app", Context.MODE_PRIVATE)

    /** Whether this build was told which Firebase project its notifications come through. */
    val set get() = BuildConfig.FIREBASE_KEY.isNotEmpty()

    fun look() {
        val may = Build.VERSION.SDK_INT < 33 || ContextCompat.checkSelfPermission(app, Manifest.permission.POST_NOTIFICATIONS) == PackageManager.PERMISSION_GRANTED
        allowed = when {
            may && NotificationManagerCompat.from(app).areNotificationsEnabled() -> Allowed.Yes
            asked.getBoolean("asked", false) -> Allowed.No
            else -> Allowed.NotAsked
        }
    }

    /** What the phone answered when it was asked. */
    fun answered() {
        asked.edit().putBoolean("asked", true).apply()
        look()
        if (allowed == Allowed.Yes) Model.scope.launch { register() }
    }

    /**
     * The token can change, so the service is told it each time the app opens.
     * What was read elsewhere is taken down then too, since the phone may hold
     * back being told of it.
     */
    fun arrived() {
        look()
        Model.scope.launch {
            lookAgain(app, Model.service)
            if (allowed == Allowed.Yes) register()
        }
    }

    private suspend fun register() {
        if (!set || Model.me?.member != true) return
        val now = current() ?: return
        token = now
        attempt { Model.service.post("/api/phones", "system" to "android", "token" to now) }
    }

    /** A token Google has just made for this phone. */
    fun renewed(now: String) {
        token = now
        if (Model.me?.member == true && allowed == Allowed.Yes) Model.scope.launch { attempt { Model.service.post("/api/phones", "system" to "android", "token" to now) } }
    }

    suspend fun forget() {
        val now = token ?: (if (set) current() else null) ?: return
        attempt { Model.service.post("/api/phones/forget", "token" to now) }
    }

    fun left() {
        token = null
        NotificationManagerCompat.from(app).cancelAll()
        if (set) try { FirebaseMessaging.getInstance().deleteToken() } catch (_: Exception) {}
    }

    fun clear(conversation: String) = NotificationManagerCompat.from(app).cancel(conversation, MESSAGE_ID)

    private suspend fun current(): String? = suspendCancellableCoroutine { done ->
        try {
            FirebaseMessaging.getInstance().token.addOnCompleteListener { if (done.isActive) done.resume(if (it.isSuccessful) it.result else null) }
        } catch (_: Exception) {
            done.resume(null)
        }
    }

    companion object {
        /** Every conversation's notification has this number, under the conversation's id as its tag. */
        const val MESSAGE_ID = 1

        /** Called as the app starts, before anything can arrive. */
        fun prepare(context: Context) {
            val manager = context.getSystemService(NotificationManager::class.java)
            manager.createNotificationChannels(listOf(
                NotificationChannel(Notice.MESSAGES, "Messages", NotificationManager.IMPORTANCE_HIGH).apply { description = "What neighbors write to you, and invitations to rooms" },
                NotificationChannel(Notice.NEWS, "News", NotificationManager.IMPORTANCE_DEFAULT).apply { description = "New stories" },
                NotificationChannel(Notice.GOVERNANCE, "Governance", NotificationManager.IMPORTANCE_DEFAULT).apply { description = "Meetings coming up, and minutes when they are in" },
            ))
            if (BuildConfig.FIREBASE_KEY.isNotEmpty() && FirebaseApp.getApps(context).isEmpty()) {
                FirebaseApp.initializeApp(context, FirebaseOptions.Builder()
                    .setProjectId(BuildConfig.FIREBASE_PROJECT).setApplicationId(BuildConfig.FIREBASE_APP)
                    .setGcmSenderId(BuildConfig.FIREBASE_SENDER).setApiKey(BuildConfig.FIREBASE_KEY).build())
            }
        }

        /** Takes down the notices of what has been read, on this phone or anywhere else. */
        suspend fun lookAgain(context: Context, service: Service): Boolean {
            val waiting: List<Waiting> = attempt { service.get<List<Waiting>>("/api/messages/notices") } ?: return false
            val still = waiting.map { it.conversation }.toSet()
            val manager = context.getSystemService(NotificationManager::class.java)
            manager.activeNotifications.filter { it.id == MESSAGE_ID && it.tag != null && it.tag !in still }.forEach { manager.cancel(it.tag, it.id) }
            return true
        }
    }
}
