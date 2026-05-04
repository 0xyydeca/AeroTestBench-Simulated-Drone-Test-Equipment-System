# AeroTestBench — Software configuration management (SCM) plan

This document describes how we **organize Git branches**, **write commits**, **version releases**, and **control changes** against requirements. It is aimed at a small team or solo maintainer and can scale if the project grows.

---

## 1. Git branch strategy

We use a **lightweight Git Flow** style: long-lived integration branches plus short-lived **feature** branches named by topic.

| Branch | Purpose |
|--------|---------|
| **`main`** | **Production-ready** history. Only merged, reviewed (when applicable), and tested changes. Release tags (`v1.0`, etc.) are cut from `main`. |
| **`develop`** | **Integration** line for ongoing work. Feature branches merge here first; `develop` merges to `main` when preparing a release milestone. |
| **`feature/udp-telemetry`** | UDP ingest, JSON wire format, simulator sender/receiver paths. |
| **`feature/tcp-commands`** | Device TCP command server, test station client, parser/processor alignment. |
| **`feature/rest-api`** | ASP.NET Core API, bench state, `POST /commands` proxy to device. |
| **`feature/fault-injection`** | `FaultInjectionService`, `INJECT_FAULT` / `CLEAR_FAULTS`, validator and logging hooks. |
| **`feature/wpf-dashboard`** | `AeroTestBench.Dashboard` WPF client over HTTP to the API. |

### Workflow (typical)

1. Branch from **`develop`**: `git checkout develop && git pull && git checkout -b feature/rest-api`.
2. Implement with small commits; open a PR (or merge locally) back into **`develop`**.
3. When a release is ready, merge **`develop`** → **`main`**, tag (e.g. `v0.3`), and optionally branch a **`release/x.y`** if you need hotfixes only on that line.

### Rules of thumb

- **`main`** should always build (`dotnet build`) and pass tests (`dotnet test`) on the reference .NET 8 SDK.
- Prefer **fast-forward or squash** merges for features to keep history readable; pick one convention and stick to it.
- Delete **feature** branches after merge to reduce clutter.
- Use **[CODE_REVIEW_CHECKLIST.md](CODE_REVIEW_CHECKLIST.md)** before merging non-trivial changes.

---

## 2. Commit message examples

We follow **Conventional Commits**–style prefixes so logs and automated notes stay scannable.

| Prefix | When to use |
|--------|----------------|
| **`feat:`** | New user-visible behavior or public API. |
| **`fix:`** | Bug fix or regression repair. |
| **`test:`** | Tests only (new coverage or fixing flaky tests). |
| **`docs:`** | Documentation, comments, diagrams, SCM/requirements text. |
| **`chore:`** | Build scripts, tooling, refactors with no behavior change. |
| **`refactor:`** | Code structure change without intended behavior change. |

### Examples (copy as patterns)

```text
feat: add UDP telemetry sender
```

```text
test: add telemetry validator tests
```

```text
fix: handle invalid telemetry packets
```

```text
docs: add requirements traceability matrix
```

```text
feat: expose REST commands for fault injection
```

```text
chore: add AeroTestBench.Logging shared Serilog setup
```

**Body (optional):** explain *why* and any migration notes. **Footer (optional):** `Refs: REQ-UDP-004`, issue IDs, or `BREAKING CHANGE:` when APIs change.

---

## 3. Versioning plan

We use **semantic versioning** (`MAJOR.MINOR.PATCH`) at the **repository / product** level. Tags mark snapshots of `main` (or a release branch).

| Version | Scope (milestone) |
|---------|-------------------|
| **v0.1** | Basic telemetry — device generates frames, UDP transport, station receives, shared models/codec. |
| **v0.2** | TCP commands — line-based control, simulator server, station/API clients, core command parsing where applicable. |
| **v0.3** | REST API — minimal HTTP surface, status/telemetry/results, command proxy. |
| **v0.4** | Fault injection — operator faults, transport simulation hooks, validator FAIL paths, logging. |
| **v1.0** | **Complete test bench** (for this portfolio): requirements set, traceability matrix, test plan, UML, automated tests, optional native driver + WPF dashboard, documented runbooks. |

**PATCH** bumps (e.g. `v1.0.1`) are for fixes and small doc corrections after `v1.0` without changing the agreed “complete bench” scope.

---

## 4. Change control process

Changes that affect **requirements**, **interfaces**, or **verification** should follow a short, repeatable path so the repo stays auditable (similar to light-weight engineering change requests).

| Step | Owner | Action |
|------|--------|--------|
| 1. **Requirement change proposed** | Author / stakeholder | Update or add a row in [REQUIREMENTS.md](REQUIREMENTS.md) (or attach a brief design note). State *what* and *why*. |
| 2. **Impact reviewed** | Reviewer (or self on solo) | Check affected components: Core vs simulator vs station vs API vs tests vs docs. Note risks (e.g. TCP/JSON contract). |
| 3. **Code updated** | Developer | Implement on a feature branch; keep commits focused; follow commit message conventions. |
| 4. **Tests updated** | Developer | Add or adjust **xUnit** tests, manual steps in [TEST_PLAN.md](TEST_PLAN.md), or integration notes. `dotnet test` must pass before merge to `main`. |
| 5. **Traceability matrix updated** | Developer | Edit [TRACEABILITY_MATRIX.md](TRACEABILITY_MATRIX.md) so new/changed **requirement IDs** map to code and tests. |
| 6. **Changelog** | Developer | Add an entry under [CHANGELOG.md](../CHANGELOG.md) for user-visible or doc-heavy changes (see Unreleased / version sections). |

**Emergency fixes** (e.g. broken build): still update **CHANGELOG** and **tests** where relevant; requirements/traceability can follow in the same PR if scope is tiny.

---

## Revision history

| Version | Date | Notes |
|---------|------|--------|
| 1.0 | 2026-04-30 | Initial SCM plan: branches, commits, versions, change control. |
