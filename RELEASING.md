# Releasing and development

How versions are cut and packages published for
`TBJ.Integrations.PublicRegisters`.

## Versioning

[MinVer](https://github.com/adamralph/minver) derives the version from Git
tags. Tag prefix: **`publicregisters/v`** (e.g. `publicregisters/v1.0.0`),
minimum major.minor `1.0`. Without a tag the build falls back to
`0.0.0-alpha.0`.

Targets: `net10.0`, `net11.0`. The package embeds `README.md`, `LICENSE`
(MIT expression), XML documentation and a `.snupkg` symbol package.

## Publishing

Packages go to **nuget.org only** (no GitHub Packages feed).

1. Ensure `main` is stable and tests pass.
2. Tag and push:

   ```bash
   git checkout main
   git pull origin main
   git tag publicregisters/v1.0.0
   git push origin publicregisters/v1.0.0
   ```

3. `release.yml` then automatically:
   - restores, builds Release and runs the full test suite (both TFMs,
     `TZ=Europe/Warsaw`),
   - `dotnet pack`s `TBJ.Integrations.PublicRegisters`,
   - publishes `.nupkg` to nuget.org via **Trusted Publishing (OIDC)**
     (`NuGet/login@v1` — no API key stored),
   - creates a GitHub Release with `.nupkg` + `.snupkg`,
   - freezes the code on branch `release/publicregisters/<version>`.

## Branches

- `main` — active development; changes land via PR.
- `release/publicregisters/<version>` — frozen release for hotfixes.

## Hotfix

```bash
git checkout -b hotfix/publicregisters-1.0.0 release/publicregisters/1.0.0
# fix, PR into the release branch, then:
git tag publicregisters/v1.0.1 && git push origin publicregisters/v1.0.1
```

## Required secrets / configuration

- `NUGET_USER` — NuGet.org account name used by `NuGet/login@v1`.
- `RELEASE_PAT` — GitHub PAT (`repo`, `workflow`) for release branches
  (falls back to `GITHUB_TOKEN`).
- **Trusted Publishing policy** on nuget.org for package
  `TBJ.Integrations.PublicRegisters`: repository
  `tbudaj/TBJ.Integrations.PublicRegisters`, workflow `release.yml`.

## Branch protection (rulesets)

`main` and `release/*` should require at least one approving review, the
`build` status check from `build-and-test.yml`, and block direct pushes.

## Local pack check

```bash
dotnet pack src/TBJ.Integrations.PublicRegisters -c Release -o ./artifacts
unzip -l artifacts/TBJ.Integrations.PublicRegisters.*.nupkg   # README, LICENSE, lib/net10.0+net11.0, xml docs
```
