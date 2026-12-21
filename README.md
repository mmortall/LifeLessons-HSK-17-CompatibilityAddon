# Life Lessons HSK 1.7 Compatibility Addon

**[Download the addon from Releases](https://github.com/mmortall/LifeLessons-HSK-17-CompatibilityAddon/releases) · [Установка на русском](docs/INSTALL-RU.md) · [Load order](#installation)**

Choose the newest **v0.2.0-alpha** pre-release and download `LifeLessons-HSK-17-CompatibilityAddon-candidate.zip`. Install **Life Lessons 2.1.2.0** separately. In the mod list place this addon **immediately before Life Lessons**.

This series targets HSK Alpha on RimWorld 1.7. It detects the Workshop or Duncanois 2.0 knowledge tree, adds configurable background and skill rules, and fixes textbook selection and study progress after reloading. The settings and textbook titles support English, Russian, Ukrainian, Spanish, Brazilian Portuguese, Simplified Chinese and Korean. Third-party text may still appear in English.

Separate XML/Harmony compatibility addon, package ID `mmortall.lifelessons.hsk17`. Life Lessons remains a separately installed dependency. Neither its DLL nor its decompiled/reconstructed source, textures, definitions or replacement assets are packaged here. The original dependency files are not changed on disk.

Custom mode also assigns [founder knowledge by scenario](docs/KNOWLEDGE.md#founder-rules) once at colony creation. Optional racial, aptitude and ideology modifiers share a 10% learning bonus. Granting research qualifications to every founder is off by default.

## Required external inputs

- GhostData's [Life Lessons on Steam](https://steamcommunity.com/sharedfiles/filedetails/?id=2920678419), installed separately. The addon checks the 1.6 assembly version 2.1.2.0, SHA-256 `9E6B650B47E040D3E8328B5612119B1114887776AF2F697DA19478558AC07B61`.
- Waylith RimWorld 1.7.5028rev893 (.NET 10), HSK Alpha and Harmony.
- Optional [Duncanois 2.0 (Alternative)](https://github.com/Duncanois/Life-Lessons-HSK-Alternative-Content), based on TheLoneTec. Use a separate local copy for this tree. Its original instructions target a different dependency.

## Installation

[Русская инструкция с порядком загрузки](docs/INSTALL-RU.md).

1. Use the supported Waylith RimWorld 1.7.5028rev893 / HSK Alpha profile with Harmony. Back up the profile and saves before installing.
2. Copy the Workshop mod into a separate local folder. Enable only one copy. For the extended tree keep About, licenses, 1.6/Assemblies and 1.6/Textures. Copy Content, Defs, Languages, Patches and LoadFolders.xml from Duncanois 2.0 (Alternative) to that root, change both v1.5 tags to v1.7 and the 1.5 folder entry to 1.6. For the stock tree use the untouched Workshop folder.
3. Download `LifeLessons-HSK-17-CompatibilityAddon-candidate.zip` from this repository's [Releases](https://github.com/mmortall/LifeLessons-HSK-17-CompatibilityAddon/releases). Extract its `LifeLessonsHskAddon` folder separately into `RimWorld/Mods`. The source ZIP and GitHub's automatic Source code archives are for development and do not contain the compiled addon DLL.
4. Enable the separate original mod and this addon. Keep other HSK mods in their normal relative order, with these constraints:

   ```text
   Harmony
   Core SK
   ResearchTreeSK (when present)
   Life Lessons HSK 1.7 Compatibility Addon
   Life Lessons 2.1.2.0
   ...
   HSK Russian localization addon (when used, last)
   ```

5. **Our addon must load immediately BEFORE Life Lessons**, after Harmony, Core SK and ResearchTreeSK. It installs runtime adapters before the original mod constructor. Copying the original folder first is fine; installation order and mod load order are different.
6. Restart the game and test a new colony or a copy of a save. Select English, Russian, Ukrainian, Spanish, Brazilian Portuguese, Simplified Chinese or Korean in the game settings. Restart after changing languages.

Expected folder layout:

```text
RimWorld/Mods/LifeLessons/About/About.xml
RimWorld/Mods/LifeLessons/1.6/Assemblies/LifeLessons.dll
RimWorld/Mods/LifeLessonsHskAddon/About/About.xml
RimWorld/Mods/LifeLessonsHskAddon/Assemblies/LifeLessonsHskAddon.dll
```

Use a new colony. Migration of saves between knowledge trees is unverified. Releases through alpha.6 target Life Lessons 1.2.6 and cannot be used for this setup.

**When an official Life Lessons 1.7 is released:** this addon is a temporary bridge for the 1.6 build and is retired then. It checks for the exact 2.1.2.0 DLL and does not initialise with any other build, so it applies no patches to a newer Life Lessons. The addon saves only three extra values of its own, which the game ignores without it. Life Lessons data in a save is written by Life Lessons itself, but how its 1.7 release will load saves made with 2.1.2.0 is unknown. Back up your saves before switching to the official 1.7 build, and remove this addon then.

## Knowledge compatibility

Open **Mod settings → Life Lessons HSK 1.7 Compatibility Addon**. The default uses existing Life Lessons templates, individual scenarios for uncovered backgrounds (561 gaps in the expanded test profile), 26 targeted template supplements and complete skill unlocks only. Explicit childhood limits can block specific skill inferences. Later background knowledge and learned subjects survive. Construction 10 grants ordinary construction without advanced XP. At 15 it grants advanced construction. Passion changes the literacy threshold only.

Choose strict Life Lessons coverage, extended backstories alone, or a custom combination. Skill modes include missing-rule fallback, additive XP, full unlocks and skills alone. Four skill thresholds and literacy requirements are adjustable. Existing learned subjects and XP are retained. [Rules and skill table](docs/KNOWLEDGE.md) · [Настройки на русском](docs/INSTALL-RU.md).

## Teachers and knowledge trade

On by default; turn it off with **Teachers and knowledge trade** in the addon settings (needs a restart). Faction settlements and visiting caravans sell study kits from eight kinds of teachers (chemist, scholar, mechanic, craftsman, doctor, agronomist, cook, artist) in three tiers, plus textbooks, at a 30% markup. A kit is a methodical guide, a workbook and materials for simple experiments; the top tier adds an electronic tablet. One colonist carries it to a seat and studies for about an hour: a seat gives +5%, a table beside it +5%, a study room (research bench, school desk, blackboard, bookcase or file cabinet) +15%. It gives xp only to what the topic still needs (theory, practice or both), for the topic they need most (pioneering topic first, then the least finished one). The kit is not cut by the Life Lessons daily cap but counts toward it. It also trains the teacher's skill slowly (100/140/180 xp per tier before passion, about half of an hour of real work). Kits do not stack and can be shared: after a study the kit is put down for the next colonist, each study wears it by a random 20-33% of its hit points, and after 3-5 studies it falls apart into trash. Higher tiers reach deeper topics. Rumors (by radio, or from travelers) name a settlement that hosts a teacher for a while, and a dedicated teacher caravan visits from time to time. Reading a theory-only textbook at a lectern also gives theory. In the supported languages the Life Lessons neurotrainers also get translated names. With the Duncanois tree, textbooks for Artisan, Glassworking, Labourer and ArmorSmith are added.

## Build and verification

Use .NET SDK 10 and PowerShell 7:

```powershell
./tools/Build-Addon.ps1 -OutputDirectory <output-directory> -BuildRoot <temporary-directory>
```

Pass `-UseReferenceAssemblies` for a build using NuGet reference assemblies, without a game install or original Life Lessons DLL. Only `LifeLessonsHskAddon.dll` belongs in the resulting archive. Dependency DLLs are excluded by an allowlist and content validation.

CI builds and checks both archives on pushes to `main` and `master`, pull requests and manual runs. Only a successful push build on `main` publishes a GitHub pre-release. The suffix of `v0.2.0-alpha.<run number>` is the Actions run number. CI checks the packages. In-game tests run separately.

For source review without legacy history, run `./tools/Export-Source.ps1 -OutputDirectory <output-directory>`. This exports explicit own source inputs, without `.git`, reconstruction tools or dependency binaries. The source export contains only the independently written addon inputs.

## Rights and provenance

GhostData retains all rights to Life Lessons. On 14 December 2026 the author clarified in the supplied conversation that XML and Harmony patches which do not reproduce or redistribute his work are outside his original license. This is the basis for this separate addon, not permission to redistribute modified original binaries or decompiled source. See [distribution boundaries](docs/DISTRIBUTION.md).

TheLoneTec owns the alternative HSK content. No standalone license was found in that source checkout; it remains external. Karel Kroeze owns the original MIT-licensed ColourPicker dependency, which also remains external.

Our translations and independently written compatibility code are attributed to Sergey Taraban (mmortall). No upstream code or content is covered by our license.

This repository was initialized from the independent source manifest in a fresh Git repository. It is not a GitHub fork and does not import history from the earlier private reconstruction project. That older repository and its archives must remain private. Do not merge old clones or branches into this repository. Only the standalone addon source and allowlisted addon builds are intended for publication.

## Runtime QA

On 15 December 2026, isolated tests ran with 186 mods across both trees and seven languages. All 14 new-colony tests reached the save/reload checkpoint. Translation error counts matched the 184-mod control in each language. One Ukrainian Duncanois reload logged a faction ideology generation exception. It did not recur on repeat runs and its cause remains unresolved. The Brazilian Portuguese control also logged a Quarry error. Full campaigns, complete lessons and switching trees in an existing save remain unverified.

| Tree | Subjects | Textbooks | Accepted by self-study filters | Seen in trader stock |
| --- | ---: | ---: | ---: | ---: |
| Workshop 2.1.2.0 | 106 | 47 | 38 | 47 |
| Duncanois 2.0 | 101 | 105 | 47 | 105 |

The stock test sampled each matching trade generator 384 times. A particular caravan may carry none of the books you need. Reapplying one book bonus 365 times left a single active effect. Progress survived reload and the expired bonus cleared.

The optional `-llhskqa` flag runs destructive test setup, activity-state assertions and save/reload only in a disposable profile. It requires `-quicktest` and an absolute `-savedatafolder=<isolated-profile>`. Add `-llbooks` for textbook checks and `-llstart=Mechanitor` for a specific scenario. Never use this flag for a normal colony. Passing these probes does not certify full classroom lessons, production jobs or all optional integrations. See [migration and validation details](docs/MIGRATION.md).


## Textbooks

Bulk goods caravans and orbital bulk traders can generate all textbook tiers in the tested HSK profile. Settlement and exotic inventories are more limited. Actual stock is random. Literate, sighted students look for reachable, permitted books matching their lesson. Some titles support classes only. A book does not grant an instant qualification.

The Workshop tree receives a rare psionics book through the original generator. Its hydrogeology volume now teaches hydrogeology and fluid dynamics. Back up saves before removing the addon or switching trees. See [the review cases](docs/KNOWLEDGE.md#book-regression-cases).
