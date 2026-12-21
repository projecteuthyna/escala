# escala

The Escala web app, for Escala Condominium. Frank Byrum is the product owner.
Ed works here from Claude cloud sessions, and Kit from Frank's Mac.

- **The repository is public.** Nothing about a resident, a unit or the
  building's private business goes in a commit, an issue, a pull request or
  a workflow log. Tests use made-up data.
- **Our deliberations stay out of it.** Options we weighed, open questions,
  plans and design notes go in the private `projecteuthyna/design`
  repository. What is committed here says what the app is, not how we got
  there.
- **`main` takes pull requests only, and a merge to `main` deploys.**
- **The design system is the artifact** at
  https://claude.ai/artifact/D3h5Z7yQVn65HyfGBtqrDS, and it changes there
  over time. This repository holds only what is needed to serve the pages:
  the tokens, styles, components, fonts and
  marks in `src/web/design`, written there
  from the artifact by `src/web/sync-design.mjs` and never edited by hand.
  The design system's documentation, and everything else that goes with
  it, lives only in the artifact.
