-- Moves the first survey into the tables every survey is kept in: what it
-- asks, the answers already given, and which accounts have taken it.
--
-- Run it once the service has made those tables, which it does when a version
-- with them first starts. From the repository's root:
--
--   psql "host=<server> dbname=escala user=<role>" -f data/first-survey.sql
--
-- It can be run again: nothing is copied twice, and nothing is removed.
-- survey_responses and survey_accounts are left as they are.

\set ON_ERROR_STOP on
\set definition `cat data/surveys/resident-app.json`

begin;

insert into surveys (slug, definition, state, opened_at)
values ('resident-app', :'definition'::jsonb, 'open', now())
on conflict (slug) do nothing;

insert into survey_answers (id, survey, received_on, answers)
select id, 'resident-app', received_on, jsonb_build_object(
    'wants', wants,
    'uses', jsonb_build_object('picked', to_jsonb(uses), 'other', uses_other),
    'most', matters_most,
    'in-the-way', in_the_way,
    'else', anything_else)
from survey_responses
on conflict (id) do nothing;

insert into survey_takers (survey, account_id, marked_at)
select 'resident-app', account_id, marked_at from survey_accounts
on conflict do nothing;

commit;

select (select count(*) from survey_responses) as answers_before,
       (select count(*) from survey_answers where survey = 'resident-app') as answers_now,
       (select count(*) from survey_accounts) as accounts_before,
       (select count(*) from survey_takers where survey = 'resident-app') as accounts_now;
