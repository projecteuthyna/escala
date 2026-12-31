package com.projecteuthyna.escala.model

import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.withContext
import kotlinx.serialization.KSerializer
import kotlinx.serialization.descriptors.PrimitiveKind
import kotlinx.serialization.descriptors.PrimitiveSerialDescriptor
import kotlinx.serialization.encoding.Decoder
import kotlinx.serialization.encoding.Encoder
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.serializer
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URI
import java.net.URLEncoder
import java.time.Instant
import java.time.OffsetDateTime

/**
 * What went wrong with something asked of the service: it answered with a
 * status that isn't yes, or, with no status, it couldn't be reached.
 */
class Trouble(val status: Int = 0) : Exception("The service answered $status") {
    val unreachable get() = status == 0
}

/** The status in whatever went wrong, or none. */
val Throwable.status: Int get() = (this as? Trouble)?.status ?: 0

/** The service behind the site, asked as whoever is signed in. */
class Service(val server: String, val token: String? = null) {
    fun address(path: String): String = URI(server).resolve(path).toString()

    /** A request, opened and not yet sent. */
    fun open(path: String, accept: String = "application/json", wait: Int = 20_000): HttpURLConnection =
        (URI(server).resolve(path).toURL().openConnection() as HttpURLConnection).apply {
            connectTimeout = 20_000
            readTimeout = wait
            useCaches = false
            setRequestProperty("Accept", accept)
            token?.let { setRequestProperty("Authorization", "Bearer $it") }
        }

    private suspend fun answer(path: String, body: String? = null, posting: Boolean = false): ByteArray = withContext(Dispatchers.IO) {
        val asked = open(path)
        try {
            if (posting) {
                asked.requestMethod = "POST"
                asked.doOutput = true
                asked.setRequestProperty("Content-Type", "application/json")
                asked.outputStream.use { it.write((body ?: "{}").toByteArray()) }
            }
            val status = asked.responseCode
            if (status !in 200..299) throw Trouble(status)
            asked.inputStream.use { it.readBytes() }
        } catch (error: IOException) {
            coroutineContext.ensureActive()
            throw Trouble()
        } finally {
            asked.disconnect()
        }
    }

    suspend fun data(path: String): ByteArray = answer(path)
    suspend fun post(path: String, vararg body: Pair<String, Any?>): ByteArray = answer(path, given(*body), posting = true)
    suspend inline fun <reified T> get(path: String): T = read(data(path))
    suspend inline fun <reified T> ask(path: String, vararg body: Pair<String, Any?>): T = read(post(path, *body))

    companion object {
        val json = Json { ignoreUnknownKeys = true; explicitNulls = false; coerceInputValues = true }

        inline fun <reified T> read(data: ByteArray): T = json.decodeFromString(serializer<T>(), data.decodeToString())

        /** What is sent with a request: names, and words, numbers, yes and no, or a list of words under them. */
        fun given(vararg body: Pair<String, Any?>): String = JsonObject(body.associate { (name, value) ->
            name to when (value) {
                null -> JsonNull
                is Boolean -> JsonPrimitive(value)
                is Number -> JsonPrimitive(value)
                is Collection<*> -> JsonArray(value.map { JsonPrimitive(it.toString()) })
                else -> JsonPrimitive(value.toString())
            }
        }).toString()

        /** A time as the service writes it, with as many places after the second as it happens to have. */
        fun moment(text: String): Instant? = try { OffsetDateTime.parse(text).toInstant() } catch (_: Exception) { null }
    }
}

/** As one piece of an address. */
val String.piece: String get() = URLEncoder.encode(this, "UTF-8").replace("+", "%20")

object MomentSerializer : KSerializer<Instant> {
    override val descriptor = PrimitiveSerialDescriptor("Moment", PrimitiveKind.STRING)
    override fun deserialize(decoder: Decoder): Instant =
        Service.moment(decoder.decodeString()) ?: throw kotlinx.serialization.SerializationException("Not a time")
    override fun serialize(encoder: Encoder, value: Instant) = encoder.encodeString(value.toString())
}

/** Runs something asked of the service, giving nothing where it failed. Being cancelled is not failing. */
suspend fun <T> attempt(ask: suspend () -> T): T? = try { ask() } catch (stopped: CancellationException) { throw stopped } catch (_: Exception) { null }
