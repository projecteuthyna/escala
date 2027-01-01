using Azure.Core;
using Npgsql;

namespace Escala.Storage;

public sealed class DatabaseOptions
{
    /// <summary>The Postgres server. Left empty, the app keeps nothing between restarts: for tests and a laptop only.</summary>
    public string Host { get; set; } = "";
    public string Name { get; set; } = "escala";

    /// <summary>The Postgres role, which is the managed identity's name. It signs in with an Entra token.</summary>
    public string Username { get; set; } = "mi-escala";

    /// <summary>A whole connection string, for a test database that takes a password.</summary>
    public string ConnectionString { get; set; } = "";

    public bool Configured => Host.Length > 0 || ConnectionString.Length > 0;
}

public static class Database
{
    private const long SchemaLock = 0x45_53_43_41_4C_41; // "ESCALA"

    /// <summary>The tables, in the order they were added. A change is appended, never edited.</summary>
    private static readonly string[] Changes =
    [
        """
        create table session_keys (
            id serial primary key,
            name text not null,
            xml text not null,
            created_at timestamptz not null default now()
        );
        """,
        // The survey and the suggestion box. An answer or a note carries the
        // day it came and nothing about who sent it; the log carries when and
        // from which source, and nothing that was written.
        """
        create table survey_responses (
            id uuid primary key default gen_random_uuid(),
            received_on date not null default current_date,
            wants text not null,
            uses text[] not null,
            uses_other text not null,
            matters_most text not null,
            in_the_way text not null,
            anything_else text not null
        );
        create table suggestion_notes (
            id uuid primary key default gen_random_uuid(),
            received_on date not null default current_date,
            note text not null
        );
        create table survey_accounts (
            account_id uuid primary key,
            marked_at timestamptz not null default now()
        );
        create table submission_log (
            id bigserial primary key,
            at timestamptz not null default now(),
            kind text not null,
            source text not null,
            outcome text not null
        );
        create index submission_log_source_at on submission_log (source, at);
        create table blocked_sources (
            source text primary key,
            blocked_at timestamptz not null default now()
        );
        create table sealed_keys (
            name text primary key,
            value text not null
        );
        """,
        // Surveys as data: each is a row holding what it asks, and its answers
        // are kept against it, one entry for each question. survey_responses
        // and survey_accounts, the first survey's own tables, are left as they
        // were; what they hold is moved across by data/first-survey.sql.
        """
        create table surveys (
            slug text primary key,
            definition jsonb not null,
            state text not null default 'draft' check (state in ('draft', 'open', 'closed')),
            created_at timestamptz not null default now(),
            opened_at timestamptz,
            closed_at timestamptz
        );
        create table survey_answers (
            id uuid primary key default gen_random_uuid(),
            survey text not null references surveys (slug),
            received_on date not null default current_date,
            answers jsonb not null
        );
        create index survey_answers_survey on survey_answers (survey, received_on);
        create table survey_takers (
            survey text not null references surveys (slug),
            account_id uuid not null,
            marked_at timestamptz not null default now(),
            primary key (survey, account_id)
        );
        """,
        // Messages. A person is an account that has opened them. A
        // conversation is a room or a direct one between two people. Who is in
        // it is a row for each, with how far they have read and, for a room
        // joined by invitation, the message they came in after. A notice is
        // one person still to be told of one message: the queue that whatever
        // tells people reads from.
        """
        create table people (
            account_id uuid primary key,
            name text not null,
            first_at timestamptz not null default now()
        );
        create table conversations (
            id uuid primary key default gen_random_uuid(),
            kind text not null check (kind in ('room', 'direct')),
            name text not null default '',
            purpose text not null default '',
            open boolean not null default true,
            direct_key text unique,
            created_by uuid references people (account_id) on delete set null,
            created_at timestamptz not null default now(),
            last_at timestamptz not null default now()
        );
        create table members (
            conversation uuid not null references conversations (id) on delete cascade,
            account_id uuid not null references people (account_id) on delete cascade,
            role text not null default 'member' check (role in ('owner', 'member')),
            joined_at timestamptz not null default now(),
            read_to bigint not null default 0,
            sees_from bigint not null default 0,
            primary key (conversation, account_id)
        );
        create index members_account on members (account_id);
        create table invitations (
            conversation uuid not null references conversations (id) on delete cascade,
            account_id uuid not null references people (account_id) on delete cascade,
            invited_by uuid not null references people (account_id) on delete cascade,
            invited_at timestamptz not null default now(),
            primary key (conversation, account_id)
        );
        create table messages (
            id bigserial primary key,
            conversation uuid not null references conversations (id) on delete cascade,
            kind text not null check (kind in ('said', 'joined')),
            author uuid not null references people (account_id) on delete cascade,
            other uuid references people (account_id) on delete set null,
            body text not null default '',
            at timestamptz not null default now()
        );
        create index messages_conversation on messages (conversation, id);
        create table blocks (
            blocker uuid not null references people (account_id) on delete cascade,
            blocked uuid not null references people (account_id) on delete cascade,
            at timestamptz not null default now(),
            primary key (blocker, blocked)
        );
        create table notices (
            id bigserial primary key,
            account_id uuid not null references people (account_id) on delete cascade,
            message bigint not null references messages (id) on delete cascade,
            at timestamptz not null default now(),
            told_at timestamptz
        );
        create index notices_account on notices (account_id, message);
        """,
        // Membership. A row is an account that has asked to be a member: what
        // it asked and wrote, the code made for it, and once it is a member,
        // the name the app keeps for it and what the directory shows of it.
        // A change is a name or a unit a member changed, until it has been seen.
        """
        create table memberships (
            account_id uuid primary key,
            name text not null,
            email text not null default '',
            state text not null check (state in ('asking', 'code', 'member', 'closed')),
            way text not null check (way in ('email', 'desk')),
            wrote text not null,
            note text not null default '' check (note in ('', 'no-email', 'declined', 'ended')),
            code text,
            code_to text not null default '',
            code_expires_on date,
            code_ready_at timestamptz,
            code_tries int not null default 0,
            asked_at timestamptz not null default now(),
            member_at timestamptz,
            closed_at timestamptz,
            welcomed_at timestamptz,
            listed boolean not null default false,
            unit text not null default '',
            shown_email text not null default ''
        );
        create index memberships_state on memberships (state);
        create table membership_changes (
            id bigserial primary key,
            account_id uuid not null references memberships (account_id) on delete cascade,
            what text not null check (what in ('name', 'unit')),
            was text not null,
            became text not null,
            at timestamptz not null default now(),
            seen_at timestamptz
        );
        """,
        // What else a listed member may show: a phone number and a line about themselves.
        """
        alter table memberships
            add column phone text not null default '',
            add column about text not null default '';
        """,
        // An invitation is a code that makes a member of whoever enters it, up
        // to a number of people and until a day. A use is one person who came
        // in by it, kept by name so the count outlasts the account. A member
        // keeps the code they came in by. Wrong guesses are counted by account.
        """
        alter table memberships drop constraint memberships_way_check;
        alter table memberships add constraint memberships_way_check check (way in ('email', 'desk', 'invitation'));
        alter table memberships add column invitation text not null default '';
        create table membership_invitations (
            code text primary key,
            note text not null default '',
            max_uses int not null check (max_uses > 0),
            made_at timestamptz not null default now(),
            expires_on date not null,
            canceled_at timestamptz
        );
        create table membership_invitation_uses (
            id bigserial primary key,
            code text not null references membership_invitations (code),
            account_id uuid,
            name text not null,
            used_at timestamptz not null default now()
        );
        create index membership_invitation_uses_code on membership_invitation_uses (code);
        create table membership_invitation_tries (
            account_id uuid primary key,
            tries int not null default 0
        );
        """,
        // How to join each Board meeting on Zoom. Only members are shown it.
        """
        create table meeting_zoom (
            meeting_on date primary key,
            link text not null,
            number text not null,
            passcode text not null,
            phone text not null,
            changed_at timestamptz not null default now()
        );
        """,
        // The home page. Its question is a survey of one question, answered
        // there and not on a page of its own. A standing room is one the site
        // keeps: anyone may see its name, nobody owns it, and it stays when
        // the last person leaves. The number is its place on the page. An
        // invitation a member made to pass on says whose it is.
        """
        alter table surveys add column home boolean not null default false;
        insert into surveys (slug, definition, state, opened_at, home) values (
            'good-neighbor',
            '{"title": "What makes a good neighbor?", "steps": [{"questions": [{"id": "answer", "kind": "choose-one",
              "ask": "What makes a good neighbor?", "options": [
                {"id": "friendly-hello", "label": "A friendly hello"}, {"id": "helping-hand", "label": "A helping hand"},
                {"id": "little-quiet", "label": "A little quiet"}, {"id": "good-recommendation", "label": "A good recommendation"}]}]}]}',
            'open', now(), true);
        alter table conversations add column standing int unique;
        insert into conversations (id, kind, name, purpose, standing) values
            ('8c5e7faf-391c-4398-9d86-4154bc2dab86', 'room', 'Building matters', 'What’s going on, and what we make of it', 1),
            ('4b4e8bbb-1657-4b5b-acc3-f14eda0ae1eb', 'room', 'Recommendations', 'Plumbers, cleaners, dog walkers', 2);
        alter table membership_invitations add column made_by uuid;
        create index membership_invitations_made_by on membership_invitations (made_by);
        """,
        // Which accounts have taken a survey, and no longer when. An answer
        // carries its day, so a time beside an account could tell whose it was.
        """
        alter table survey_takers drop column marked_at;
        alter table survey_accounts drop column marked_at;
        """,
        // The dates in Governance and what the home page says is good to know,
        // which change too often to be files. A meeting is known by its day.
        // What is on its agenda, what was decided and its other parts are
        // kept as they are written; its form and what the directors were sent
        // are files in the documents container, by their paths there. How to
        // join on Zoom stays in meeting_zoom. Good to know is shown from one
        // day until another, or always where neither is given.
        """
        create table meetings (
            held_on date primary key,
            kind text not null default 'board' check (kind in ('board', 'annual', 'nominations')),
            starts time,
            line text,
            place text,
            earlier text,
            email text,
            raised text,
            form text,
            package text,
            agenda jsonb,
            decided jsonb,
            parts jsonb,
            changed_at timestamptz not null default now()
        );
        create table usual_agenda (
            kind text primary key check (kind = 'board'),
            items jsonb not null
        );
        create table good_to_know (
            id bigserial primary key,
            title text not null,
            body text not null,
            shows_from date,
            shows_until date,
            created_at timestamptz not null default now()
        );
        insert into good_to_know (title, body) values
            ('You can go to a Board meeting on Zoom.', 'The dates are on the calendar here, with the link once you’re signed in.');
        """,
        // The archive. A document is one of a meeting's, by the day and the
        // kind of meeting, or one the Association is governed by, by the page
        // it is on. A passage is a few sentences of one, with the page or the
        // part it is in, its words to be looked for and its meaning as
        // numbers. The mark says what a document was made from. There are few
        // enough passages to compare with every one, so the meaning has no index.
        // Azure refuses `create extension` to the service's role even where the
        // extension is there already, so it is asked for only where it isn't.
        """
        do $$ begin
            if not exists (select 1 from pg_extension where extname = 'vector') then
                create extension vector;
            end if;
        end $$;
        create table archive_documents (
            id text primary key,
            title text not null,
            held_on date,
            kind text not null,
            href text,
            place int not null,
            mark text not null
        );
        create table archive_passages (
            id bigserial primary key,
            document text not null references archive_documents (id) on delete cascade,
            page int,
            anchor text,
            heading text not null default '',
            body text not null,
            words tsvector not null generated always as (to_tsvector('english', heading || ' ' || body)) stored,
            meaning halfvec(1024)
        );
        create index archive_passages_document on archive_passages (document);
        create index archive_passages_words on archive_passages using gin (words);
        """,
        // A member an admin added, who asked for nothing and used no code. And
        // how each of the service's recurring jobs last went, for the admin pages.
        """
        alter table memberships drop constraint memberships_way_check;
        alter table memberships add constraint memberships_way_check check (way in ('email', 'desk', 'invitation', 'added'));
        create table job_runs (
            name text primary key,
            started_at timestamptz,
            finished_at timestamptz,
            succeeded_at timestamptz,
            failure text not null default ''
        );
        """,
        // An account is anyone the app keeps something of, by their id in the
        // tenant: the name they go by, and the email they sign in with. What
        // it may do is a row for each capability it has been given, and
        // nothing else says so. What the person has chosen for themselves is
        // in its settings: none yet is Messages off, for everyone, until they
        // turn it on. A profile is what a member shows neighbors. A request is
        // how someone asked or came to be let in, and gives them nothing itself.
        """
        alter table people rename to accounts;
        alter table accounts add column email text not null default '';
        insert into accounts (account_id, name, email) select account_id, name, email from memberships
            on conflict (account_id) do update set name = excluded.name, email = excluded.email;

        create table account_capabilities (
            account_id uuid not null references accounts (account_id) on delete cascade,
            capability text not null check (capability in ('member')),
            given_at timestamptz not null default now(),
            given_by uuid,
            primary key (account_id, capability)
        );
        insert into account_capabilities (account_id, capability, given_at)
            select account_id, 'member', coalesce(member_at, now()) from memberships where state = 'member';

        create table profiles (
            account_id uuid primary key references accounts (account_id) on delete cascade,
            unit text not null default '',
            email text not null default '',
            phone text not null default '',
            about text not null default ''
        );
        insert into profiles (account_id, unit, email, phone, about)
            select account_id, unit, shown_email, phone, about from memberships where state = 'member';

        create table account_settings (
            account_id uuid primary key references accounts (account_id) on delete cascade,
            messages boolean not null default false
        );

        delete from membership_changes c where not exists (select 1 from profiles p where p.account_id = c.account_id);
        alter table membership_changes drop constraint membership_changes_account_id_fkey;
        alter table membership_changes add foreign key (account_id) references profiles (account_id) on delete cascade;

        alter table memberships rename to membership_requests;
        alter table membership_requests drop constraint memberships_state_check;
        update membership_requests set state = 'accepted' where state = 'member';
        alter table membership_requests add constraint membership_requests_state_check check (state in ('asking', 'code', 'accepted', 'closed'));
        alter table membership_requests add foreign key (account_id) references accounts (account_id) on delete cascade;
        alter table membership_requests
            drop column name, drop column email, drop column member_at, drop column welcomed_at, drop column listed,
            drop column unit, drop column shown_email, drop column phone, drop column about;
        """,
        // A member's own link lets in as many as they pass it to, until it is
        // turned off. It can say who it is from; one made before that doesn't
        // until its member says so.
        """
        alter table membership_invitations alter column max_uses drop not null;
        alter table membership_invitations alter column expires_on drop not null;
        alter table membership_invitations add column named boolean not null default false;
        update membership_invitations set max_uses = null, expires_on = null where made_by is not null;
        """,
        // A note says which page it was written on; those before this were all
        // written on the home page.
        """
        alter table suggestion_notes add column page text not null default '/';
        """,
        // The stories in News. A story's pieces are what it says, each with its
        // kind, and its documents are named by their paths in the record container. What a
        // story was before each change stays in story_versions.
        """
        create table stories (
            slug text primary key,
            day date not null,
            source text not null,
            glyph text not null,
            headline text not null,
            line text,
            pieces jsonb not null,
            documents jsonb not null default '[]',
            origin text,
            live boolean not null default false,
            made_at timestamptz not null default now(),
            changed_at timestamptz not null default now()
        );
        create table story_versions (
            id bigserial primary key,
            slug text not null references stories (slug) on delete cascade,
            story jsonb not null,
            kept_at timestamptz not null default now()
        );
        create index story_versions_slug on story_versions (slug);
        """,
        // When a story first came out, and when each member last had News open.
        """
        alter table stories add column published_at timestamptz;
        update stories set published_at = now() where live;
        create table news_opened (
            account_id uuid primary key references accounts (account_id) on delete cascade,
            opened_at timestamptz not null default now()
        );
        """,
        // The archive's documents that are listed and can't be opened or searched.
        // It stands by itself, so a block outlives its document leaving the list
        // and coming back.
        """
        create table archive_blocked (
            document text primary key,
            blocked_at timestamptz not null default now()
        );
        """,
        // The phones with the app on them, and what each is still to be told.
        // A telling of a message goes when the notice of it does. One with no
        // notice has the phone look again at what it shows of a conversation.
        // Someone who has muted a conversation gets no notices of it.
        """
        create table phones (
            id uuid primary key default gen_random_uuid(),
            account_id uuid not null references accounts (account_id) on delete cascade,
            system text not null check (system in ('ios', 'android')),
            token text not null unique,
            sandbox boolean not null default false,
            added_at timestamptz not null default now(),
            seen_at timestamptz not null default now()
        );
        create index phones_account on phones (account_id);
        create table tellings (
            id bigserial primary key,
            phone uuid not null references phones (id) on delete cascade,
            notice bigint references notices (id) on delete cascade,
            conversation uuid not null,
            tries int not null default 0,
            made_at timestamptz not null default now(),
            due_at timestamptz not null
        );
        create index tellings_due on tellings (due_at);
        create index tellings_notice on tellings (notice);
        create index tellings_phone on tellings (phone);
        create index notices_message on notices (message);
        alter table members add column muted boolean not null default false;
        alter table account_settings add column notify_messages boolean not null default true;
        """,
        // Signing in on the app. A token and a code are each kept as a hash,
        // so neither can be read out of here and used.
        """
        create table app_sessions (
            hash bytea primary key,
            account_id uuid not null,
            name text not null,
            email text not null,
            made_at timestamptz not null default now(),
            used_at timestamptz not null default now()
        );
        create index app_sessions_account on app_sessions (account_id);
        create table app_codes (
            hash bytea primary key,
            challenge text not null,
            account_id uuid not null,
            name text not null,
            email text not null,
            made_at timestamptz not null default now()
        );
        """,
        // What phones are told of beside messages: an invitation to a room,
        // a story in News, a date tomorrow, and a meeting's minutes. Each is
        // told once, which is what being here says. What is already out when
        // this is first run has been told.
        """
        create table announcements (
            id uuid primary key default gen_random_uuid(),
            kind text not null check (kind in ('invitation', 'story', 'date', 'minutes')),
            about text not null,
            account_id uuid references accounts (account_id) on delete cascade,
            made_at timestamptz not null default now(),
            unique nulls not distinct (kind, about, account_id)
        );
        insert into announcements (kind, about) select 'story', slug from stories where published_at is not null;
        insert into announcements (kind, about) select 'minutes', held_on::text from meetings where decided is not null;
        alter table tellings alter column conversation drop not null;
        alter table tellings add column announcement uuid references announcements (id) on delete cascade;
        create index tellings_announcement on tellings (announcement);
        alter table account_settings add column notify_news boolean not null default true;
        alter table account_settings add column notify_governance boolean not null default true;
        """,
        // The messages people have asked us to look at. A report points at the
        // message, so deleting the message deletes the report of it.
        """
        create table reports (
            message bigint not null references messages (id) on delete cascade,
            account_id uuid not null references accounts (account_id) on delete cascade,
            at timestamptz not null default now(),
            done_at timestamptz,
            primary key (message, account_id)
        );
        """,
    ];

