# Contributing to Beacon

Thanks for wanting to help. Beacon is a chat app that anyone can host themselves, and contributions of all sizes are welcome: bug reports, fixes, docs, tests and features.

Beacon is maintained by one person. This guide explains how to contribute in a way that gets your work reviewed and merged quickly.

## Where things go

- **Questions and help** with running or using Beacon: [Discussions → Q&A](https://github.com/HudsonEicke/beacon/discussions/categories/q-a)
- **Ideas** that aren't ready to be an issue yet: [Discussions → Ideas](https://github.com/HudsonEicke/beacon/discussions/categories/ideas)
- **Bugs and feature requests:** [open an issue](https://github.com/HudsonEicke/beacon/issues/new/choose)
- **Security vulnerabilities:** never in public. Follow [SECURITY.md](SECURITY.md).

Everyone taking part is expected to follow the [Code of Conduct](CODE_OF_CONDUCT.md).

## Before you start

**Features and big changes need an issue first.** Open one, or comment on an existing one, and wait until the approach is agreed before you start. This avoids spending time on something that can't be merged. Small fixes, typos and docs changes can go straight to a pull request.

**Claim an issue before working on it.** Comment that you'd like to take it, and it will be assigned to you. If there's no pull request or update after about two weeks, the issue is open to others again. Issues labelled [`good first issue`](https://github.com/HudsonEicke/beacon/labels/good%20first%20issue) are a good place to start.

**These won't be accepted without agreement in an issue first:**

- renaming the codebase. The product is called Beacon, but the code keeps the name `Messaging_App`
- large refactors, reformatting, or moving code that isn't part of an agreed issue
- new dependencies, packages or services
- features that only work with one company's hosted service. Anyone should be able to run their own Beacon with nothing but a server.

## Setting up

You need Docker, the .NET 10 SDK and Node 24.

- [Run it locally](README.md#run-it-locally) starts the whole app with Docker Compose.
- To work on one part with hot reload, see [Backend/README.md](Backend/README.md) or [Frontend/README.md](Frontend/README.md).
- [docs/testing.md](docs/testing.md) explains how to run and write each kind of test.

## Making changes

1. Fork the repo and create a branch from `main`, named for the kind of change: `feature/…`, `fix/…`, `docs/…` or `chore/…`.
2. Keep each pull request to one change. Unrelated fixes go in their own pull requests.
3. **Add tests.** New features come with tests. A bug fix comes with a test that fails without the fix.
4. **Database changes are always a new migration.** Never edit an existing migration, since running servers have already applied it. See [docs/database-migrations.md](docs/database-migrations.md).
5. Update the docs if your change affects how Beacon is set up, used or developed.
6. Run the lint, build and tests before opening the pull request. [docs/testing.md](docs/testing.md#4-running-everything) has the commands for everything.

### Code conventions

Follow the style of the code around your change. Formatting such as indentation and line endings is set in [.editorconfig](.editorconfig), which most editors apply automatically. In particular:

- **C#:**
  - use explicit types instead of `var`;
  - give lambda parameters descriptive names (`member => member.userID`, not `x => x.userID`);
  - response DTOs are named `…Result` and live in plural feature folders (`Models/DTOs/Servers/`).
- **API routes:** use plural nouns (`/servers/{id}/members`), and `PATCH` for partial updates.
- **SQL:** use `VARCHAR(n)` with a sensible limit instead of `TEXT`.
- **Comments:** only where the code doesn't explain itself. Explain the why in the pull request instead.

## Pull requests

- **Write the title as a commit message, starting with a verb:** "Fix unread count after leaving a server", "Add typing indicator to group chats". Pull requests are squash merged, so the title becomes the commit on `main` and the line in the release notes.
- **Fill in the template,** including the AI use section.
- **CI must pass.** The required check is called **CI passed**. It runs the backend, frontend and end-to-end tests that your change affects.
- **Labels** for the release notes are added by the maintainer.

Reviews are best effort. The aim is a reply within about a week. If you haven't heard back after that, a polite comment on the pull request is welcome.

## AI use

You may use AI tools such as GitHub Copilot, Claude or ChatGPT, under these rules:

- **Disclose it.** Every pull request says whether AI tools were used, and which ones. The pull request template has a section for this.
- **You're responsible for every line.** Read, understand and test everything you submit, and be ready to explain any part of it in review. "The AI wrote it" isn't an answer to a review question.
- **Issues and reports too.** If an AI tool helped write a bug report, feature request or security report, say so, and check it against the real app yourself before sending it. Reports that are clearly unchecked AI output, such as a bug in code that doesn't exist, will be closed without a reply.

Coding agents pick up the project's rules from [AGENTS.md](AGENTS.md). Claude Code reads it through `CLAUDE.md`. Personal instructions belong in a `CLAUDE.local.md`, which git ignores.

The maintainer uses AI tools on Beacon too, under the same rules: nothing is merged until it has been reviewed and understood.

## License

Beacon is licensed under [Apache-2.0](LICENSE). By submitting a contribution, you agree that it's licensed under the same terms, as section 5 of the license describes. There's no separate agreement to sign.
