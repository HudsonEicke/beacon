# Deployment

Production runs **releases**, not every commit. Two workflows share the work:

- **Publish** (`.github/workflows/publish.yml`) runs on every push to `main`. It tests the commit and publishes images tagged with the commit SHA and `edge`, but deploys nothing. Pushes that only change docs, Markdown files, the Postman collection or the license are skipped.
- **Release** (`.github/workflows/release.yml`) is started by hand. It tests `main` again, builds images with the version built in, signs their provenance and SBOMs, creates the Git tag and GitHub Release, and deploys.

```
push to main ──→ Publish: tests ─→ images :<sha>, :edge

Release (by hand, version X.Y.Z)
  check: X.Y.Z is new and newer than the last release
  ├─ Backend tests  ─┐
  ├─ Frontend tests ─┼─→ publish: build with version X.Y.Z, push :X.Y.Z, make SBOMs and signed provenance
  └─ E2E tests ──────┘     │         and SBOM attestations, then move :X.Y, :X (from 1.0) and :latest
                           └─→ release: tag vX.Y.Z and GitHub Release with generated notes, SBOMs and provenance
                                └─→ deploy: SSH to the server, which runs beacon-deploy vX.Y.Z
```

## Releasing

1. Make sure `main` has everything that should ship, and that its latest Publish run passed.
2. In the Actions tab, open **Release → Run workflow**, keep the branch on `main`, and enter the version without the `v`, e.g. `0.2.0`.
3. When the run finishes, check the new GitHub Release's notes, and the version at the bottom of **User settings** on beaconchat.org.

