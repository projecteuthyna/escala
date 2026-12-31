package com.projecteuthyna.escala.phone

import android.app.Notification
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Paint
import android.graphics.Typeface
import androidx.core.app.NotificationCompat
import androidx.core.app.Person
import androidx.core.app.RemoteInput
import androidx.core.graphics.drawable.IconCompat
import com.google.firebase.messaging.FirebaseMessagingService
import com.google.firebase.messaging.RemoteMessage
import com.projecteuthyna.escala.MainActivity
import com.projecteuthyna.escala.R
import com.projecteuthyna.escala.model.Announced
import com.projecteuthyna.escala.model.Kept
import com.projecteuthyna.escala.model.Look
import com.projecteuthyna.escala.model.Model
import com.projecteuthyna.escala.model.Noticed
import com.projecteuthyna.escala.model.Service
import com.projecteuthyna.escala.model.attempt
import com.projecteuthyna.escala.model.piece
import com.projecteuthyna.escala.model.written
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.withTimeoutOrNull

/**
 * Makes the notification for what Google carried. Google was given only ids;
 * this asks the service for the rest as whoever is signed in on the phone.
 * Where it can't in time, it says only that there is something new.
 */
class NoticeService : FirebaseMessagingService() {
    override fun onNewToken(token: String) {
        if (Kept.read(this) != null) Model.also { it.start(this) }.phone.renewed(token)
    }

    override fun onMessageReceived(carried: RemoteMessage) {
        val kept = Kept.read(this) ?: return
        val service = Service(kept.server, kept.token)
        val data = carried.data
        // The phone gives this a short while, and waits for it to end.
        runBlocking {
            withTimeoutOrNull(18_000) {
                val message = data[Notice.MESSAGE]?.toIntOrNull()
                val announcement = data[Notice.ANNOUNCEMENT]
                when {
                    message != null -> {
                        val said: Noticed? = attempt { service.get<Noticed>("/api/messages/notices/$message") }
                        val conversation = said?.conversation ?: data[Notice.CONVERSATION] ?: return@withTimeoutOrNull
                        // With the app open, a message in the conversation on the screen needs no notice.
                        if (Model.active && Model.reading == conversation && inFront) return@withTimeoutOrNull
                        Notices.written(this@NoticeService, conversation, message, said, data[Notice.NEW]?.toIntOrNull() ?: 0)
                    }
                    announcement != null -> {
                        val said: Announced = attempt { service.get<Announced>("/api/phones/announcements/${announcement.piece}") } ?: return@withTimeoutOrNull
                        Notices.announced(this@NoticeService, announcement, said)
                    }
                    // Something was read elsewhere, or is gone.
                    else -> Phone.lookAgain(this@NoticeService, service)
                }
            }
        }
    }

    private val inFront get() = androidx.lifecycle.ProcessLifecycleOwner.get().lifecycle.currentState.isAtLeast(androidx.lifecycle.Lifecycle.State.STARTED)
}

object Notices {
    private fun shows(context: Context) = context.getSharedPreferences("app", Context.MODE_PRIVATE).getBoolean("showsWords", true)

