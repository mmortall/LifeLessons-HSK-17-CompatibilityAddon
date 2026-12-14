# Knowledge settings

The tested profile supplies 1,482 backstories. Of these, 1,331 have Life Lessons templates and 1,313 of those also list positive skill gains. Skill levels already reflect background bonuses. Adding a partial subject reward on top of existing progress can therefore reward the same experience twice. The default grants only fully qualified subjects from skills. It still uses the final skill level, without subtracting background gains.

## Sources

- Original coverage requires a template for every present childhood and adulthood. A missing template cancels the pair. A child without an adulthood can qualify.
- Extended uses templates independently and fills gaps with [profile scenarios](SCENARIOS.md). Both presets disable skill grants.
- Custom defaults to both sources and skill unlocks. Original means any existing Life Lessons template, including mod support. HSK enables extra scenarios and narrative checks. Supplements to existing templates require both sources. A new upstream template takes precedence.
- The 151 additional rules cover 19 base game and DLC entries, 8 Core SK, 2 Skynet, 79 Childhood Backstories and 43 Elderhood entries. 118 award subjects. 33 deliberately grant none, including placeholders and specializations without a relevant subject. These count as covered. Elderhood uses its own pawn component.
- A land steward gets PlantCare and Geology from managing both industries. A bookworm who stopped reading retains literacy. A tribal archer gets no medical qualification from archery. These are balance choices. Background grants follow Life Lessons prerequisites.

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
