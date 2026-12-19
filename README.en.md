# Installer-First

> Large games keep getting bigger, yet the ways to mod them are more scattered than ever: some skip dedicated installers altogether, some install a pile of managers and lose track of what's actually there, and nobody reminds you to leave a way back before you start. AI has made modding easier than ever — and easier to get carried away with. So we're building a manager of mod managers to bring it all under one roof: protect first, and always leave a way back.
>
> **Do not touch a game until there is a way back.**

A safety-first practice, reusable AI skill, package/UI specification, and a reference template for building per-game mod installers. The long-term goal is a unified hub for managing all of a game's installers and mods.

[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Spec](https://img.shields.io/badge/manifest-schema%202-blue.svg)](schema/manifest.schema.json)
[![Skill](https://img.shields.io/badge/AI%20Skill-ready-purple.svg)](skills/game-mod-installer-builder/SKILL.md)

[中文说明](README.md)

## The problem

The usual modding workflow is: find a guide → copy files into the game folder and edit configs → forget what you changed two weeks later → the game updates or breaks → no way back, so you reinstall tens of GB. But the real problem is not just "missing an installer":

- **Tools don't talk to each other** — some use a mod manager, some overwrite files by hand, some write their own scripts; there is no single place that records what was installed or changed.
- **Changes are forgotten and hard to trace** — no unified ledger or backup; when something breaks you rely on memory, and usually end up reinstalling.
- **AI makes modding too easy** — changes that once took hours of learning can now be generated in a few prompts; trial and error is faster, but mistakes are harder to undo.
- **There is no safety gate between existing tools and AI** — mod managers focus on downloading and installing, while AI lacks a verifiable, rollback-capable entry point.

**Installer-First answers in three steps:**

1. **First, build a "manager of mod managers"** — Installer-First Hub. Each game keeps its own dedicated installer, while the hub manages their folders, ledgers, backups, health checks, and one-click uninstall/restore. "Recorded before you touch it, restorable if it breaks" becomes the default.
2. **Then integrate AI into the platform** — expose the platform's state and operations through an interface AI can understand: which games exist, what is installed, whether file hashes match, where backups are, which installers can be called, what the logs say. AI can query, diagnose, propose plans, and — after authorization — execute through the platform. AI may also **recognize and take over the platform directly**, calling installers and sequencing operations itself.
3. **Finally, create and manage each game's mod manager — and perform modifications — on the platform** — following the same manifest, whitelist, and UI standard, generate or connect a dedicated mod manager for each game; from the platform, AI can create, update, and uninstall game mod managers, install and manage mods, and modify attributes, assets, or configs. Every write still goes through the whitelist, backups, hash checks, and rollback — the stronger AI gets, the more it must not bypass this gate.

The platform and AI both obey the same bottom line:

- Every write is declared in a `manifest.json` and restricted to a whitelist; the game's own files are never touched by default.
- Every overwritten file is backed up outside the game folder and recorded with SHA-256; uninstall verifies hashes and restores the original.
- Do a read-only survey first. If a game has kernel anti-cheat, mandatory online integrity checks, or cannot be rolled back — **do not modify it**.
- Installers must be shareable and maintainable, built from the same spec and UI standard for every game.

## Two missions

1. **Spread the practice** — manifesto, comparison with existing tools, and an AI skill that enforces the workflow.
2. **Standardize installer UI & package format, then converge into a manager platform** — UI standard, JSON schemas, roadmap, and a generic `.NET 10` WinForms installer template.

## What is in the repository

- [docs/MANIFESTO.md](docs/MANIFESTO.md) ([English](docs/MANIFESTO.en.md)) — why installer-first, the five hard rules, and A/B/C classification.
- [docs/COMPARISON.md](docs/COMPARISON.md) — how this relates to Mod Organizer 2, BestaFera, Gloss Mod Manager, r2modman, Wabbajack, and others.
- [docs/MANIFEST_SPEC.md](docs/MANIFEST_SPEC.md) + [schema/](schema/) — package manifest schema 2 and GameProfile JSON Schema.
- [docs/UI_STANDARD.md](docs/UI_STANDARD.md) — mandatory installer UI layout and wording.
- [docs/PLATFORM_DESIGN.md](docs/PLATFORM_DESIGN.md) — survey of mature mod manager features and the design of **Installer-First Hub** (the "manager of managers").
- [docs/PLATFORM_ROADMAP.md](docs/PLATFORM_ROADMAP.md) — phased roadmap v0.1 → v0.5.
- [skills/game-mod-installer-builder](skills/game-mod-installer-builder/SKILL.md) — drop-in AI skill with packaging/validation script.
- [templates/dotnet-winforms](templates/dotnet-winforms/README.md) — generic single-file installer template; edit `game.profile.json`, run `build.ps1`, get a per-game installer with 31 sandbox tests.
- [examples/sample-mod](examples/sample-mod/manifest.json) — minimal package source.

## Quick start (template)

```powershell
cd templates/dotnet-winforms
copy game.profile.example.json game.profile.json
# edit game.profile.json for your game, then:
pwsh build.ps1 -Profile game.profile.json -OutDir dist -Version 1.0.0
```

The script runs the core sandbox tests, publishes a single-file Windows executable, and copies the profile and an empty `Mod库` folder next to it. Requires .NET 10 SDK; pass `-SelfContained` to bundle the runtime.

## Five hard rules

1. **Read-only survey first, plan second, write only after confirmation.**
2. **Every write starts with a ledger** — SHA-256 baseline plus backup outside the game folder.
3. **Whitelist writes** — game files are denied by default; overlay mode declares each game file explicitly and must restore it on uninstall.
4. **State and backups never live in the game folder.**
5. **No irreversible edits** — if a game cannot support safe rollback, stop at a read-only assessment and snapshot.

## License

MIT. Third-party projects mentioned retain their own licenses.