    private fun opening(context: Context, path: String, code: Int): PendingIntent = PendingIntent.getActivity(
        context, code,
        Intent(context, MainActivity::class.java).setAction(Intent.ACTION_VIEW).putExtra(Notice.PATH, path).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP or Intent.FLAG_ACTIVITY_CLEAR_TOP),
        PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE,
    )

    private fun acting(context: Context, action: String, conversation: String, message: Int, mutable: Boolean): PendingIntent = PendingIntent.getBroadcast(
        context, conversation.hashCode(),
        Intent(context, NoticeReceiver::class.java).setAction(action).putExtra(Notice.CONVERSATION, conversation).putExtra(Notice.MESSAGE, message),
        PendingIntent.FLAG_UPDATE_CURRENT or if (mutable) PendingIntent.FLAG_MUTABLE else PendingIntent.FLAG_IMMUTABLE,
    )

    /** Letters on one of the four colors, as a person is drawn on the site. */
    fun face(id: String, name: String, side: Int = 128): IconCompat {
        val picture = Bitmap.createBitmap(side, side, Bitmap.Config.ARGB_8888)
        val canvas = Canvas(picture)
        canvas.drawColor(Look.ground(id).toInt())
        val paint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            color = Look.letters(id).toInt()
            textSize = side * 0.38f
            typeface = Typeface.create(Typeface.DEFAULT, Typeface.BOLD)
            textAlign = Paint.Align.CENTER
        }
        canvas.drawText(Look.initials(name), side / 2f, side / 2f - (paint.descent() + paint.ascent()) / 2, paint)
        return IconCompat.createWithAdaptiveBitmap(picture)
    }

    /**
     * As a message from a person, in the conversation it was said in. One
     * conversation has one notification, which what is said next is added to.
     */
    fun written(context: Context, conversation: String, message: Int, said: Noticed?, unread: Int) {
        val manager = context.getSystemService(NotificationManager::class.java)
        val me = Person.Builder().setName("You").build()
        val before = manager.activeNotifications.firstOrNull { it.id == Phone.MESSAGE_ID && it.tag == conversation }
            ?.let { NotificationCompat.MessagingStyle.extractMessagingStyleFromNotification(it.notification) }
        val style = before ?: NotificationCompat.MessagingStyle(me)
        val words = shows(context)
        if (said != null) {
            val by = Person.Builder().setName(said.byName).setKey(said.by).setIcon(face(said.by, said.byName)).build()
            style.addMessage(if (words) said.text else "New message", System.currentTimeMillis(), by)
            if (said.kind == "room") style.setConversationTitle(said.room).setGroupConversation(true)
        } else {
            style.addMessage("You have a new message.", System.currentTimeMillis(), Person.Builder().setName("Inside Escala").build())
        }
        val reply = NotificationCompat.Action.Builder(0, "Reply", acting(context, Notice.REPLY, conversation, message, mutable = true))
            .addRemoteInput(RemoteInput.Builder(Notice.TEXT).setLabel("Message").build())
            .setSemanticAction(NotificationCompat.Action.SEMANTIC_ACTION_REPLY).setShowsUserInterface(false).build()
        val read = NotificationCompat.Action.Builder(0, "Mark as read", acting(context, Notice.READ, conversation, message, mutable = false))
            .setSemanticAction(NotificationCompat.Action.SEMANTIC_ACTION_MARK_AS_READ).setShowsUserInterface(false).build()
        val notice = NotificationCompat.Builder(context, Notice.MESSAGES)
            .setSmallIcon(R.drawable.ic_notice).setColor(0xFF0e1c4f.toInt())
            .setStyle(style).setCategory(Notification.CATEGORY_MESSAGE)
            .setContentIntent(opening(context, "/messages?c=$conversation", conversation.hashCode()))
            .addAction(reply).addAction(read)
            .setAutoCancel(true).setNumber(unread)
            .setVisibility(if (words) NotificationCompat.VISIBILITY_PRIVATE else NotificationCompat.VISIBILITY_SECRET)
            .build()
        manager.notify(conversation, Phone.MESSAGE_ID, notice)
    }

    /** Something other than a message: a story, a date, minutes, an invitation to a room. */
    fun announced(context: Context, id: String, said: Announced) {
        val channel = when (said.kind) { "story" -> Notice.NEWS; "date", "minutes" -> Notice.GOVERNANCE; else -> Notice.MESSAGES }
        val notice = NotificationCompat.Builder(context, channel)
            .setSmallIcon(R.drawable.ic_notice).setColor(0xFF0e1c4f.toInt())
            .setContentTitle(said.title).setContentText(said.text).setStyle(NotificationCompat.BigTextStyle().bigText(said.text))
            .setContentIntent(opening(context, said.path, id.hashCode())).setAutoCancel(true).setGroup(said.kind)
            .build()
        context.getSystemService(NotificationManager::class.java).notify(id, 2, notice)
    }

    /** A reply that didn't go is kept where it can be sent from, and its writer is told. */
    fun unsent(context: Context, conversation: String) {
        val notice = NotificationCompat.Builder(context, Notice.MESSAGES)
            .setSmallIcon(R.drawable.ic_notice).setColor(0xFF0e1c4f.toInt())
            .setContentTitle("Your reply didn’t send").setContentText("Open the conversation to try again.")
            .setContentIntent(opening(context, "/messages?c=$conversation", conversation.hashCode())).setAutoCancel(true)
            .build()
        context.getSystemService(NotificationManager::class.java).notify(conversation, Phone.MESSAGE_ID, notice)
    }
}

/** What is done from a notification without opening the app: a reply, or marking it read. */
class NoticeReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val conversation = intent.getStringExtra(Notice.CONVERSATION) ?: return
        val message = intent.getIntExtra(Notice.MESSAGE, 0)
        val kept = Kept.read(context) ?: return
        val service = Service(kept.server, kept.token)
        val text = RemoteInput.getResultsFromIntent(intent)?.getCharSequence(Notice.TEXT)?.toString()?.let(::written)
        val waiting = goAsync()
        CoroutineScope(Dispatchers.Main).launch {
            try {
                withTimeoutOrNull(9_000) {
                    val api = "/api/messages/conversations/$conversation"
                    if (intent.action == Notice.REPLY) {
                        if (text == null) return@withTimeoutOrNull
                        if (attempt { service.post("$api/messages", "text" to text) } == null) {
                            Model.start(context)
                            Model.talk(conversation).draft = text
                            Notices.unsent(context, conversation)
                            return@withTimeoutOrNull
                        }
                    }
                    if (message > 0) attempt { service.post("$api/read", "to" to message) }
                    context.getSystemService(NotificationManager::class.java).cancel(conversation, Phone.MESSAGE_ID)
                    Phone.lookAgain(context, service)
                }
            } finally {
                waiting.finish()
            }
        }
    }
}
