# Mixed starting knowledge and skill floors

The addon preserves Life Lessons background grants and adds a minimum knowledge floor from actual pawn skill levels. This is an intentional HSK balance policy, not a claim about upstream design. Original Life Lessons files remain unchanged.

## Assignment and recovery

Mod settings offers **Grant knowledge from skills**, enabled by default. Turning it off disables skill-based literacy, proficiency floors, and grants on skill level-up. Both modes process background templates independently and retain existing records and XP.

- Each supported childhood/adulthood is processed separately. An unsupported background no longer cancels grants from the supported one.
- Literacy fallback requires Intellectual >=5, or age >=18 plus any skill >=10, or age >=18 plus Minor/Major passion in any skill >=6. Age alone never grants literacy. Explicit background literacy and existing learned literacy are preserved. There is no random literacy grant when these conditions are false.
- Actual skill levels count, including with unsupported backgrounds. Grants are cumulative and require the target proficiency to exist in the loaded tree.
- Background grants retain upstream prerequisite handling. Skill-based grants complete only the mapped subject: practical competence does not silently grant reading, mathematics, electronics or an entire prerequisite tree.
- Skill gains crossing any level boundary update knowledge immediately, including passion/literacy threshold 6. Initialize also reconciles levels when loading/spawning.
- Existing saves recover guaranteed background grants and skill floors. Existing records and XP are retained; old random background rolls are not rerolled. A saved per-pawn marker prevents repeated background recovery.
- New pawn random grants use a pawn/background seed and a private copy of weighted choices. Shared definitions are never depleted, and empty/invalid weighted choices are skipped.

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

The second option applies only if the first subject is absent. Percentages set a minimum in each XP pool. Overlapping subjects use the highest minimum. They never add together. Disabled skills do not supply automatic grants or literacy. Explicit background knowledge, including its prerequisites, remains independent. Skill and passion changes from traits count through the game's skill records. There is no second bonus for a trait name.

Construction 10 thus guarantees ordinary construction and starts advanced construction halfway. It does **not** mark advanced construction complete or grant its electronics prerequisites. Those prerequisites still apply to further learning. At level 15, AdvancedConstruction itself is complete; at 20, Engineering itself is complete. These practical skill grants do not auto-complete their theoretical prerequisites. ShipBuilding, all medical specialties, exotic physics and every manufacturing specialty are not automatically awarded from one high skill.

Partial credit is a floor: it never reduces an existing record, completes a subject by itself, or resets earned XP/daily XP counters. Losing skill levels does not remove previously acquired knowledge.

## Scope

These mappings address knowledge checks. They do not bypass disabled work types, missing materials, research, reachability, health, ideology or other construction rules. A qualified pawn can still be unable to build for those reasons.

The addon restores knowledge within the installed content tree. Switching a save to a different content tree requires a separate migration test.

## Earlier validation (alpha.2)

See [recorded runtime evidence](https://github.com/mmortall/LifeLessons-HSK-17-CompatibilityAddon/blob/main/docs/evidence/knowledge-2026-12-14.json). New-colony testing exercises real game pawn generation, unsupported backgrounds, early component access, construction boundaries, literacy boundaries, skill learning, unchanged random choices, empty random options and save/reload. The existing private-content save was tested separately; it is not evidence that the save can be switched to unchanged upstream content.