Versions follow [SemVer](https://semver.org). While Beacon is on 0.x:

- **0.Y.0** (minor) for new features, and for anything self-hosters need to act on, such as a new required setting
- **0.Y.Z** (patch) for fixes only

From 1.0 on, a major version is for breaking changes, such as a removed setting or an API change that breaks older clients.

The release notes are grouped by PR label, as set in `.github/release.yml`: `breaking`, `security`, `enhancement`, `bug`, `documentation` and `dependencies`. Label PRs before merging them. A PR without one of these labels is listed under "Other changes". Every security fix needs the `security` label, so self-hosters can see it.

## What the server does

`deploy/beacon-deploy.sh` (installed as `/usr/local/sbin/beacon-deploy`):

1. checks that the release tag exists and is on `origin/main`, and refuses anything else
2. runs the backup service, and stops if the backup fails
3. checks out the tag (detached), so `compose.yaml` matches the images
4. writes `BEACON_VERSION=X.Y.Z` to `release.env` (`.env` is never touched)
5. pulls the `api` and `web` images for that version and restarts them. The API applies any new [migrations](database-migrations.md) as it starts.
6. waits up to a minute for `/api/health` to return 200 over HTTPS
7. checks that `/api/version` reports the new version, so the new image is the one running
8. removes images that have been unused for a week

Releases run one at a time. The repo is public, so **workflow logs are public**. The deploy script prints its steps but never the app's logs.

## Provenance and SBOMs

For each image, the publish job creates:

- an **SBOM** (`beacon-api.spdx.json`, `beacon-web.spdx.json`): every package in the image, from the OS packages to NuGet and npm, made with Syft
- a signed **provenance attestation**: which workflow, commit and run built the image, signed through GitHub with Sigstore
- a signed **SBOM attestation**, which ties the SBOM to the image

Both attestations are stored next to the image in GHCR. The SBOMs and the provenance bundles (`beacon-api.intoto.jsonl`, `beacon-web.intoto.jsonl`) are also attached to the GitHub Release. They have to be attached as the release is created, since files can't be added to an immutable release afterwards. Anyone can check an image with `gh attestation verify`; see [self-hosting.md](self-hosting.md#verifying-a-release).

## Rolling back

In the Actions tab, open the Release run of the version you want, then **Re-run jobs → deploy**. Only the deploy job runs again. The images and tag already exist, so nothing is rebuilt.

A rollback doesn't undo migrations, so the older version runs against the newer schema. See the rules in [database-migrations.md](database-migrations.md).

After 0.2.0, don't roll back further than 0.1.2: older versions can't read messages encrypted with AES-GCM. See [message encryption](self-hosting.md#8-message-encryption).

## When a release fails

- **At "check":** the version was already released, isn't newer than the last release, or isn't in `X.Y.Z` form. Run it again with a valid version.
- **Tests:** nothing was pushed, tagged or deployed. Fix `main` and run the release again with the same version.
- **Publish:** nothing was tagged or deployed, and `latest` didn't move, but the `X.Y.Z` images may already be in GHCR. Fix the cause and run the release again with the same version. Its `X.Y.Z` images are rebuilt and replaced, which is fine since that version was never released.
- **Deploy, before "Starting":** the release exists but production didn't change. Fix the cause and re-run the deploy job.
- **Health or version check failed:** the new version is running but not healthy, or an old image is still running. On the server, check `sudo docker compose logs api`, then fix forward with a new release or roll back.

## Running Compose by hand on the server

Compose reads only `.env` by default, so plain `docker compose up -d` uses the `latest` images, from the newest release. To stay on the deployed release, pass both files:

```sh
sudo docker compose --env-file .env --env-file release.env up -d
```

`git status` on the server shows a detached HEAD at the release tag. That's expected. Don't `git pull` there, because the deploy script manages the checkout.

## Updating the deploy script

The server runs its own copy of `deploy/beacon-deploy.sh`, so a change to it reaches the server only when you install it again. Install it from `main` after the change is merged:

```sh
cd ~/beacon
git fetch origin main
git show origin/main:deploy/beacon-deploy.sh > /tmp/beacon-deploy.sh
sudo install -m 755 -o root -g root /tmp/beacon-deploy.sh /usr/local/sbin/beacon-deploy
rm /tmp/beacon-deploy.sh
```

## One-time setup

### Server

Copy `deploy/beacon-deploy.sh`, `deploy/deploy.env.example` and `deploy/beacon-deploy.sudoers` from the repo, then install them:

```sh
sudo install -m 755 -o root -g root deploy/beacon-deploy.sh /usr/local/sbin/beacon-deploy
sudo install -d -m 700 /etc/beacon
sudo install -m 600 deploy/deploy.env.example /etc/beacon/deploy.env
sudo nano /etc/beacon/deploy.env
sudo visudo -cf deploy/beacon-deploy.sudoers
sudo install -m 440 -o root -g root deploy/beacon-deploy.sudoers /etc/sudoers.d/beacon-deploy
```

The sudoers file must be installed **without a dot in its name**, or sudo ignores it.

Create the `deploy` user. It has no password and isn't in the `docker` group (membership there is equivalent to root). It can only run `beacon-deploy`.

```sh
sudo adduser --disabled-password --gecos "" deploy
sudo install -d -m 700 -o deploy -g deploy /home/deploy/.ssh
```

Create a key for GitHub Actions. It has no passphrase, since nobody is there to type one:

```sh
ssh-keygen -t ed25519 -N "" -C github-actions-deploy -f ~/github-deploy
cat ~/github-deploy.pub
sudo nano /home/deploy/.ssh/authorized_keys
```

In `authorized_keys`, put the public key after these options, all on one line:

```
restrict,command="sudo /usr/local/sbin/beacon-deploy \"$SSH_ORIGINAL_COMMAND\"" ssh-ed25519 AAAA... github-actions-deploy
```

`command=` makes every login with this key run the deploy script and nothing else. `restrict` turns off terminals and forwarding.

```sh
sudo chown deploy:deploy /home/deploy/.ssh/authorized_keys
sudo chmod 600 /home/deploy/.ssh/authorized_keys
```

If `/etc/ssh/sshd_config.d/` has an `AllowUsers` line, add `deploy` to it and restart SSH.

Check that the key works and is locked down:

```sh
ssh -i ~/github-deploy -o IdentitiesOnly=yes deploy@<server-ip>
```

It should print `usage: beacon-deploy <release tag, e.g. v1.2.3>` and disconnect. If you're asked for a password, or get a shell, the key or its options aren't set up right.

### GitHub

In the repo's **Settings → Environments**, create `production`:

- **Deployment branches and tags:** Selected branches and tags → `main`
- **Secrets:**
  - `DEPLOY_SSH_KEY`: the whole private key, from `cat ~/github-deploy`
  - `DEPLOY_KNOWN_HOSTS`: the server's host key, built on the server so it can be trusted:
    ```sh
    echo "<server-ip> $(cut -d' ' -f1,2 /etc/ssh/ssh_host_ed25519_key.pub)"
    ```
- **Variables:** `DEPLOY_HOST` = `<server-ip>`

Then delete the key from the server, since GitHub has the only copy it needs:

```sh
shred -u ~/github-deploy ~/github-deploy.pub
```

### Container images

The first publish creates the `beacon-api` and `beacon-web` packages. They take the repo's visibility, so in this public repo they're public, and the server pulls them without logging in. Nothing needs setting up.

If the packages are private (for example, published from a private fork), the deploy fails at "Pulling images". For each package, go to **Package settings → Change visibility → Public**, then re-run the deploy job.
