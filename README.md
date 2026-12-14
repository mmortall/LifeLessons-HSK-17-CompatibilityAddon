# Life Lessons HSK 1.7 Compatibility Addon

**Independent compatibility addon candidate; not a fully validated gameplay release.**

Separate XML/Harmony compatibility addon, package ID `mmortall.lifelessons.hsk17`. Life Lessons remains a separately installed dependency. Neither its DLL nor its decompiled/reconstructed source, textures, definitions or replacement assets are packaged here. The original dependency files are not changed on disk.

## Required external inputs

- GhostData's [Life Lessons 1.2.6](https://gitlab.com/Ghost.Data/life-lessons/-/releases/v1.2.6), installed separately. The original archive SHA-256 is `0d326d6873f7e4aeb316d6cd4880f0a959b5e4c91d1c671889c5ee27ee5bdd31`; its original `LifeLessons.dll` SHA-256 is `72f187f949e7f2f3840af4814f8c92a633bfc64f26c35872cb786c93801c836e`.
- Waylith RimWorld 1.7.5028rev893 (.NET 10), HSK Alpha and Harmony.
- TheLoneTec's [HSK Alternative Content](https://github.com/TheLoneTec/Life-Lessons-HSK-Alternative-Content) is a separate optional external customization. Its files are not included or relicensed. Compatibility with those replacements must be tested separately.

## Installation

[Русская инструкция с порядком загрузки](docs/INSTALL-RU.md).

1. Use the supported Waylith RimWorld 1.7.5028rev893 / HSK Alpha profile with Harmony. Back up the profile and saves before testing this candidate.
2. Download unchanged **Life Lessons 1.2.6** from the official release linked above. Extract its `LifeLessons` folder into `RimWorld/Mods`; keep all original files unchanged.
3. Download `LifeLessons-HSK-17-CompatibilityAddon-candidate.zip` from this repository's [Releases](https://github.com/mmortall/LifeLessons-HSK-17-CompatibilityAddon/releases). Extract its `LifeLessonsHskAddon` folder separately into `RimWorld/Mods`. The source ZIP and GitHub's automatic Source code archives are for development and do not contain the compiled addon DLL.
4. Enable the separate original mod and this addon. Keep other HSK mods in their normal relative order, with these constraints:

   ```text
   Harmony
   Core SK
   ResearchTreeSK (when present)
   Life Lessons HSK 1.7 Compatibility Addon
   Life Lessons 1.2.6
   ...
   HSK Russian localization addon (when used, last)
   ```

5. **Our addon must load immediately BEFORE Life Lessons**, after Harmony, Core SK and ResearchTreeSK. It installs runtime adapters before the original mod constructor. Copying the original folder first is fine; installation order and mod load order are different.
6. Restart the game and test a new colony or a copy of a save. Select Russian in game settings if desired.

Expected folder layout:

```text
RimWorld/Mods/LifeLessons/About/About.xml
RimWorld/Mods/LifeLessons/1.4/Assemblies/LifeLessons.dll
RimWorld/Mods/LifeLessonsHskAddon/About/About.xml
RimWorld/Mods/LifeLessonsHskAddon/Assemblies/LifeLessonsHskAddon.dll
```

The original assembly's `1.4` folder is part of the unchanged 1.2.6 release; do not rename it or merge the two mods. TheLoneTec replacement content is not required by this addon, is not bundled, and remains unverified. This candidate has passed isolated startup and save/reload checks; full classroom teaching and real production jobs remain unverified.

## Knowledge compatibility

**Mod settings → Life Lessons HSK 1.7 Compatibility Addon → Grant knowledge from skills** is enabled by default. Disable it for automatic grants from backstories alone. Childhood and adulthood are evaluated independently in both modes. Backgrounds without a Life Lessons template contribute no grants. Existing knowledge and XP are kept.

All 12 skills are covered. Disabled skills are excluded. Shared credits use the highest floor. [Ten review rounds](https://github.com/mmortall/LifeLessons-HSK-17-CompatibilityAddon/blob/main/docs/REVIEW.md). Background knowledge is combined with actual skill levels, including unsupported backstories. Literacy fallback requires Intellectual ≥5, or an adult aged 18+ with any skill ≥10, or an adult aged 18+ with passion in any skill ≥6. Age alone does not grant literacy. Construction 5 grants ordinary construction; 10 adds half of advanced construction; 15 completes advanced construction; 20 adds engineering. Existing saves recover missing guaranteed knowledge without losing learned subjects or rerolling old random grants. See [policy, full skill mapping and limitations](docs/KNOWLEDGE.md).

## Build and verification

Use .NET SDK 10 and PowerShell 7:

```powershell
./tools/Build-Addon.ps1 -OutputDirectory <output-directory> -BuildRoot <temporary-directory>
```

Pass `-UseReferenceAssemblies` for a build using NuGet reference assemblies, without a game install or original Life Lessons DLL. Only `LifeLessonsHskAddon.dll` belongs in the resulting archive. Dependency DLLs are excluded by an allowlist and content validation.

CI runs on `main`, `master`, pull requests and manual dispatch. Builds are development candidates in Actions artifacts, not compatibility-certified releases.

For source review without legacy history, run `./tools/Export-Source.ps1 -OutputDirectory <output-directory>`. This exports explicit own source inputs, without `.git`, reconstruction tools or dependency binaries. The source export contains only the independently written addon inputs.

## Rights and provenance

GhostData retains all rights to Life Lessons. On 14 December 2026 the author clarified in the supplied conversation that XML and Harmony patches which do not reproduce or redistribute his work are outside his original license. This is the basis for this separate addon, not permission to redistribute modified original binaries or decompiled source. See [distribution boundaries](docs/DISTRIBUTION.md).

TheLoneTec owns the alternative HSK content. No standalone license was found in that source checkout; it remains external. Karel Kroeze owns the original MIT-licensed ColourPicker dependency, which also remains external.

Our translations and independently written compatibility code are attributed to Sergey Taraban (mmortall). No upstream code or content is covered by our license.

This repository was initialized from the independent source manifest in a fresh Git repository. It is not a GitHub fork and does not import history from the earlier private reconstruction project. That older repository and its archives must remain private. Do not merge old clones or branches into this repository. Only the standalone addon source and allowlisted addon builds are intended for publication.

## Runtime QA

The optional `-llhskqa` flag runs destructive test setup, activity-state assertions and save/reload only in a disposable profile. Always pair it with `-savedatafolder=<isolated-profile>`. Never use this flag for a normal colony. Passing these probes does not certify full classroom lessons, production jobs or all optional integrations. See [migration and validation details](docs/MIGRATION.md).
