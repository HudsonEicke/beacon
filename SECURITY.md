# Security Policy

Beacon is a messaging app, so people trust it with private conversations. If you find a security problem, please report it privately so it can be fixed before anyone can take advantage of it.

## Supported versions

Only the [latest release](https://github.com/HudsonEicke/beacon/releases/latest) gets security fixes. That's what [beaconchat.org](https://beaconchat.org) runs. If you run your own instance, update to it promptly.

Fixes ship in a new release. Older versions don't get backported fixes.

## Reporting a vulnerability

**Please don't report vulnerabilities in public issues, discussions or pull requests.**

Report them privately in either of these ways:

- **GitHub (preferred):** [open a private vulnerability report](https://github.com/HudsonEicke/beacon/security/advisories/new). Only the maintainers can see it, and we can work on the fix together in a private fork.
- **Email:** security@beaconchat.org

Please include:

- what the problem is and what an attacker could do with it
- steps to reproduce it, or a proof of concept
- the commit or version you tested
- any ideas you have for fixing it

If you used AI tools to find the problem or write the report, say so, and confirm the problem on a real instance yourself before sending it. Unconfirmed AI-generated reports are closed without a reply. See [AI use](CONTRIBUTING.md#ai-use).

## What to expect

Beacon is maintained by one person, so these are honest limits rather than a service agreement:

- **Within 14 days:** a reply confirming the report was received, and a first assessment of whether it's a vulnerability.
- **Within 60 days:** a fix for any confirmed vulnerability of medium severity or higher. Critical ones are fixed as fast as possible.
- **Along the way:** updates as the fix progresses, and a heads-up before anything is published.

If a report turns out not to be a vulnerability, you'll get an explanation of why.

## Disclosure

Beacon follows coordinated disclosure:

1. The fix is made privately, and you're welcome to review it.
2. The fix is released.
3. A [GitHub Security Advisory](https://github.com/HudsonEicke/beacon/security/advisories) is published, with a CVE requested through GitHub when the issue warrants one. Release notes mention every security fix.

You'll be credited in the advisory unless you'd rather stay anonymous. Please keep the details private until the advisory is published. If a fix takes longer than 90 days, we'll agree on a disclosure date together.

There's no bug bounty.

## Scope

**In scope:** the code and default configuration in this repository, including:

- the API and SignalR hub (`Backend/`)
- the web app (`Frontend/`)
- the Dockerfiles, Compose file and Caddy configuration
- the deploy and backup scripts (`deploy/`)

**Out of scope:**

- denial-of-service attacks or high-volume automated scanning
- social engineering, phishing, or physical attacks
- problems caused by how someone set up their own instance, such as a weak `.env` secret or an exposed port
- vulnerabilities in dependencies that don't affect Beacon. Please report those to the dependency's maintainers.
- missing security headers or best practices with no demonstrated way to exploit them

## Testing

**Test against your own instance, never against beaconchat.org.** Beacon is self-hostable, so you can run a copy locally by following the [README](README.md#run-it-locally) and test it as hard as you like. beaconchat.org has real users, and testing there puts their data and the service at risk.

## Safe harbor

If you research in good faith and follow this policy, we won't pursue legal action against you or ask anyone else to. Good faith means:

- you don't access, change or delete other people's data. If you come across any by accident, stop, don't keep a copy, and report it.
- you don't disrupt the service for others
- you give us reasonable time to fix the problem before telling anyone else

## Staying up to date

If you run your own instance, follow security fixes by watching this repository: **Watch → Custom → Releases** and **Security alerts**. Published advisories are listed on the [Security tab](https://github.com/HudsonEicke/beacon/security/advisories).
