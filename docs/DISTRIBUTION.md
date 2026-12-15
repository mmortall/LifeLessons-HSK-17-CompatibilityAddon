# Distribution boundary

## Allowed package inputs

Own addon assembly, own source, addon metadata, own XML patch operations, Russian localization, addon-specific English keys, and documentation. No LifeLessons.dll, decompiled source fragments, change ranges for reconstructing original source, original textures/definitions, TheLoneTec replacement data, or third-party dependency binaries.

Build validation must enumerate every packaged path and reject anything outside the allowlist. Compilation uses game and Harmony references; it never compiles or embeds original Life Lessons source. Runtime bridges inspect the separately installed dependency and apply Harmony patches in memory. Dependency DLL hashes before and after each test must match.

## Clean repository boundary

This repository was initialized from the explicit independent source manifest, without copying a .git directory or importing legacy commits, branches, tags, releases or artifacts. It is a standalone repository, not a fork of the earlier private project.

The old private project was force-pushed to a clean root, but GitHub still served its former reconstruction JSON through an old commit SHA. It therefore remains private. Local bundles and earlier full-port review archives also remain private and must not be published or merged here.

## Publishing addon builds

The separately compiled LifeLessonsHskAddon.dll and its allowlisted mod ZIP contain only our addon code and localization and may be distributed under this addon's MIT license. This does not authorize distribution of the original or rebuilt LifeLessons.dll, decompiled source, original assets or TheLoneTec replacement data. Players install the unchanged original dependency separately.

## Remaining acceptance gates

See README.md for the current two-tree test results. The following evidence covers the older 1.2.6 setup. Isolated startup, zero unresolved compatibility methods, three pawn components, Russian proficiency labels, schedule registration, study counters/cancellation, research qualification overloads and save/reload passed on 14 December 2026. See docs/evidence/runtime-2026-12-14.json in the source export.

Full classroom teaching and active schedule editing, actual recipe jobs/XP/quality, rendered UI, other optional integrations and save migration between different knowledge trees remain unverified. Keep the main installation unchanged until those gates pass. CI packaging does not establish full gameplay compatibility.
