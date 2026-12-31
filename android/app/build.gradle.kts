// AGP 9: Kotlin is built in, so no Kotlin Android plugin is applied; the
// Compose and serialization compiler plugins ride on it.
plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
}

fun named(property: String): String = (project.findProperty(property) as String?).orEmpty()

/**
 * The upload key. Play App Signing holds the release certificate; this is the
 * key Play checks an upload against, and it is not in the repository. It is
 * named per machine in `~/.gradle/gradle.properties` or, on a build agent, in
 * the environment. Without it the release build is left unsigned: a debug
 * build and the tests need none of this.
 */
fun secret(property: String, env: String): String? =
    named(property).takeIf { it.isNotBlank() } ?: System.getenv(env)?.takeIf { it.isNotBlank() }

val uploadKeystore = secret("esUploadKeystore", "ES_UPLOAD_KEYSTORE")?.let(::File)?.takeIf { it.isFile }
val uploadKeystorePassword = secret("esUploadKeystorePassword", "ES_UPLOAD_KEYSTORE_PASSWORD")
val uploadKeyAlias = secret("esUploadKeyAlias", "ES_UPLOAD_KEY_ALIAS") ?: "escala-upload"

android {
    namespace = "com.projecteuthyna.escala"
    compileSdk = 37

    defaultConfig {
        applicationId = "com.projecteuthyna.escala"
        minSdk = 30
        targetSdk = 36
        // Raise versionCode before each upload to Play, which refuses one it has seen.
        versionCode = 1
        versionName = "1.0"

        buildConfigField("String", "SITE", "\"${named("esSite")}\"")
        buildConfigField("String", "FIREBASE_PROJECT", "\"${named("esFirebaseProject")}\"")
        buildConfigField("String", "FIREBASE_APP", "\"${named("esFirebaseApp")}\"")
        buildConfigField("String", "FIREBASE_SENDER", "\"${named("esFirebaseSender")}\"")
        buildConfigField("String", "FIREBASE_KEY", "\"${named("esFirebaseKey")}\"")
        // The site hands a sign-in back to the app at this address, which the phone checks with the site.
        manifestPlaceholders["siteHost"] = uri(named("esSite")).host
    }

    signingConfigs {
        if (uploadKeystore != null && uploadKeystorePassword != null) {
            create("upload") {
                storeFile = uploadKeystore
                storePassword = uploadKeystorePassword
                keyAlias = uploadKeyAlias
                keyPassword = uploadKeystorePassword
            }
        }
    }

    buildTypes {
        release {
            signingConfig = signingConfigs.findByName("upload")
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    buildFeatures {
        compose = true
        buildConfig = true
    }
    packaging {
        resources.excludes += "/META-INF/{AL2.0,LGPL2.1}"
    }
    testOptions {
        unitTests.isReturnDefaultValues = true
    }
}

dependencies {
    implementation(libs.androidx.core.ktx)
    implementation(libs.androidx.activity.compose)
    implementation(platform(libs.androidx.compose.bom))
    implementation(libs.androidx.compose.ui)
    implementation(libs.androidx.compose.ui.tooling.preview)
    implementation(libs.androidx.compose.material3)
    implementation(libs.androidx.lifecycle.runtime.compose)
    implementation(libs.androidx.lifecycle.process)
    implementation(libs.androidx.browser)
    implementation(libs.kotlinx.serialization.json)
    implementation(platform(libs.firebase.bom))
    implementation(libs.firebase.messaging)
    debugImplementation(libs.androidx.compose.ui.tooling)
    testImplementation(libs.junit)
}
