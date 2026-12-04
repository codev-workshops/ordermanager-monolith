# Releasing OrderManager

Releases are automated with GitHub Actions. Versions follow [Semantic Versioning](https://semver.org/)
and are stored as git tags (`vMAJOR.MINOR.PATCH`). The next version, `CHANGELOG.md` and the release
notes are all derived from [Conventional Commits](https://www.conventionalcommits.org/) by
[git-cliff](https://git-cliff.org/) using [`cliff.toml`](cliff.toml).

| Piece | Where |
|---|---|
| Changelog generation | [`.github/workflows/changelog.yml`](.github/workflows/changelog.yml) |
| Version, tag, Docker image, GitHub Release | [`.github/workflows/release.yml`](.github/workflows/release.yml) |
| PR title check (Conventional Commits) | [`.github/workflows/pr-title.yml`](.github/workflows/pr-title.yml) |
| git-cliff config (commit groups, bump rules) | [`cliff.toml`](cliff.toml) |
| Container image definition | [`Dockerfile`](Dockerfile) |

## 1. Write Conventional Commits

Every commit that lands on `main` should look like `type(optional scope): summary`. PRs are
normally squash-merged, so the **PR title** becomes that commit; the `PR title` check enforces it.

| Commit | Changelog section | Version bump |
|---|---|---|
| `feat: ...` | Features | minor (`1.4.2` → `1.5.0`) |
| `fix: ...`, `perf: ...` | Bug Fixes, Performance | patch (`1.4.2` → `1.4.3`) |
| `refactor`, `docs`, `test`, `build`, `ci`, `style`, `chore`, `revert` | own section | patch |
| `feat!: ...` or a `BREAKING CHANGE:` footer | marked **BREAKING** | major (`1.4.2` → `2.0.0`) |

Commits that don't follow the format are left out of the changelog. `chore(changelog)` and
`chore(release)` commits are always skipped. The first release, with no tag yet, is `v0.1.0`.

## 2. Changelog

`changelog.yml` regenerates `CHANGELOG.md` on every push to `main`, after every release, and on
demand (**Actions → Changelog → Run workflow**). Because `main` only accepts reviewed PRs, the
workflow opens or updates a PR from the `chore/changelog` branch titled
`chore(changelog): update CHANGELOG.md`. Merge it whenever you want the file on `main` refreshed;
unreleased changes appear under `## [Unreleased]`.

Do not edit `CHANGELOG.md` by hand; change the commit messages' format or `cliff.toml` instead.

## 3. Cut a release

1. Make sure `main` contains everything for the release.
2. Optional: preview the version and notes locally (needs `pipx install git-cliff==2.14.2`):

   ```bash
   git fetch --tags
   git cliff --bumped-version        # next version, e.g. v0.2.0
   git cliff --unreleased --strip all
   ```

3. Go to **Actions → Release → Run workflow** on `main` and choose:
   - **bump**: `auto` (derived from commits, the default), or force `patch` / `minor` / `major`;
   - **version**: an explicit version instead, e.g. `1.0.0` or a pre-release like `1.1.0-rc.1`;
   - **dry_run**: compute the version and build the image only; nothing is tagged or published.

The workflow then:

1. **Determine version**: computes the version, checks it is valid semver, that the tag does
   not exist yet, and that it is not lower than the latest release.
2. **Test**: runs `dotnet test OrderManager.sln`.
3. **Create tag**: pushes an annotated tag `vX.Y.Z` on the `main` commit.
4. **Docker image**: builds the [`Dockerfile`](Dockerfile) with `VERSION=X.Y.Z` (stamped into
   the assembly version and the `org.opencontainers.image.version` label) and pushes it to
   `ghcr.io/codev-workshops/ordermanager-monolith` with these tags:

   | Tag | Stable release `1.4.2` | Pre-release `1.5.0-rc.1` |
   |---|---|---|
   | `X.Y.Z` | `1.4.2` | `1.5.0-rc.1` |
   | `X.Y` | `1.4` | not set |
   | `X` | `1` (not set for `0.x`) | not set |
   | `latest` | yes | not set |
   | `sha-<short>` | yes | yes |

5. **GitHub Release**: creates release `vX.Y.Z` with git-cliff notes for the commits since the
   previous release plus the `docker pull` command and image digest. Pre-releases are marked as
   such and never become *Latest*.
6. **Update CHANGELOG.md**: runs `changelog.yml`, which opens the changelog PR with the new
   version section. Merge it.

### Releasing a tag you created yourself

Pushing a tag that matches `vX.Y.Z` (or `vX.Y.Z-pre`) runs the same workflow from step 2, without
creating a tag:

```bash
git checkout main && git pull
git tag -a v1.2.0 -m "Release v1.2.0"
git push origin v1.2.0
```

### Dry runs on PRs

PRs that change the `Dockerfile`, `.dockerignore`, `cliff.toml` or the release/changelog workflows
run `Release` as a dry run: version computation, tests and an image build, with nothing pushed.

## Pre-releases

Pre-release tags (`v1.1.0-rc.1`) are ignored when computing the next version and in
`CHANGELOG.md`; their commits are listed in the next stable release. Cut them with an explicit
**version** input.

## Running a released image

```bash
docker run -p 8080:8080 -v ordermanager-data:/app/data ghcr.io/codev-workshops/ordermanager-monolith:0.1.0
```

The app (Angular UI, API under `/api`, Swagger at `/swagger`) listens on port 8080 and runs as the
non-root `app` user. The SQLite database lives in the `/app/data` volume; override it with
`ConnectionStrings__DefaultConnection`.

## One-time repository setup

- **Settings → Actions → General → Workflow permissions**: allow "GitHub Actions to create and
  approve pull requests", or `changelog.yml` cannot open its PR.
- **GHCR package**: the first release creates the `ordermanager-monolith` package as private.
  Change its visibility under the org's **Packages** settings if it should be public.
- Tags are not covered by the `main` branch ruleset. To limit who can create `v*` tags, add a tag
  ruleset.

## Fixing a bad release

- **Broken image or notes, tag is fine**: re-run the failed jobs of the `Release` run.
- **Wrong version or commit**: delete the GitHub Release and the tag
  (`gh release delete vX.Y.Z --cleanup-tag`), delete the image version in GHCR, and release again.
  Prefer shipping a new patch release when the version has already been pulled.