    /// <summary>
    /// The data source for the app's database. It signs in as the managed
    /// identity with an Entra token for a password, so there is no password to keep.
    /// </summary>
    public static NpgsqlDataSource Connect(DatabaseOptions options, TokenCredential credential)
    {
        if (options.ConnectionString.Length > 0)
        {
            return NpgsqlDataSource.Create(options.ConnectionString);
        }
        var builder = new NpgsqlDataSourceBuilder(new NpgsqlConnectionStringBuilder
        {
            Host = options.Host, Database = options.Name, Username = options.Username,
            SslMode = SslMode.VerifyFull, MaxPoolSize = 10, Timeout = 15, CommandTimeout = 30,
        }.ConnectionString);
        var scope = new TokenRequestContext(["https://ossrdbms-aad.database.windows.net/.default"]);
        builder.UsePasswordProvider(
            _ => credential.GetToken(scope, default).Token,
            async (_, cancellationToken) => (await credential.GetTokenAsync(scope, cancellationToken)).Token);
        return builder.Build();
    }

    /// <summary>Makes the tables, if they aren't there. Safe to call again, and from several copies at once.</summary>
    public static Task PrepareAsync(NpgsqlDataSource database, CancellationToken cancellationToken) => PrepareAsync(database, Changes.Length, cancellationToken);

    /// <summary>The same, stopping at one of the changes, so a test can put rows in the tables as they were before the next.</summary>
    public static async Task PrepareAsync(NpgsqlDataSource database, int last, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await Run(connection, $"select pg_advisory_xact_lock({SchemaLock})", cancellationToken);
        await Run(connection, "create table if not exists escala_schema (version int primary key, applied_at timestamptz not null default now())", cancellationToken);
        await using var read = new NpgsqlCommand("select coalesce(max(version), 0) from escala_schema", connection);
        var applied = (int)(await read.ExecuteScalarAsync(cancellationToken))!;
        for (var version = applied + 1; version <= last; version++)
        {
            await Run(connection, Changes[version - 1], cancellationToken);
            await Run(connection, $"insert into escala_schema (version) values ({version})", cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task Run(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
