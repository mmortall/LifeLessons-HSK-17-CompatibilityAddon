# Knowledge settings

The extended Duncanois test profile has 561 backgrounds without an explicit Life Lessons assignment. The addon uses an individual rule for each. Existing assignments take precedence. Skill levels already reflect background bonuses. Adding a partial subject reward on top of existing progress can therefore reward the same experience twice. The default grants only fully qualified subjects from skills. It still uses the final skill level, without subtracting background gains.

## Founder rules

In Custom mode, starting knowledge applies once, at new game creation. Only the chosen founding party counts. A role goes to one eligible specialist, ranked by relevant skill with ties decided by unassigned status, passion and finally roster order. Different roles may go to the same person. Babies, mutants, discarded candidates and later recruits receive no start award. Life Lessons supplies prerequisites. Disabling a source preserves earned knowledge.

| Scenario | Direct award in the expanded tree | Reason |
| --- | --- | --- |
| The Mechanist | Robotics, Programming, AdvancedConstruction, Engineering | Robotics II, droid fabricator and hibernation pad |
| Android Runner | Robotics, Programming, AdvancedScience, AdvancedMathematics | Starting Droids_E2 project. Rebuilding the supplied android printer still requires Droids_E1 and specialist study. |
| The Mechanitor | Programming, Electronics, Biology, AdvancedConstruction | Basic mechtech, gestator and subcore encoder |
| Archotech Cultist | ReadingWriting, BasicMathematics | Deciphering clues and coordinates. The patron supplies an artifact. |
| The Gravship | Piloting for the navigator, Mechanics for the technician | Operating and maintaining an existing ship |
| The Anomaly | BasicScience, Computers for one researcher | Research expedition |
| Sanguophage | AdvancedConstruction for the builder | Deathrest casket |
| Deserters Conquest | FirstAid, AdvancedFirstAid for the designated medic | Explicit medic role |
| Legation | Speaking and ReadingWriting for the envoy, Mechanics and Electronics for the technician | Diplomacy and the explicitly described technical secret |
| NovaScenario | Construction | Build a habitat |
| LostTribe, MoonFall | BasicFabrication for a crafter, PlantCare for a grower | Tribal subsistence |
| TheRichExplorer | Computers, BasicMathematics | Glitterworld simulator experience |
| Crashlanded_Nuclear_Fallout | AdvancedFabrication for a crafter | Starting stone processing project |
| Crashlanded, Tutorial, Expedition | None | Travel and survival alone imply no profession |
| NakedBrutality, BloodthirstyTribe | None | Unknown expertise or escape without a designated profession |
| TwoTails, ChJAndroidResistance, HMC_LostHomunculus, RevengeAsari | None | Species and circumstances alone imply no individual trade |
| BadTrip | None | Possession of numerous projects gives no evidence that the survivors were professional researchers |

The optional research setting grants the Life Lessons prerequisites of explicit scenario research projects to every eligible founder. It is off by default. It does not recursively award every building, recipe or later colony discovery. Imported or unsupported scenarios receive no named award. Missing optional subjects are skipped. The Workshop tree has different subjects and only approximate equivalents. Both first aid levels use Anatomy there. They do not imply drug manufacturing.

### Learning modifiers

An eligible racial specialty, positive skill aptitude or matching ideology adds 10% to the Life Lessons learning multiplier. Multiple matches still give 10%. The three sources have separate toggles. Existing native job XP factors remain in effect. The modifier is calculated at learning time and does not unlock knowledge or grant XP on conversion. The original, extended backstory and skills-only presets exclude these additions.

- Racial specialties compare a race's explicit yield, quality or work-speed stat with the neutral value, for example Dova plant harvest yield. Global learning speed is already handled by Life Lessons for work rewards.
- Aptitudes use the effective RimWorld skill aptitude, including applicable genetic modifiers. An aptitude bonus is independent of the current level.
- Transhumanism supports electronics, robotics and bionics, nature primacy supports plant and ecology topics, ranching supports ecology and human primacy supports artisan work.

## Sources

- Original coverage requires a template for every present childhood and adulthood. A missing template cancels the pair. A child without an adulthood can qualify.
- Extended uses templates independently and fills gaps with [profile scenarios](SCENARIOS.md). Both presets disable skill grants.
- Custom defaults to both sources and skill unlocks. Original means any existing Life Lessons template, including mod support. HSK enables extra scenarios and narrative checks. Supplements to existing templates require both sources. A new upstream template takes precedence.
- The 151 additional rules cover 19 base game and DLC entries, 8 Core SK, 2 Skynet, 79 Childhood Backstories and 43 Elderhood entries. 118 award subjects. 33 deliberately grant none, including placeholders and specializations without a relevant subject. These count as covered. Elderhood uses its own pawn component.
- A land steward gets PlantCare and Geology from managing both industries. A bookworm who stopped reading retains literacy. A tribal archer gets no medical qualification from archery. These are balance choices. Background grants follow Life Lessons prerequisites.

