# Inside Escala for iPhone

The native iPhone app: Home, News, Living Here, Messages and Governance, with
notifications. SwiftUI, iOS 18 and later, no dependencies. Admin stays on the
web, and surveys, About, Terms, Privacy and Accessibility open there.

It is laid out as the site is on a phone, in the design system's forms: the
charcoal head with the word mark, which leads home, the four apps along the
bottom, and under them the Band, its Pills, the Carousel of DateCards, the
Opening and the Sheet (`InsideEscala/Design`). What is the phone's own stays
the phone's: pages push and swipe back, a list pulls to refresh, and there are
sheets, context menus, sharing and notifications.

The glyphs and the colors are the site's. `node ios/sync-design.mjs` writes
them from `src/web/design` into the asset catalog and `Design/Palette.swift`;
neither is edited by hand, and a test fails when the colors have parted from
the site's. Run it after the site's copy of the design system changes.

## Run it

Open `InsideEscala.xcodeproj` and run the `InsideEscala` scheme, or:

```sh
xcodebuild -project ios/InsideEscala.xcodeproj -scheme InsideEscala \
  -destination 'platform=iOS Simulator,name=iPhone 17' test
```

It talks to insideescala.com. A debug build takes launch arguments:

| Argument | What |
|---|---|
| `-server http://localhost:8090` | Another server. |
| `-token <token>` | Arrives signed in, with a session that server knows. |
| `-open /governance` | Opens the page at that path of the site. |

## What is where

- `Shared/` is in both the app and the notification extension: the sign-in in
  the keychain, the service, and how a notification is worded.
- `NoticeExtension/` fills a notification in before it is shown.
- `InsideEscala/` is the app, a folder to each part of it.
- Folders are synchronized: a file on disk is in its target.

## How it stays with the site

Text about Escala comes from the API, so a change to it needs no release. Text
about a screen is in the code. A kind of content the app doesn't know is
skipped. The API is only added to; an answer of 426 shows a page asking for the
app to be updated.

## Signing in

The app opens `/app/signin` in the system's sign-in window with a PKCE
challenge, and comes back with a code that is good once and for two minutes. It
trades that at `/api/app/token` for a token, kept in the keychain on this phone.
The app never holds a role, so nothing in Admin answers to it.

A server at an `https` address comes back to `/app/signed-in`, which iOS hands
to the app because the site names it in `apple-app-site-association`. A local
one comes back to `insideescala-dev://signed-in`: run it with
`AppSignIn__ReturnTo=insideescala-dev://signed-in`.

## Notifications

What passes through Apple says only that there is a message and which
conversation it is in. The extension fetches who wrote and what they said from
the service. With "Show the words when locked" off, it shows only who wrote.

## Send a build to TestFlight

From a Mac signed in to Xcode with the team. Raise `CURRENT_PROJECT_VERSION` on
the app and the extension first; each upload needs a new one.

```sh
xcodebuild archive -project ios/InsideEscala.xcodeproj -scheme InsideEscala \
  -configuration Release -destination 'generic/platform=iOS' \
  -archivePath /tmp/InsideEscala.xcarchive -allowProvisioningUpdates
xcodebuild -exportArchive -archivePath /tmp/InsideEscala.xcarchive \
  -exportOptionsPlist ios/ExportOptions.plist -exportPath /tmp/InsideEscala \
  -allowProvisioningUpdates
```

The TestFlight group Internal has every build as soon as Apple has processed it.
