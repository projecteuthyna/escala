# Azure resources

These resources have been created for this repository's work. They are in
resource group `rg-escala`, in `westus2`, except where the table says
otherwise. Subscription `a7987d0b-cd01-4cc6-9adb-25aabb0663ea`, tenant
`396b8025-479d-428b-9ff5-19ab1b5d7648`.

| Resource | As created |
|---|---|
| Container App `escala` | In the social service's Container Apps environment, `euthyna-social-env` (which is in `rg-euthyna-social` and logs to `log-euthyna-social`). Two containers in each replica, set by the deploy: `web`, the site's server, on port 8080; and `escala`, the .NET service, on localhost port 8081, which only `web` can reach. `web` isn't sent requests until its `/healthz` says the service beside it is answering. External ingress on port 8080, at `insideescala.com`, at two other names that send people on to it, and at its own address, `escala.whitewave-c5d00cd8.westus2.azurecontainerapps.io`; see [The address](#the-address). 0.25 vCPU and 0.5 GiB for each container. One replica, running all the time, so no request waits for one to start; the deploy sets this each time. `mi-escala` is attached, and its client ID is in the `escala` container's `AZURE_CLIENT_ID` environment variable. Its other settings are under [Sign-in](#sign-in). |
| Database `escala` | On the social service's Postgres Flexible Server, `euthyna-social-pg` (`rg-euthyna-social`; Postgres 17, Entra sign-in only, the firewall admits Azure services). A separate database from `social`. The app makes its own tables when it starts (`src/Escala/Storage/Database.cs`); so far that is `session_keys`. The extension `vector` is allowed on the server and was made in this database by an administrator, since `mi-escala` can't make one. |
| Storage account `escalaapp` | Standard LRS. Shared keys disabled, no public blob access. Container `documents`, for documents the app may make available to signed-in users. The site reads what is under `site/` and `archive/`; see [Governance](#governance) and [The archive](#the-archive). The PDFs a story in [News](#news) names are under `news/`. Container `record`, which is private and which the site doesn't read: it is the copy of the Escala Record group that Ed's sessions read, and the record documents the site shows are copied from it to `documents`. |
| Key Vault `kv-escala` | Role-based access. Holds the secrets `escala-client-secret` and `apple-signin-key-5A57VL5W3F`, the RSA key `escala-session-keys`, and `escala-apple-push`, the key that signs what is sent to Apple for [Phones](#phones). |
| Azure AI account `search-escala` | In West US 3. Keys disabled. One deployment, `text-embedding-3-large`, as Data Zone Standard, so what it is sent is processed in the United States, at 150,000 tokens a minute. See [The archive](#the-archive). |
| Managed identity `mi-escala` | For the running service. Client ID `be5c78a7-9653-4cb3-8617-3d15d1808f1f`. |
| Managed identity `mi-escala-deploy` | For deploys from GitHub Actions. Client ID `05578f41-24f6-4f79-8c03-49a5014d5e0d`. |

## Grants

**`mi-escala`:**
- Storage Blob Data Contributor on `escalaapp`.
- Key Vault Secrets User on the secret `escala-client-secret`, and Key Vault
  Crypto User on the keys `escala-session-keys` and `escala-apple-push`.
  Nothing else in the vault.
- Cognitive Services OpenAI User on `search-escala`.
- Log Analytics Data Reader on the workspace `log-euthyna-social`, with a
  condition that leaves it one table, `ContainerAppHTTPLogs`, and in it the
  lines of the app `escala`. The workspace has the social service's logs too.
  [Admin](#admin) says what it is for.
- The Microsoft Graph permission `Mail.ReadBasic.All` in Project Euthyna's
  tenant, which reads mail without its bodies. An Exchange application access
  policy keeps it to the mailboxes in the group
  `inside-escala-mail-scope@projecteuthyna.com`: today,
  `hello@insideescala.com`. [Admin](#admin) says what it is for.
- A Postgres role, `mi-escala`, which can connect to `escala` and has USAGE
  and CREATE on its `public` schema. It connects with host
  `euthyna-social-pg.postgres.database.azure.com`, database `escala`,
  username `mi-escala`, and a token for `https://ossrdbms-aad.database.windows.net/.default`
  as the password.

**`mi-escala-deploy`:**
- Container Apps Contributor on `rg-escala`.
- Managed Identity Operator on `mi-escala`.
- A federated credential trusting this repository's `production` environment.
- Nothing on the database or the Postgres server. If a deploy comes to need
  the database, for a migration say, that is a request to Frank.

## From a session

What Ed's Claude Code sessions can reach directly. A session holds no Azure
credential: the cloud environment the session runs in signs each request, as
the service principal `agent-ed`, on its way out. Each row is a grant Frank
made. Anything not listed can't be reached from a session, and is a request
to Frank.

Both containers were listed and read from a session on 2026-12-28. The
sign-in tenant's row was checked with the identity's own token on
2026-12-18, and not yet from a session.

| Resource | Access | Since |
|---|---|---|
| Container `documents` in `escalaapp` | List and read, at `https://escalaapp.blob.core.windows.net/documents`. Send the header `x-ms-version: 2023-11-03`, which Azure requires on a token-signed request. | 2026-12-18 |
| Container `record` in `escalaapp` | List and read, at `https://escalaapp.blob.core.windows.net/record`, with the same header. It is private: nothing from it goes in this repository. | 2026-12-28 |
| The sign-in tenant's configuration | Read, through Microsoft Graph at `https://graph.microsoft.com`: app registrations, user flows and identity providers. A separate `agent-ed`, in the sign-in tenant, holds `Application.Read.All`, `IdentityUserFlow.Read.All` and `IdentityProvider.Read.All`. It can't read users and can't change anything. | 2026-12-18 |

## The address

The site is at `insideescala.com`. It also answers at
`www.insideescala.com` and at `escala.projecteuthyna.com`, the name it had
first and the one residents were given; the site's server sends a request
to either of those on to the same page at `insideescala.com`
(`src/web/next.config.ts`), so a session is only ever kept there. The one
exception is `escala.projecteuthyna.com` by itself, with no path: residents
were given it as the place to take the first survey, so it leads to
`/surveys/resident-app`.

The DNS for both domains is at Porkbun, which Frank holds. The TXT records
carry the Container App's `customDomainVerificationId`, which is how Azure
sees that a name is ours.

| Domain | Type | Host | Value |
|---|---|---|---|
| `insideescala.com` | A | (none) | `20.72.231.202`, the Container Apps environment's address. |
| `insideescala.com` | TXT | `asuid` | The verification ID. |
| `insideescala.com` | CNAME | `www` | `escala.whitewave-c5d00cd8.westus2.azurecontainerapps.io` |
| `insideescala.com` | TXT | `asuid.www` | The verification ID. |
| `projecteuthyna.com` | CNAME | `escala` | `escala.whitewave-c5d00cd8.westus2.azurecontainerapps.io` |
| `projecteuthyna.com` | TXT | `asuid.escala` | The verification ID. |

Each name is bound to the Container App with a certificate Container Apps
issues and renews: `mc-euthyna-social-insideescala-com-2357`,
`mc-euthyna-social-www-insideescala-0425` and
`mc-euthyna-social-escala-projecteu-5701`. The certificates belong to the
environment, so they are in `rg-euthyna-social`, not `rg-escala`. The app
still answers at its own address too, with no redirect.

`insideescala.com` also carries mail, in the Project Euthyna Microsoft 365
tenant; its MX, SPF, DKIM and DMARC records are beside the ones above.

## Sign-in

People sign in through a Microsoft Entra External ID tenant of Escala's own,
separate from the tenant the resources above are in.

| | |
|---|---|
| Tenant | `Escala`, `escalaseattle.onmicrosoft.com`, ID `ba7b8aea-0cf4-49eb-b32c-13a0fb7980fb`. Sign-in pages are at `escalaseattle.ciamlogin.com`. |
| App registration | `Escala`, client ID `83276694-67aa-4150-93de-57360ee3e4f9`. Return addresses `/signin-oidc` and `/signout-callback-oidc`, on `https://insideescala.com`, on `https://escala.projecteuthyna.com`, on the Container App's own address and on `http://localhost:5081`. Its ID tokens carry the `email` and `login_hint` optional claims. |
| What the app may do there | Sign people in, and the Microsoft Graph permission `User.DeleteRestore.All`, which is how someone's account is deleted when they ask. That permission covers every account in the tenant; the app only ever uses it on the account that is signed in. [Admin](#admin) reads accounts with three more: `User.Read.All` for the accounts, `AuditLog.Read.All` for when each last signed in, and `Application.Read.All` for who holds the `Admin` role. All three were granted on 2026-12-28. |
| User flow | `Escala sign-up and sign-in`. Signing up asks for a name and has a required checkbox, kept on the account as `AgreedToTerms`: that the person is 18 or older, agrees to the Terms and has read the Privacy page. |
| Who can sign in | Anyone with an email address, by a one-time code sent to it (the tenant's built-in `Email One Time Passcode` provider); anyone with a Google account, through the identity provider `Google`; anyone with an Apple Account, through the identity provider `Apple`; and work accounts in the Project Euthyna tenant, through the identity provider `Project Euthyna`. An account by itself shows nothing about the building. |

Google sign-in goes through an OAuth client in the Google Cloud project
`Escala` (project ID `escala-518215`, in the `projecteuthyna.com`
organization, which Frank administers): client ID
`206303770445-t4n1k3uuoruudopj91k1bfbor576hagr.apps.googleusercontent.com`,
named `Microsoft Entra External ID`. Its return addresses are the seven on
Microsoft's hostnames that Microsoft's instructions for Google federation
list. Its secret is held by the tenant's `Google` provider and nowhere else;
a new one is made in the Google console and set on the provider. The
project's consent screen has no logo and is not brand-verified, so Google's
page says "to continue to ciamlogin.com".

Apple sign-in goes through the Services ID `com.projecteuthyna.escala.signin`
in Project Euthyna's Apple developer team, `LPYSU3LQ94`, under the App ID
`com.projecteuthyna.escala`. Its return addresses are the three Microsoft's
instructions for Apple list. The key is `5A57VL5W3F`: the tenant's `Apple`
provider has it, and `kv-escala` has it as `apple-signin-key-5A57VL5W3F`.
Microsoft says the credential has to be renewed there every six months; it was
first set on December 31, 2026, so by June 30, 2027.

Someone who picks Apple and whose email already has an account from
an emailed code is asked for a code, and comes in to the account they had. The
two aren't joined, so it is the same each time. Someone who hides their email
from us gets an account of its own.

The app's secret for the tenant is `escala-client-secret` in `kv-escala`,
and ends 2027-12-18. The Container App reads it through a secret of its own,
`signin-client-secret`, that refers to the vault.

The session cookie is sealed with keys the app makes for itself. They are
kept in the `session_keys` table, each wrapped by the vault key
`escala-session-keys`, so the table holds only ciphertext and a restart
doesn't sign anyone out.

The `escala` container has these; the `web` container has none.

| Container App environment variable | Value |
|---|---|
| `SignIn__ClientSecret` | The secret `signin-client-secret`. |
| `Database__Host` | `euthyna-social-pg.postgres.database.azure.com` |
| `SessionKeys__VaultKey` | `https://kv-escala.vault.azure.net/keys/escala-session-keys` |

Outside the Development environment the service refuses to start without all
three.

The return addresses are the site's own, though it is the .NET service that
answers them: the site's server hands `/signin`, `/signout`, `/signin-oidc`,
`/signout-callback-oidc` and everything under `/api` on to it, with the
site's address in the forwarded headers, so the cookies are set there.

Someone who comes back to `/signin-oidc` without having signed in, because
they canceled or because the browser doesn't hold the cookie the sign-in
began with, is sent to `/sign-in-unfinished`, which offers another try. The
request is a redirect in the logs, not an error; why it failed is in the
`escala` container's console log, from `OpenIdConnectHandler`.

### On the app

The iPhone app signs people in through the same pages
(`src/Escala/Accounts/AppSignIn.cs`). It opens `/app/signin` in the phone's own
browser sheet with a challenge, the person signs in as on the site, and the
sheet ends at `https://insideescala.com/app/signed-in` with a code. The phone
gives that address to the app, and to no other, because the site's
`/.well-known/apple-app-site-association` names it. The app trades the code and
the challenge's answer for a token at `/api/app/token`, and sends the token with
each request. No new app registration, user flow or return address was needed.

A code is good once, for two minutes. A token is good until it has gone 180 days
unused, the person signs out, or the account is deleted. The tables `app_codes`
and `app_sessions` keep only a hash of either. A token carries no role, so an
admin is an ordinary member on the app and does the site's work on the site.

The Android app signs in the same way, in the browser's sign-in tab. Android
gives the address to the app when the site's `/.well-known/assetlinks.json`
names it and the certificate Play signs it with.

`AppSignIn__ReturnTo` changes where the sheet ends. It is for a developer's
machine, whose address Apple and Google can't check.

## Roles

Who runs the site is decided in the tenant, and what the people who use it
may do is decided in the app's database. This section is the first;
[Accounts](#accounts) is the second.

What an account may do in running the site comes from the app roles on the
`Escala` app registration in the sign-in tenant. A role is given to an
account there, on the enterprise application's users and groups, and the
tenant puts the roles an account holds in the ID token's `roles` claim.
The app keeps them in the session, so a role given or taken away takes
effect the next time that person signs in. `src/Escala/Accounts/Access.cs`
says what each role allows, and each capability.

| Role | ID | Allows |
|---|---|---|
| `Admin` | `5a60e835-4084-448a-ba1c-d5af0c5ba07b` | [Admin](#admin), surveys that are still drafts, and changing how to join a meeting on Zoom. |

An account needs no role to sign in: the enterprise application does not
require assignment.

## Accounts

The `escala` database keeps a row in `accounts` for anyone the app keeps
something of, by their account's id in the tenant. What an account may do as
someone who uses the site is a row in `account_capabilities` for each
capability it has been given, with when, and by which admin where one gave it.
Nothing else says so. The service looks there on each request, so a change
takes effect at once.

| Capability | Allows |
|---|---|
| `member` | Turning on [Messages](#messages), a profile, what is on a meeting's page beyond its date, the archive, and a link to pass to neighbors. |

`account_settings` has what a person has chosen for themselves. `messages` is
whether they have Messages on, and an account with no row has it off.
`notify_messages` is whether their phones tell them of messages, and is on until
they turn it off. Only the person can change either.

`profiles` has what a member shows neighbors. `membership_requests` has how
someone asked or came to be let in, and gives them nothing itself. Ending a
membership deletes the capability, the settings, the profile, the phones and the request,
and the account's row too unless something in Messages carries their name.

## Admin

`/admin` is for the accounts that hold the `Admin` role. To anyone else its
pages and everything under `/api/admin` are not found. The service's side is
`src/Escala/Admin`.

| Page | What is there |
|---|---|
| `/admin` | Whether the site is working, what is waiting for an admin, unread mail among it, how many people there are, the pages opened, and the recurring jobs. |
| `/admin/people` | Everyone with an account in the sign-in tenant or a membership here, in one list. |
| `/admin/people/<account id>` | What Entra keeps of someone beside what the site keeps. A request to join is answered here, and a membership given or ended. |
| `/admin/invitations` | Invitation codes, and the links members pass to neighbors. Either can be canceled. `/admin` says so when a member's link brings in more than ten people in a day, and nothing is stopped by it. |
| `/admin/surveys`, `/admin/surveys/<name>` | The suggestion box, the log's counts and the block, and each survey's results. |

The accounts are read from Microsoft Graph when a page asks, and no copy is
kept. Where Graph can't be read, the pages say so and show the memberships.

The pages opened are counted from the Container Apps environment's logs, in
`log-euthyna-social`, which are kept for thirty days. `Logs` in
`src/Escala/appsettings.json` names the workspace. A page opened is a request
for `/api/me`, which the site's frame makes once for each page a browser
opens. The service asks the logs for totals only: never an address, an
account, or which page someone opened. Nothing is recorded for these counts,
so the number of people active is the least it can be: those who signed in or
wrote a message in thirty days. Someone who stays signed in and only reads is
not in it.

Sign-ins are counted from the same logs: those that came back from the sign-in
tenant, and those of them that ended on `/sign-in-unfinished`. Three in a day
that didn't finish, with none that did, is shown as something wrong.

Unread mail is counted in the shared mailboxes behind the addresses the site
gives out, which `Mail:Mailboxes` in `src/Escala/appsettings.json` lists. When
`/admin` is opened the service asks Microsoft Graph, as `mi-escala`, for each
inbox's own count of unread messages, and for nothing about a message. An
address with unread mail is under what is waiting, and leads to its mailbox in
Outlook, which opens for whoever has been given it. A mailbox that can't be
read is shown as something wrong. To add one, put it in the group
`inside-escala-mail-scope@projecteuthyna.com` and its address in the list.

A recurring job is a loop inside the service. Each run is noted in `job_runs`,
one row for each job, with when it last started, finished and worked, and what
went wrong if it didn't. A job is late once three of its turns have passed
without a run that worked. There are two: `keep-archive`, every ten minutes,
and `trim-log`, every hour.

## Surveys

A survey is a row in the `surveys` table: a name, which is its address under
`/surveys/`, what it asks, and whether it is a draft, open or closed. What it
asks is kept as one JSON document, in the shape of
[`data/surveys/resident-app.json`](../data/surveys/resident-app.json): the
cover's words, the questions a screen at a time, and the thank-you. A draft is
seen only by the accounts that hold the `Admin` role, an open survey takes
answers from anyone, and a closed one takes none.

The first survey was built into the site before surveys were kept this way.
[`data/first-survey.sql`](../data/first-survey.sql) puts it in the `surveys`
table and copies the answers it already had.

A survey's answers and the suggestion box's notes are kept in the
database with the day they came and nothing about who sent them. A note also
has the page it was written on: the home page's box, the box on an app that
isn't open yet, and the line that ends other pages all put notes in the same
place. A list of
the accounts that have taken each survey, so none takes it twice, says
nothing about when or what they answered. Beside them is a log: for each thing sent, the time, whether it was a survey or a
note, whether it was kept or refused, and a name for the address it came
from. The name is a keyed hash of the address, so the log can count by
source without holding an address; the key is made by the app and kept in
the `sealed_keys` table, sealed the same way the session cookie is. A source
may send ten surveys and thirty notes a day, and a blocked source nothing.
The log is kept for ninety days: the service drops older lines every hour.

The results, the suggestion box, the log's counts and the block are in
[Admin](#admin).

## Governance

The governance section is at `/governance`, for everyone, signed in or not.

What the section shows is kept in the `documents` container, which the
service reads with `mi-escala` each time a page is asked for. The container's
address is in `src/Escala/appsettings.json`.

| Page | Blob |
|---|---|
| `/governance/how-it-works` | `site/how-it-works.json` |
| `/governance/your-part` | `site/roles/your-part.md` |
| `/governance/association` | `site/roles/association.md` |
| `/governance/board` | `site/roles/board.md` |
| `/governance/management-company` | `site/roles/management-company.md` |
| `/governance/declaration` | `site/declaration.html` |
| `/governance/bylaws` | `site/bylaws.html` |
| `/governance/rules` | `site/policies/index.json` |
| `/governance/rules/<name>` | `site/policies/<name>.html` |

A page whose document isn't in the container is not found.

The dates are not in the container. They are in the `escala` database, in
`meetings`, one row for each day: a Board meeting, the owners' annual meeting,
or the day nominations for the Board close. A date has a kind, a time as
Seattle keeps it, a `line`, a place, and what is on its agenda, what was
decided and its other parts, each kept as it was written. `usual_agenda` is
the agenda a Board meeting shows until it has one of its own, and the minutes
are in once a meeting has something decided. For nominations, the place and
the email address are where the form goes. The form, and what the directors
were sent to read before a meeting, are still files: PDFs under `site/` in the
container, which the row names by path. How to join on Zoom is in
`meeting_zoom`, and an admin can change it on the meeting's page.
`/governance` opens on the next date, and on `/governance/how-it-works` where
there is none. Anyone may know what a date is, when it is, its `line`, and
whether its agenda, a way to join on Zoom and its minutes are there. The rest
is sent to members only. The dates are kept through
[the connector](#the-connector).

`site/how-it-works.json` is the section's overview: `{"title", "lead",
"sections": [{"id", "title", "note", "href", "link", "briefs": [{"label",
"title", "about", "href", "link"}]}]}`. `href` is a page under `/governance/`
or an `https` address, and `link` is the words on the way to it; a section or
a brief may have neither. A section or a brief that isn't whole is left out.

Our own pages, the ones under `site/roles/`, are Markdown, and a page's first
heading is its title.

The Declaration, the Bylaws and each rule are the Association's own documents,
kept as HTML in a small form: an `article` that carries the document's title
(`data-title`), the day it took effect (`data-effective`) and its revision
(`data-revision`), holding sections, headings, paragraphs, lists and tables.
The site shows that form as a sheet under the Association's mark, and shows
anything else written into a document as text.

`site/policies/index.json` is the list of rules: `{"rules": [{"slug", "name",
"blurb"}]}`, where `slug` is the rule's name in its address and its blob, and
`blurb` is a few lines on what the rule covers. A rule is on the page once it
is in the list.

## The archive

`/governance/archive` is for members: the documents of the meetings there have
been, by year, and a search of them and the governing documents. A meeting's
own page lists its documents too. The files are shown as they are.

A document found to have sensitive data in it can be blocked, with
`block_records` on [the connector](#the-connector), and opened again with
`unblock_records`. A blocked one stays in the list, with a line that says why
it can't be opened and where else to ask for it. Its file isn't handed out and
a search finds nothing in it. Which are blocked is in the table
`archive_blocked`, and nowhere in this repository.

The records are kept in the `documents` container, under `archive/`:

| Blob | What it is |
|---|---|
| `archive/index.json` | The list: `{"documents": [{"id", "title", "date", "kind", "mark"}]}`, in the order a meeting's documents are to be shown. `kind` is `board`, `special`, `organizational`, `annual` or `budget`. `mark` changes when the document's text does. |
| `archive/text/<id>.json` | What the document says: `[{"number", "text"}]`, one for each page. `number` is null where pages aren't known. |
| `archive/files/<id>.pdf` | The document. |

An `id` is lowercase letters, numbers and hyphens. To add a document, put its
file and text in first and then the list with it in.

The service (`src/Escala/Archive`) reads the list when it starts and every ten
minutes. It cuts each document that is new or changed into passages and keeps
them in `archive_documents` and `archive_passages`, does the same with the
Declaration, the Bylaws and the rules, and takes out what is no longer listed.
It then asks `text-embedding-3-large` for each new passage's meaning, 1,024
numbers, which `vector` keeps and compares. Changing the model means giving
every passage its meaning again: set `meaning` to null in `archive_passages`.

A search asks the model for the meaning of what was typed, and puts together
the passages closest in meaning and those with the same words. When the model
doesn't answer, the words alone are looked for, and the page says so. The site
keeps no record of what is searched for.

## News

The stories in News are for members. `GET /api/news` lists them, the newest
first, and `GET /api/news/{slug}` returns one. To anyone else both are not
found, and the pages show the way in.

A story is a row in `stories`: its day, who it is from, a glyph, a headline, a
line, and its pieces, as JSON. A piece is a text, a letter, dates, a schedule
or contacts (`src/Escala/News/Stories.cs`). It holds what the story says and
nothing of how it looks: the site lays a story out from the pieces it has, for
the screen it is on (`src/web/src/app/news/StoryPage.tsx`). Each time a story
is changed, what it was before is kept in `story_versions`.

A new story is a draft. Only a member who is an admin sees a draft, and it says
that it is one. Stories are written, published and taken back through
[the connector](#the-connector).

The News icon has a dot when a story has come out since the member last opened
News, and it goes when they open the list. `news_opened` keeps that one time
for each member, and nothing of which stories they read. What counts is when a
story was first published, `published_at`, and not its day or a later change
to it. `/api/me` says whether there is something new, and the list says which.

A story can name PDFs by their paths in the `record` container. The site
doesn't read that container: each PDF is copied to the `documents` container,
to `news/` and then the same path, before the story is saved, and a story that
names one with no copy there is refused. The service hands out a PDF that a
story names to the people who can read that story, at
`/api/news/{slug}/documents/{number}`.

## The home page

The question the home page asks is a survey of one question, in `surveys` with
`home` set; the page asks the one opened last. What it says is good to know is
in `good_to_know`: a line, a sentence or two under it, and the days it is shown
from and until, where it has them. The page shows the newest whose days take
today in, and leaves the part out when there is none. Both are kept through
[the connector](#the-connector).

## The connector

The service has an MCP server at `/mcp`, for the people and agents who keep
what changes often on the site: the stories in News, the dates in Governance,
what is good to know, the home page's question, and which of the archive's
documents are blocked. Its tools and what it tells an agent are in
`src/Escala/Connector`. It is stateless, and speaks Streamable HTTP.

A caller needs an Entra ID token carrying the app role `Content.Write` on the
connector's Entra app. That app is in Project Euthyna's own tenant, not the
one residents sign in through, so a resident's account is no way in. No token
is a 401 that points to `/.well-known/oauth-protected-resource/mcp`; a token
without the role is a 403.

Claude and Copilot Studio register themselves and send a `resource`
parameter, and Entra takes neither, so the service stands in front of Entra as
Project Euthyna's other connectors do (`ConnectorSignIn.cs`):
`/.well-known/oauth-authorization-server` names `/api/connector/register`,
which hands every client the same public client, `/api/connector/authorize`,
which redirects to Entra's, and `/api/connector/token`, which is Entra's with
`resource` taken out.

The connector's app is `inside-escala-mcp` (client ID
`5850e5fa-2ce8-44c0-a6d6-2c29c783ae67`), with the scope `access_as_user` and
the role `Content.Write`, and assignment is required, so only a principal that
holds the role gets a token. The public client is `inside-escala-mcp-client`
(client ID `b5e351ee-fe17-45f0-a45d-01c9f09aa2a9`), pre-authorized on that
scope. A callback a client uses has to be a redirect URI on it, in its
public-client platform, and in `ConnectorSignIn.RedirectUris`. `Connector` in
`src/Escala/appsettings.json` names the tenant and the two apps; a service
with no `Connector` has no connector, and `/mcp` is not found.

To connect Claude, add a custom connector with the address
`https://insideescala.com/mcp` and nothing else.

## Messages

Messages are at `/messages`, for members who have turned them on. To anyone
else there is nothing under `/api/messages`. The page asks a member to turn
them on, and tells anyone else how to come in.

Someone with Messages off can't be found, isn't shown in a room and can't be
written to or asked in. Their place in their rooms and conversations is kept
for when they turn them on again, and what they wrote stays, with their name.
Members turn them on or off on their profile.

A conversation is a room or a direct one between two people. A room is open,
or by invitation: an open room can be found and joined, and whoever joins
reads what was said before; a room by invitation is known only to the people
in it and the people asked in, who read only what is said after they join. A
member with Messages on can be found by name, and by unit if they gave one,
and has a profile at `/neighbors/` and their account's id. A room's page is at `/rooms/` and its
id, and its owner can change its name and purpose there. What a blocked person writes is not shown to whoever blocked them.
Anyone
can delete a message they wrote, for everyone in the conversation. Deleting an account
deletes what it wrote, and its direct conversations for both people.

Everything is in the `escala` database: `accounts`, `conversations`, `members`,
`invitations`, `messages`, `blocks` and `notices`. A row in `notices` is one
person still to be told of one message, or told and yet to read it. Reading the
message ends it, and someone who has muted the conversation gets none.

A page that is open hears of a change at `/api/messages/events`, a stream the
service holds open. Each copy of the service listens on the Postgres channel
`escala_messages`, so a change made through one replica reaches the pages
connected to another.

### Phones

The apps on people's phones are told of a message by Apple's push service and
by Firebase Cloud Messaging. This is `src/Escala/Phones`. It is off until the
settings below are there, each company by itself: until then no phone is kept
and nothing is sent. Both companies' are there.

What the companies are given is a phone's token, the ids of the message and its
conversation, how many are unread, and the words "You have a new message." They
aren't given who wrote it or what it says; the app asks
`/api/messages/notices/` and the message's id for that, signed in as whoever's
phone it is.

A row in `phones` is a phone someone is signed in on. The app sends its token to
`/api/phones` each time it opens, and to `/api/phones/forget` at sign-out. A row
in `tellings` is one thing a phone is still to be told, and goes once the
company has taken it. A telling waits two seconds, so what is read at once on an
open page doesn't sound a phone. Each copy of the service listens on the channel
`escala_tellings` and takes what is due for a minute at a time, so no two send
the same one and none is lost when a copy stops. One that fails is tried again
for up to six tries. A phone its company says is gone is forgotten.

When a message a phone was told of is read, deleted, muted or blocked, the phone
is told to look again. The app then asks `/api/messages/notices` for what is
still waiting and clears the rest.

| Setting on the `escala` container | Value |
|---|---|
| `Phones__Apple__App` | The iOS app's bundle id |
| `Phones__Apple__Team` | The Apple developer team's id |
| `Phones__Apple__KeyId` | The id Apple gave the push key |
| `Phones__Apple__VaultKey` | The address of the push key in Key Vault. The vault signs with it, so `mi-escala` needs to sign and nobody can read it out |
| `Phones__Google__Project` | The Firebase project's id |
| `Phones__Google__ServiceAccount` | The Google service account that may send |
| `Phones__Google__Provider` | The Google identity provider that trusts `mi-escala`, from `//iam.googleapis.com/` on |
| `Phones__Google__Scope` | What `mi-escala`'s token is asked for, which the provider expects |

Phones are told of four more things (`src/Escala/Phones/Announcements.cs`): an
invitation to a room, a story in News, a date in Governance the day before, and a
meeting's minutes. A row in `announcements` is one of them, and being there is
what says it has been told. All but invitations wait for the hours from 9 to 8 in
Seattle. The companies are given a row's id and the words "There's something
new."; the app asks `/api/phones/announcements/` and the id for the rest.

Google's side has no key: `mi-escala`'s own token is exchanged for one of
Google's.

## GitHub

Images go to `ghcr.io/projecteuthyna/escala`, which is public. Each commit on `main` has two there: the .NET service, tagged with the commit, and the site's server, tagged `web-` and the commit.

The `production` environment takes deploys from `main` only. The deploy job
runs while the repository variable `DEPLOY` is `true`, which it is.

| Environment variable | Value |
|---|---|
| `AZURE_CLIENT_ID` | `05578f41-24f6-4f79-8c03-49a5014d5e0d` (`mi-escala-deploy`) |
| `AZURE_TENANT_ID` | `396b8025-479d-428b-9ff5-19ab1b5d7648` |
| `AZURE_SUBSCRIPTION_ID` | `a7987d0b-cd01-4cc6-9adb-25aabb0663ea` |
| `AZURE_RESOURCE_GROUP` | `rg-escala` |
| `CONTAINER_APP` | `escala` |