## Learning in play

Each option below is on by default and can be turned off in the addon settings.

- **Keep xp without the basics.** Life Lessons drops all xp for a topic whose prerequisite is unfinished. The addon keeps it instead, in the topic's record, without opening the topic. Once the last prerequisite is done, a topic whose kept xp is full opens with the usual letter. The daily cap and learning modifiers still apply. Banking is meant as a hard path, not free learning: it keeps a set share of each gain (30% by default, a slider under the setting) while a bar is empty, and that share falls as the bar fills, to nothing at about 75% of the bar, so the topic never fills by banking alone. Finish the basics to open the topic and keep what was banked.
- **Xp sources panel.** The knowledge viewer lists the recipes the colony can make now that give xp for the selected topic, with their benches. It also lists the buildings that teach the topic, the missing prerequisites and which colonists can learn the topic now. Recipes behind unfinished research are counted but not named.
- **Colonists teach each other.** After a chitchat (20%) or a deep talk (35%), a colonist may tell another about a topic the speaker has finished and the listener has not. The listener gains about 4–56 theory before Life Lessons modifiers (base 15, ×0.5–2.5 for the listener's Intellectual skill, ×0.5–1.5 for the speaker's Social skill). Topics whose theory is already full are skipped; topics the listener can study now come first. With kept xp on, a topic the listener cannot study yet is kept. Each listener learns this way at most twice a day.
- **Xp popups.** A floating "+N topic" text appears over a colonist who gains knowledge xp. Small work gains are summed and shown at most every 600 ticks for each colonist. Kept xp is shown grey with the missing basics. Once a kept bar is 20% full, an orange "learn the basics" line shows at most once a day per colonist and topic. A gain that completes a topic is left to the letter.

