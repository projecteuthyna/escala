# Inside Escala for Android

The native Android app: Home, News, Living Here, Messages and Governance, with
notifications. Kotlin and Jetpack Compose, Android 11 and later. Admin stays on
the web, and surveys, About, Terms, Privacy and Accessibility open there.

It is laid out as the site is on a phone, in the design system's forms: the
charcoal head with the word mark, which leads home, the four apps along the
bottom, and under them the Band, its Pills, the Carousel of DateCards, the
Opening and the Sheet (`design/`). What is the phone's own stays the phone's:
the back gesture goes to the page before, a list pulls to refresh, and there
are sharing, notification channels and replies from a notification.

The glyphs, the colors, the type and the brand's drawings are the site's.
`node android/sync-design.mjs` writes them from `src/web/design` into
`design/GlyphData.kt`, `design/Palette.kt` and `res/`; none of those is edited
by hand, and a test fails when the colors have parted from the site's. Run it
after the site's copy of the design system changes.

## Run it

Open `android` in Android Studio and run `app`, or, with a JDK 17 or later and
the Android SDK:

```sh
cd android
./gradlew :app:testDebugUnitTest
./gradlew :app:installDebug
```

It talks to insideescala.com. A debug build takes extras when it is started:

```sh
adb shell am start -n com.projecteuthyna.escala/.MainActivity \
  --es server http://10.0.2.2:8090 --es token <token> --es open /governance
```

| Extra | What |
|---|---|
| `server` | Another server. `10.0.2.2` is the emulator's name for the machine it runs on. |
| `token` | Arrives signed in, with a session that server knows. |
| `open` | Opens the page at that path of the site. |

## What is where

Under `app/src/main/kotlin/com/projecteuthyna/escala`:

- `model/` is what the app knows: the service, the shapes of what it answers,
  the sign-in kept on this phone, where the app is, and a conversation.
- `design/` is the design system's parts and forms, and the shell around the apps.
- `phone/` is notifications: this phone's token, and what is shown when Firebase
  says there is something.
- `join/` is signing in and invitations. The other folders are a part of the app each.

## Configuration

`gradle.properties` names the site and the Firebase project, with what Firebase
calls this app in it and the API key that names the project to Firebase. None
of these is a secret. Override any of them per machine in
`~/.gradle/gradle.properties`.

## How it stays with the site

Text about Escala comes from the API, so a change to it needs no release. Text
about a screen is in the code. A kind of content the app doesn't know is
skipped. The API is only added to; an answer of 426 shows a page asking for the
app to be updated.

## Signing in

The app opens `/app/signin` in the browser's sign-in tab with a PKCE challenge,
and comes back with a code that is good once and for two minutes. It trades
that at `/api/app/token` for a token, which is kept on this phone encrypted
under a key in the Android Keystore and left out of backups. The app never
holds a role, so nothing in Admin answers to it.

A server at an `https` address comes back to `/app/signed-in`. Android hands
that address to the app, and to no other, when the site's
`/.well-known/assetlinks.json` (`src/web/public/.well-known`) names the app and
the certificate Play signs it with. A build that didn't come from Play is
signed with another, and isn't handed the address. A local server comes back to `insideescala-dev://signed-in`, which only a
debug build answers: run the service with
`AppSignIn__ReturnTo=insideescala-dev://signed-in`.

## Notifications

What passes through Firebase says only that there is a message and which
conversation it is in. The app fetches who wrote and what they said from the
service, and shows them as a conversation that can be answered or marked as
read from the notification. With "Show the words when locked" off, it shows
only who wrote. Messages, News and Governance are a channel each, so each can
be silenced in the phone's settings.

## Send a build to Play

Raise `versionCode` in `app/build.gradle.kts` first; each upload needs a new
one. The bundle is signed with the upload key, which is not in the repository:
name it in `~/.gradle/gradle.properties` as `esUploadKeystore`,
`esUploadKeystorePassword` and `esUploadKeyAlias`.

```sh
cd android
./gradlew :app:bundleRelease
```

The bundle is `app/build/outputs/bundle/release/app-release.aab`.
