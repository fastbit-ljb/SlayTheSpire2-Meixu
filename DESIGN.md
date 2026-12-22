# DESIGN - Meixu (玫叙)

## Intent
Play as **Meixu (玫叙)**, a white-haired, crimson-eyed traveling mage wielding a wand, dark star-cross grimoire, and a tiny winged horned familiar. Players inscribe **Rose (蔷薇)**, **Gleam (星芒)**, and **Aether (秘流)** Runes into her 3-slot Grimoire in deliberate order to build **Arcana (秘能)** and recite order-sensitive **Woven Spells (编织法术)**, tuned at roughly **2× vanilla character strength** for an empowering spell-weaving feel.

## Decisions
- **Character identity**: Name `Meixu` / `玫叙`, 90 HP, 99 Gold, 3 Max Energy, 0 base Orb slots, `CharacterGender.Feminine` (`she/her/hers` / `她/她的`).
- **2× vanilla power tuning (deliberate native departure)**: Per user request ("角色强度是原版的2倍"), starting HP (90 vs native 66–80), Starter Relic (+2 turn-1 Energy), Basic Strike (12→16 vs vanilla 6→9) and Basic Defend (10→14 vs vanilla 5→8), Grimoire formula, pool cards, Power, and Potion are scaled to roughly 2× vanilla output while preserving `CardTag.Strike` and `CardTag.Defend` compatibility.
  - *Onboarding*: Familiar 4/4/2 10-card starter structure stays easy to grasp while letting turn-1 plays feel immediately impactful.
  - *Compatibility*: Retains `CardTag.Strike` and `CardTag.Defend` so all vanilla/mod effects inspecting those tags continue working.
  - *Balance*: Intentionally tuned ~2× above vanilla baselines for a high-power mage fantasy; finite Grimoire capacity (3), Arcana cap (6), and 2-Arcana costs prevent trivial zero-setup infinites.
- **Core mechanic — Ordered Grimoire + Arcana**:
  - Secondary resource **Arcana (`秘能`)**: bounded `0..6`, starts each combat at `0`, combat persistence, `None` turn-start policy.
  - Ordered combat buffer **Grimoire (`魔导书`)**: capacity `3`, combat lifetime, source cards move to the normal Discard Pile. Each accepted inscription appends the Rune in order and grants `+1 Arcana`. Overflow at `3/3` leaves the recorded Runes and Arcana unchanged while the played card still resolves its normal damage/Block/draw effect.
  - Deterministic order-sensitive compile formula (`编织法术 / Woven Spell`, 0 Energy, `Exhaust`, requires `2 Arcana`):
    - Base per Rune: `Rose (蔷薇)` = +10 Damage; `Gleam (星芒)` = +8 Block; `Aether (秘流)` = +6 Damage & +6 Block.
    - **Finale Resonance**: The 3rd (last) Rune's contribution is doubled.
    - **Alternating Cadence**: If Rune 1 ≠ Rune 2 and Rune 2 ≠ Rune 3, add +8 Damage and +8 Block.
  - Named `Arcana` / `秘能`, `Gleam` / `星芒`, `Rose` / `蔷薇`, `Aether` / `秘流` to avoid colliding with vanilla Regent's `Stars` (`辉星`).
- **Dual Character-Select Artwork**: Both user-approved outpainted 1920×1200 artworks — **Sunlit Tracks (铁轨花草, default)** and **Alchemy Workshop (炼金工坊)** — ship in the `.pck`, paired with a Mod-owned toggle button in the top-left of the Character Select screen when Meixu is selected, plus a cropped 132×195 `select.png` character-select button portrait.
- **Art scope**: `local-image` for `character_select` (132×195) and both `character_background` images (1920×1200). All remaining visuals (combat body, rest/merchant bodies, top icon, energy orb/icons, card/relic/potion/power icons) use checked vanilla/template placeholders for this first playable build.
- Output player-facing text in English and Simplified Chinese in vanilla STS2 style.
- Plays in singleplayer and multiplayer.

## Current Scope
- Playable Character `Meixu` (`MeixuCardPool`, `MeixuRelicPool`, `MeixuPotionPool`, crimson-rose/gold theme, bilingual `characters.json` + Architect dialogue).
- Local character-select background switcher button toggling between the two adapted 1920×1200 select backgrounds (`background.png` and `background_alt.png`) plus custom `select.png`.
- Starter Relic `FamiliarSatchel` (`使魔五芒袋`).
- 10-card starter deck: 4 `MeixuStrike`, 4 `MeixuDefend`, 1 `RoseInscription`, 1 `ReciteVerse`.
- 8 non-Basic pool Cards (filling Shop's ≥2 Attack / ≥2 Skill / ≥1 Power requirement): `ThornStarbolt`, `BroomstickSweep`, `CrimsonMantle`, `AlchemicalInfusion`, `AstralSurge`, `RoseJudgment`, `GrimoireResonance`, `PentagramSeal`, plus Token Card `WovenSpell`.
- 1 custom Buff Power `GrimoireResonancePower`.
- 1 character-scoped Potion `StarlightTonic`.
- Combat HUD counter beside the Energy counter displaying live `Arcana` and ordered `Grimoire` Runes, plus native card payment lines on `WovenSpell` and `AstralSurge`.

## Not Now
- Looping background music (`星辰泪.wav` — custom BGM/loops are unsupported in current STS2/RitsuLib virtual FMOD events).
- Custom combat body, rest/merchant bodies, combat cue animations, top-panel icon, energy orb layers/icons, and card/relic/potion/power illustrations (kept on checked placeholders for now; can be added in later art passes).
- Locked character-select portrait and map marker (unverified consumers; stay on checked fallbacks).
- Expanded 75-card full-roster card pool, Orobas transcendence/refinement mappings, and non-Architect vanilla Ancient dialogues.

## Open Hypotheses
- Exact 2× scaling numbers across Acts 1–3 and multiplayer party HP scaling have not yet been human-playtested and may be tuned after playtesting.