- **Teachers, lessons and rumors.** Settlements and caravans sell teacher study kits (3 tiers) and textbooks; see [the README](../README.md#teachers-and-knowledge-trade). A kit picks the pioneering topic first, then the least finished one, and gives xp only to the theory or practice the topic still needs. The colonist studies it at a seat (+5%), with a table (+5%) in a study room (+15%). A paid kit is not cut by the daily cap but counts toward it; live talks and guest classes still obey the cap. The teacher's skill grows slowly (100/140/180 xp per tier before passion and learning factor). A kit has stack limit 1 and is not destroyed on use: `CompUseEffect_HSKLesson.Wear` takes ceil(20-33.4%) of max hit points per study (3-5 studies from full), then destroys it, leaves `Filth_Trash` and sends `LL17KitWornOut`; the study job drops a kit that survived. `LocalizeBooks` also relabels `LLNeurotrainer_*` from the translated proficiency label, because LL builds those labels before the addon translates proficiencies.

## Profile audit

An isolated alpha.5 run evaluated each of 1,482 backgrounds without skill grants or a second contributing story. 257 did not independently grant literacy. This alone is not evidence of illiteracy. For example, tracking animals and reading books are distinct skills. Later life or skill rules may grant literacy.

The audit compared positive background bonuses of at least five against the eight direct first-tier subjects for construction, mining, crafting, medicine, intellectual work, cooking, social work and plants. 86 backgrounds had 88 missing skill/subject pairs. These bonuses are only one part of a pawn's final skill level. [Targeted supplements](SCENARIOS.md#template-supplements) address 19 pairs directly and nine further subjects supported by biographical details. Other pairs remain subject to the selected skill thresholds. A software developer's crafting bonus does not by itself establish workshop experience in background-only mode.

With HSK corrections enabled, six childhood records constrain automatic skill inferences. These filters also apply at level-up. They never delete existing knowledge, block study or veto an adult template. Skills-only mode ignores these filters. Updating from alpha.5 recovers missing supplements once without rerolling backgrounds.

## Skill policies

- **Missing** uses skill minimums if any present story lacks an enabled rule or no stories exist.
- **Add** adds the increase in the largest qualifying share to earned XP once per subject. For example, 20% earned plus 50% gives 70%. A saved credit record prevents repeated awards. Pre-migration records use a minimum on first reconciliation because their prior credit is unknown.
- **Unlock** (default) skips every percentage entry in the table. Construction 10 therefore gives ordinary construction only. It adds no advanced XP.
- **Replace** ignores direct background awards and uses skill minimums. Existing knowledge is never removed.
- The four tier levels default to 5/10/15/20. Literacy requires Intellectual 5 or age 18+ with any enabled skill at 10 or a passionate skill at 6. All four literacy settings are adjustable. Passion alone gives no XP.
- Skills are checked at initialization, reload and level gains. Guaranteed background grants are recovered once on migration. Old random rolls are preserved. Test new background policies with fresh pawns.

## Skill mapping

Only subjects available in the loaded Life Lessons tree are granted. A dash means no additional mapped subject at that tier; it does not invent a missing qualification. Alternate HSK content remains an external dependency.

| Actual skill | 5 | 10 | 15 | 20 |
| --- | --- | --- | --- | --- |
| Construction | Construction | 50% practical + theoretical XP in AdvancedConstruction | AdvancedConstruction complete | Engineering |
| Crafting | BasicFabrication | Smithing | AdvancedFabrication | Machining or Mechanics |
| Mining | Geology | Mineralogy | AdvancedGeology | 50% Hydrogeology |
| Plants | PlantCare | Cultivation or 25% Biology | Fertilization or 50% Biology | 50% Hydroponics or 75% Biology |
| Animals | 50% Ecology or 12.5% Biology | Ecology or 25% Biology | 50% Biology | 75% Biology |
| Melee | 12.5% FirstAid | 25% FirstAid | 37.5% FirstAid | 50% FirstAid |
| Shooting | 12.5% FirstAid | 25% FirstAid | 37.5% FirstAid | 50% FirstAid |
| Medicine | FirstAid | AdvancedFirstAid or 50% Medical | Medical | 50% GeneralSurgery |
| Cooking | Cooking | SkilledCooking | Baking | 50% PressureCooking |
| Intellectual | BasicMathematics | BasicScience | AdvancedMathematics | AdvancedScience |
| Social | Speaking | — | — | — |
| Artistic | 50% BasicFabrication | Artisan or BasicFabrication | 50% Glassworking | — |

The second option applies only if the first subject is absent. Shared subjects use the highest qualifying share across skills. Disabled skills do not supply automatic grants or literacy. Skills grant only the target subject and do not automatically complete its prerequisites. Skill loss never removes knowledge.

## Scope

These mappings address knowledge checks. They do not bypass disabled work types, missing materials, research, reachability, health, ideology or other construction rules. A qualified pawn can still be unable to build for those reasons.

The addon restores knowledge within the installed content tree. Switching a save to a different content tree requires a separate migration test.

## Earlier validation (alpha.2)

See [recorded runtime evidence](https://github.com/mmortall/LifeLessons-HSK-17-CompatibilityAddon/blob/main/docs/evidence/knowledge-2026-12-14.json). New-colony testing exercises real game pawn generation, unsupported backgrounds, early component access, construction boundaries, literacy boundaries, skill learning, unchanged random choices, empty random options and save/reload. The existing private-content save was tested separately; it is not evidence that the save can be switched to unchanged upstream content.


## Book regression cases

Run in a new disposable profile with `-quicktest -savedatafolder=<absolute-path> -llhskqa -llbooks -llstart=Mechanitor`. Inspect the runtime and book JSON before and after reload, the acceptance marker and the game log. Repeat with each external tree installed separately.

1. Compare actual textbook classes against distinct IDs, labels, positive prices and effective learning modifiers.
2. Check every eligible self-study subject against the resolved ingredient filters. Literacy itself must remain learnable without reading a book.
3. Exercise matching tag generators 384 times each, record sampled sellers, and compare the same seeded run after reload.
4. Enumerate debug candidates for loot, ruins, ancient sites, caches, treasures, quests and rewards. Custom generators can bypass this enumeration.
5. Put a real book on the map. Invoke the classroom selector with a controlled lesson. Test literacy, correct subject, forbidden status, mismatched subject and cancellation.
6. Refresh one textbook bonus 365 times, check one entry remains, save it and expire it after reload.
7. Inject broken modifier and activity references, preserve unrelated valid entries and restore active study progress.
8. Check learning limits, reset, persistence, no duplicate skill credit, and starter mechs without a knowledge component.
9. Compare settings and title translations across both trees. Inspect language errors separately from HSK baseline.
10. Validate XML structure, placeholders, distribution allowlist and negative archive tests. Production builds must contain only the addon assembly.

This tests generated stock, not an actual purchase. The classroom probe uses a controlled lesson, not a complete scheduled school day. Repeated registration simulates repeated readings without advancing a colony by a year.
