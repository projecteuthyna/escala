package com.projecteuthyna.escala.model

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/**
 * What the app keeps of a sign-in: the token and the site it is for. The
 * token is kept under a key the phone holds in its keystore and never gives
 * out, so what is on disk can't be read anywhere else.
 */
data class Kept(val token: String, val server: String) {
    fun keep(context: Context) {
        val cipher = Cipher.getInstance(FORM).apply { init(Cipher.ENCRYPT_MODE, key()) }
        val sealed = cipher.doFinal(token.toByteArray())
        context.getSharedPreferences(FILE, Context.MODE_PRIVATE).edit()
            .putString("token", Base64.encodeToString(cipher.iv + sealed, Base64.NO_WRAP)).putString("server", server).apply()
    }

    companion object {
        private const val FILE = "sign-in"
        private const val NAME = "com.projecteuthyna.escala.sign-in"
        private const val FORM = "AES/GCM/NoPadding"

        private fun key(): SecretKey {
            val store = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
            (store.getKey(NAME, null) as? SecretKey)?.let { return it }
            return KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore").apply {
                init(KeyGenParameterSpec.Builder(NAME, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                    .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build())
            }.generateKey()
        }

        /** Nothing, where no one is signed in or what was kept can no longer be read. */
        fun read(context: Context): Kept? {
            val file = context.getSharedPreferences(FILE, Context.MODE_PRIVATE)
            val sealed = file.getString("token", null) ?: return null
            val server = file.getString("server", null) ?: return null
            return try {
                val bytes = Base64.decode(sealed, Base64.NO_WRAP)
                val cipher = Cipher.getInstance(FORM).apply { init(Cipher.DECRYPT_MODE, key(), GCMParameterSpec(128, bytes, 0, 12)) }
                Kept(cipher.doFinal(bytes, 12, bytes.size - 12).decodeToString(), server)
            } catch (_: Exception) {
                forget(context)
                null
            }
        }

        fun forget(context: Context) {
            context.getSharedPreferences(FILE, Context.MODE_PRIVATE).edit().clear().apply()
        }
    }
}
