# Independent addon migration

## Scope

The current source tree replaces private decompiled reconstruction with independently written runtime adapters. The addon locates the separately installed Life Lessons assembly and patches methods in memory. It does not write a modified dependency DLL or reconstruct upstream source. The build references RimWorld and Harmony only.

Author clarification supplied by the owner on 14 December 2026:

> XML patches + Harmony would not reproduce or redistribute any of my work, so my license would not apply

This clarification concerns independent patches. It does not grant redistribution rights for upstream source, binaries, assets or TheLoneTec replacement content. Original authors retain their rights.

## Removed build inputs

- Source reconstruction JSON and its recording/restoration scripts.
- Project which compiled a replacement LifeLessons.dll.
- Any need for decompiled Life Lessons source at build time.

Russian translations moved to standard addon Languages paths. No stylistic translation revision is part of this migration. Addon-specific default plan, schedule and classroom keys remain separate from upstream content.

## Runtime changes

- Strict original DLL hash and load-order checks.
- Signature adapters for changed optional arguments, constructors, collections, filters and use-effect checks.
- Field adapters for generated item path cost, backstory skill data and current research selection.
- HSK cache-clear scanner guard for obsolete upstream developer-action attributes.
- Retargeted construction eligibility, production speed/quality/XP and research UI patches.
- Conditional upstream XML extensions when optional 1.4 definitions are absent.
- Separate component lists and pawn-only proficiency component assignment.
- Study subject cancellation, daily activity limits, allowed hours and completion guards.
- Material delivery accounting and study activity reference restoration.
- Classroom schedule and lesson-plan cleanup guards.

These are implementation scope statements. Successful compilation does not verify each gameplay path.

## Installation candidate

1. Keep original saves and current installation backed up.
2. Install the supported Workshop Life Lessons 2.1.2.0 separately. See [installation](../README.md#installation) for the optional Duncanois tree.
3. Extract the addon ZIP into Mods. Keep the addon and original dependency in separate mod folders.
4. Load Harmony, Core SK and ResearchTreeSK first, then this addon immediately before Life Lessons. A general Russian localization addon may remain last.
5. Test a new isolated profile before migrating an existing colony.

TheLoneTec alternative data remains a separate external installation and requires its own compatibility checks. Optional Research Reinvented and Carryalls integrations have not been ported or certified here.

## Distribution outputs

The mod ZIP contains own assembly, metadata, translations, license and documentation. Source review ZIP exports explicit own files without Git history. Successful push builds on main publish both ZIPs as a GitHub pre-release.

This standalone repository was initialized from the independent source manifest with a fresh Git history. No legacy commits, fork relationship, releases or artifacts were imported. The older private repository was force-pushed, but its old reconstruction JSON remained accessible by SHA, so that repository must remain private. Its old clones, local bundles and full-port archives must not be published or merged into this repository.

## Current checks

See [the two-tree test matrix](../README.md#runtime-qa) for Life Lessons 2.1.2.0.

## Historical evidence for Life Lessons 1.2.6

- Build with local game references: passed, zero warnings/errors.
- Build with NuGet reference assemblies, without Life Lessons: passed, zero warnings/errors.
- Package path, XML, assembly identity, embedded-resource and dependency-reference checks: passed.
- Forbidden original DLL path, reconstruction JSON, traversal and duplicate-entry tests: rejected as expected.
- External dependency file integrity: see [original-integrity.json](evidence/original-integrity.json).
- Isolated startup, three spawned colonists, 33 Russian proficiency labels, 30 generated books and ten runtime assertions: passed.
- Save/reload restored the current activity reference and 123 ticks of progress. All 427 original dependency files still match the release archive.
- No addon/Life Lessons runtime errors in the completed pass. Ten existing environment/HSK errors remain: eight missing Vulkan layer manifests and two Stratum patches from HSK More Balance.
- Full classroom teaching, active schedule editing, rendered UI, actual production jobs, optional content and save migration between different knowledge trees remain unverified. This is a development candidate, not deployment certification. See [runtime evidence](evidence/runtime-2026-12-14.json).
