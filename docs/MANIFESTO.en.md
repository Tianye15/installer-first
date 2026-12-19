# Manifesto: Installer-First

> Do not touch a game until there is a way back.

## Origin

The idea came from a real failure: editing an old game client (a private-server / standalone client) by hand — replacing resources, adding scripts — with no manifest, no backup, and no way back. After one change the game broke, nobody could tell which files had been swapped or what the originals were, and the only fix was deleting and reinstalling the whole client. For old clients, a clean installer is often no longer available.

Later, while building a trainer/mod for *The Spell Brigade*, the missing pieces were put in place: a package `manifest.json`, a write whitelist, backups before overwriting, SHA-256 verification on uninstall, dependency checks, and sandbox tests. The game's own files were never touched, and the mod could be removed cleanly at any time.

This should not serve only one game. It should become **the default prerequisite before modifying any game**.

## Five hard rules

1. **Read-only survey, then a plan, then write only after confirmation.** The survey does not write to the game folder, inject into processes, or modify the registry.
2. **Every write starts with a ledger.** Existing files are backed up and hashed with SHA-256 before changes; uninstall verifies hashes, deletes only matching files, and restores backups.
3. **Whitelisted writes.** Packages may only write declared paths inside the game-specific allowlist. Game executables, core DLLs, asset packs, and save folders are denied by default.
4. **State and backups live outside the game folder.** `installed.json`, backups, and logs live in the installer's own data directory; removing the installer should leave the game folder clean.
5. **No irreversible changes.** If there is no backup/restore path, stop at the design stage. If a game fundamentally cannot support safe rollback, provide only a read-only assessment and snapshot.

## Three classifications

| Type | Meaning | Action |
|---|---|---|
| **A — Loader-based** (preferred) | Unity with BepInEx / MelonLoader, or an official mod directory | Write only plugin/config directories; never touch game files |
| **B — Overlay mode** (cautious) | Only editable by replacing game files or assets (old clients, private servers, localization patches) | Declare each overlay file, record a baseline, restore from backup on uninstall, keep a full-folder snapshot as last resort |
| **C — Unsupported** | Kernel anti-cheat, mandatory online integrity checks, strong encryption without a loader | **Do not modify**; provide a read-only assessment and snapshot script only |

## What counts as "supported"

- Changes are reversible: after uninstall the game returns to its previous state (or the original file hash matches).
- Changes are verified: at least one "install → uninstall → restore original" drill has been performed.
- Failures have a way back: a crash mid-install can be rolled back on next launch (write-ahead log design).
- Changes are shareable: someone else can take the same installer zip and install/uninstall against their own game folder.

## What this is not

- Not a security certification: the installer guarantees "doesn't touch game files, can roll back, skips modified files", not that third-party mods are malware-free.
- Not fighting anti-cheat: kernel anti-cheat or mandatory online checks mean "unsupported".
- Not forcing one implementation: any language/framework is fine as long as it follows the manifest, safety rules, and UI standard.

## The long-term picture

Each game gets its own small, independent installer with the same UI and package format. Above them sits a unified hub that discovers games, opens the right installer, aggregates ledgers, runs health checks, performs one-click rollback, and browses backups.

See [PLATFORM_DESIGN.md](PLATFORM_DESIGN.md) (Chinese) and [PLATFORM_ROADMAP.md](PLATFORM_ROADMAP.md).
