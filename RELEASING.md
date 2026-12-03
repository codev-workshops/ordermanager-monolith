# Releasing

Releases are automated from [Conventional Commits](https://www.conventionalcommits.org/) on `main`.

| Workflow | Trigger | What it does |
|----------|---------|--------------|
| [`changelog.yml`](.github/workflows/changelog.yml) | push to `main` | Computes the next version, regenerates `CHANGELOG.md`, commits it to `main` with `[skip ci]`, creates the `vX.Y.Z` tag, then calls `release.yml` |
| [`release.yml`](.github/workflows/release.yml) | push of a `v*` tag, call from `changelog.yml`, or manual run | Builds the Docker image, smoke-tests it, then pushes it to GHCR and creates the GitHub Release |

## Commit format

Every commit that lands on `main` (for squash merges: the PR title) must follow:

```
<type>[optional scope][!]: <description>

[optional body]

[optional footer, e.g. BREAKING CHANGE: <what broke>]
```

| Commit | Example | Version bump |
|--------|---------|--------------|
| `fix:` | `fix(orders): reject zero-quantity items` | patch (`1.4.2` → `1.4.3`) |
| `feat:` | `feat(inventory): add reorder report` | minor (`1.4.2` → `1.5.0`) |
| `feat!:` / `fix!:` or a `BREAKING CHANGE:` footer | `feat!: remove /api/v1 routes` | major (`1.4.2` → `2.0.0`) |
| `chore:`, `docs:`, `ci:`, `refactor:`, `test:`, `build:`, `style:` | `docs: update README` | none on their own |

Commits that do not follow the format are ignored by the version calculation.

## How versions are derived

- Tags are `vMAJOR.MINOR.PATCH` (for example `v1.5.0`). They are the only source of the current version; no file in the repo stores it.
- On each push to `main`, [TriPSs/conventional-changelog-action](https://github.com/TriPSs/conventional-changelog-action) (`conventionalcommits` preset) reads the latest `v*` tag and the commits since it, and bumps by the highest-ranked change above.
- If there is no tag yet, the first release is `v0.1.0`.
- If no commit since the last tag is a `feat`, `fix` or breaking change, nothing is released and no tag is created.
- While the major version is `0`, breaking changes still bump the major (`0.4.0` → `1.0.0`).

## How the changelog is generated

`changelog.yml` regenerates the whole `CHANGELOG.md` from git history (`release-count: 0`) with sections for Features, Bug Fixes and Breaking Changes, then commits it to `main` as `chore(release): vX.Y.Z [skip ci]` and tags that commit. The `[skip ci]` marker and the `chore` type stop the release commit from triggering another release. Do not edit `CHANGELOG.md` by hand; it is overwritten.

## Cutting a release

1. Merge a PR with `feat:`/`fix:`/breaking commits into `main`.
2. `changelog.yml` creates the release commit and the `vX.Y.Z` tag.
3. `changelog.yml` then calls `release.yml` for the new tag. (Tags pushed with `GITHUB_TOKEN` do not trigger `on: push: tags` workflows, so the call is explicit.)
4. `release.yml`:
   - builds the image from the root [`Dockerfile`](Dockerfile) (Angular `client-app` → API `wwwroot`, `dotnet publish` of `src/OrderManager.Api`, `mcr.microsoft.com/dotnet/aspnet:8.0` runtime);
   - runs the pre-release smoke tests ([`scripts/smoke-test.sh`](scripts/smoke-test.sh)) against that image: it starts the container and checks `/`, the SPA fallback `/orders`, `/swagger/v1/swagger.json` and the `/api/products`, `/api/customers`, `/api/inventory`, `/api/orders` endpoints (seeded data present). If any check fails, the run stops and nothing is pushed or released;
   - pushes it to GHCR as `X.Y.Z` and `latest`;
   - creates the GitHub Release `vX.Y.Z` whose body is the tag's `CHANGELOG.md` section followed by GitHub's auto-generated notes, and attaches `CHANGELOG.md`.

Requirements: Actions must be allowed to push to `main` (if `main` is protected, allow `github-actions[bot]` to bypass, or the push of the release commit fails), and the repo's workflow permissions must allow `GITHUB_TOKEN` to write contents and packages.

## Docker image

```
ghcr.io/codev-workshops/ordermanager-monolith:<X.Y.Z>
ghcr.io/codev-workshops/ordermanager-monolith:latest
```

```bash
docker run -p 8080:8080 -v ordermanager-data:/app/data ghcr.io/codev-workshops/ordermanager-monolith:latest
```

The app listens on port `8080`; the SQLite database is at `/app/data/ordermanager.db` (override with `ConnectionStrings__DefaultConnection`). The package is created on the first release; make it public in the package settings if it should be pullable without a login.

Run the smoke tests locally before tagging by hand:

```bash
docker build -t ordermanager:local .
scripts/smoke-test.sh ordermanager:local
```

## Manual and hotfix releases

`release.yml` runs for any pushed tag matching `v*` and fails unless the tag is exactly `vMAJOR.MINOR.PATCH`.

**Rebuild an existing release** (for example after a failed run): Actions → Release → Run workflow → `tag: v1.5.0`. An existing GitHub Release is updated, not duplicated.

**Release a specific commit on `main` by hand** (skips the changelog bump):

```bash
git tag -a v1.5.1 -m "v1.5.1" <commit-sha>
git push origin v1.5.1
```

**Hotfix an older line** while `main` has moved on:

```bash
git checkout -b hotfix/1.4.x v1.4.2
git cherry-pick <fix-sha>            # commit type fix:
git tag -a v1.4.3 -m "v1.4.3"
git push origin hotfix/1.4.x v1.4.3
```

Notes for manual tags:

- `CHANGELOG.md` is only updated by `changelog.yml` on `main`, so a hand-made tag's Release body has only GitHub's generated notes unless `CHANGELOG.md` at that commit already has its section. The next automatic run on `main` adds the tag to `CHANGELOG.md`.
- Every release moves `latest`, including a hotfix on an older line. Pull by version tag where that matters.
- Pick a version above the latest tag on that line; the next automatic run bumps from the highest `v*` tag.
