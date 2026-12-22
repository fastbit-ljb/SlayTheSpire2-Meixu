# 玫叙（Meixu）全量设计总表（权威契约版）

> **用途**：供美术（会话 A）、玩法代码与本地化（`T3` 及后续批次）、特效（`MeixuCode/Visuals/`）、音频（`MeixuCode/Audio/`）及整合会话（编译/打包/上传）并行开发时**统一锁定类名、图片 Slug、精确数值、能力/遗物/药水与 VFX 调用入口**。修改已锁定条目时请在 `COLLAB.md` 留痕。

---

## 0. 总体定位与核心机制契约

- **角色**：`MeixuCharacter`（`MEIXU_CHARACTER_MEIXU_CHARACTER`），`80 HP` / `99 Gold` / `3 MaxEnergy` / `0 BaseOrbSlotCount` / `CharacterGender.Feminine`。
- **强度基准**：**约原版 1.5×–1.6×**（高于参考表《海洋混混 V24/V25》的 ~1.2×–1.35×）。**硬约束**：基础打击 `MeixuStrike`（`6→9`）与基础防御 `MeixuDefend`（`5→8`）严格保持原版数值。
- **秘能（`MeixuArcana`）**：战斗内次要资源 `MEIXU_SECONDARY_RESOURCE_ARCANA`，`BaseMaxArcana = 6`、`HardMaxArcana = 12`（可通过 `ISecondaryResourceHookListener` 动态提升上限），回合开始不重置，战斗结束清空；批次 2 新增 `GetMax(Player)`、`SpendAllAsync(Player, CardModel?, AbstractModel?)`。
- **魔导书（`MeixuGrimoire`）**：3 槽有序铭纹缓冲区（`Rose` 蔷薇 / `Gleam` 星芒 / `Aether` 秘流）。溢出时不覆盖已有铭纹与秘能，仅结算牌面本身效果。
  - 咏唱生成 `WovenSpell`（编织法术，0 费，消耗，需 2 点秘能）：基础 **蔷薇 +8 伤 / 星芒 +6 盾 / 秘流 +5 伤 +5 盾**；升级各 +4 伤 / +4 盾。
  - **终章共鸣**：第 3 枚铭纹贡献 ×2。
  - **交错韵律**：若 `R1 ≠ R2` 且 `R2 ≠ R3`，额外 `+6 伤 / +6 盾`。
  - 批次 2 新增 `CompileCount`、`GetCompileCount(Player)`、`GetDistinctRuneCount(Player)`、`Clear(Player)`；`TryInscribeAsync` 写入 `Rose` 时检查并触发 `BloomingVenomPower`。
- **体量总计**：**89 张卡**（基础 4 + 普通 22 + 罕见 27 + 稀有 26 + 衍生 3 + 先古 2 + 多人专属 5；主单人池 79 张）+ **14 个自定义能力** + **9 件角色遗物**（1+1+1+1+2+3）+ **3 瓶角色药水**（1+1+1）+ **9 位原版先古对话**。

### 五大流派与交叉联动矩阵

| 流派 | 核心资源/机制 | 独立起防方案 | 关键跨线联动 |
|------|---------------|--------------|--------------|
| **1. 魔导编织流** | 3 槽铭纹、`WovenSpell`、`InvertVerse`、咏唱次数 | `ReciteVerse` / `QuillFlourish` / `GrimoireResonance` | 写蔷薇同步挂毒（`BloomingVenom`）；满槽触发交错韵律 |
| **2. 秘能爆发流** | `Arcana`、`SpendAllAsync`、上限扩展、`ManaAegis` | `ArcanaWard` / `ManaAegisPower` / `AlchemyBrew` | 倾泻秘能同时叠盾（`ManaAegis`）与放大 `StarlightCannon`/`PrismRift` |
| **3. 蔷薇荆棘流** | `ThornsPower` 主动收益、`Plating`、高格挡 | `ThornGarden` / `CrimsonBrier` / `EternalBriar` | `ThornLash`/`BriarBurst` 将荆棘转化为即时输出 |
| **4. 毒刺花海流** | `PoisonPower`、`BloomingVenom`、翻倍/即时引爆 | `CatMortar` / `CrimsonReprieve` / `RoseBanner` | `BloomingVenom` 让每次铭刻蔷薇都给全体挂毒 |
| **5. 使魔音符流** | 0 费 `RoseNote`、多段 0 费连击、`FamiliarPatrol` | `RoseNote` / `FamiliarDelivery` / `WitchHatWard` | `RoseNote` 0 费兼顾抽牌+格挡+秘能+秘流，触发 `FamiliarPatrol` 追击 |

---

## 1. 全量 88 张卡牌完整设计表

> **说明**：`E` = 能量费用，`A` = 秘能需求/消耗。批次 0+1 数值直接核对自 `MeixuCode/Cards/*.cs` 与 `Meixu/localization/zhs/cards.json`；批次 2 的 `Play*` 方法均已在 `MeixuCode/Visuals/MeixuVfx.Batch2.cs` 实现；批次 3–5 优先复用 `MeixuCode/Visuals/MeixuVfx.Archetypes.cs` 参数化接口。

### 1.1 批次 0+1（v0.2.0 已有代码与美术，25 张）

| 批次 | 编号 | C# 类名 | 图片 Slug | 中文 / 英文名 | 稀有度 | 类型 | 目标 | 费用 | 关键词 | 基础 → 升级效果 | 流派 | VFX 调用 |
|------|------|---------|-----------|---------------|--------|------|------|------|--------|-----------------|------|----------|
| B0+1 | C01 | `MeixuStrike` | `meixu_strike` | 打击 / Strike | Basic | Attack | AnyEnemy | 1E | `Strike` | 造成 `6→9` 点伤害（锁定原版） | 通用 | `PlayWandShot(Strike)` |
| B0+1 | C02 | `MeixuDefend` | `meixu_defend` | 防御 / Defend | Basic | Skill | Self | 1E | `Defend` | 获得 `5→8` 点格挡（锁定原版） | 通用 | `PlayBarrierWard(Defend)` |
| B0+1 | C03 | `RoseInscription` | `rose_inscription` | 蔷薇铭刻 / Rose Inscription | Basic | Attack | AnyEnemy | 1E | - | 造成 `6→8` 点伤害；生成 `1` 张 `RoseBlade`；铭刻 `Rose` | 编织/飞刃 | `PlayWandShot(RoseInscription)` |
| B0+1 | C04 | `ReciteVerse` | `recite_verse` | 咏唱定式 / Recite Verse | Basic | Skill | Self | `1→0E` | - | 获得 `5→8` 点格挡；抽 `1` 张；满槽咏唱 `WovenSpell`，否则铭刻 `Gleam` | 编织 | `PlayBarrierWard(ReciteVerse)` |
| B0+1 | C05 | `ThornStarbolt` | `thorn_starbolt` | 荆棘星矢 / Thorn Starbolt | Common | Attack | AnyEnemy | 1E | - | 造成 `7→10` 点伤害；抽 `1` 张；生成 `1` 张 `RoseBlade`；铭刻 `Rose` | 编织/蔷薇/飞刃 | `PlayWandShot(ThornStarbolt)` |
| B0+1 | C06 | `BroomstickSweep` | `broomstick_sweep` | 扫帚掠袭 / Broomstick Sweep | Common | Attack | AllEnemies | 1E | - | 全体 `6→9` 点伤害；抽 `1` 张；铭刻 `Aether` | 编织 | `PlayBroomstickSweep` |
| B0+1 | C07 | `CrimsonMantle` | `crimson_mantle` | 红衬披肩 / Crimson Mantle | Common | Skill | Self | 1E | - | 获得 `7→10` 点格挡；生成 `1→2` 张 `RoseBlade`；铭刻 `Gleam` | 编织/飞刃 | `PlayBarrierWard(CrimsonMantle)` |
| B0+1 | C08 | `AlchemicalInfusion` | `alchemical_infusion` | 炼金注能 / Alchemical Infusion | Common | Skill | Self | 1E | - | 抽 `2→3` 张牌；铭刻 `Aether` | 编织/秘能 | `PlayArcaneChannel(AlchemicalInfusion)` |
| B0+1 | C09 | `RoseDart` | `rose_dart` | 蔷薇飞针 / Rose Dart | Common | Attack | AnyEnemy | 0E | - | 造成 `5→7` 点伤害；抽 `1` 张；铭刻 `Rose` | 编织/音符 | `PlayWandShot(RoseDart)` |
| B0+1 | C10 | `FamiliarPounce` | `familiar_pounce` | 使魔飞扑 / Familiar Pounce | Common | Attack | AnyEnemy | 1E | - | 造成 `6→8` 点伤害；`2→3` 层虚弱；生成 `1` 张 `RoseBlade`；铭刻 `Gleam` | 使魔/飞刃 | `PlayFamiliarPounce` |
| B0+1 | C11 | `PetalVolley` | `petal_volley` | 花瓣齐射 / Petal Volley | Common | Attack | AnyEnemy | 1E | - | 造成 `4→5` 点伤害；生成 `2→3` 张 `RoseBlade`；铭刻 `Rose` | 编织/蔷薇/飞刃 | `PlayPetalVolley` |
| B0+1 | C12 | `StarlightSlash` | `starlight_slash` | 星芒杖击 / Starlight Slash | Common | Attack | AnyEnemy | 0E | - | 造成 `5→8` 点伤害；抽 `1` 张；`+1` 秘能 | 秘能 | `PlayWandShot(StarlightSlash)` |
| B0+1 | C13 | `WitchHatWard` | `witch_hat_ward` | 巫帽庇护 / Witch Hat Ward | Common | Skill | Self | 1E | - | 获得 `8→12` 点格挡；抽 1 张牌；铭刻 `Gleam` | 编织 | `PlayBarrierWard(WitchHatWard)` |
| B0+1 | C14 | `FamiliarFetch` | `familiar_fetch` | 五芒拾遗 / Familiar Fetch | Common | Skill | Self | 0E | - | 抽 `1→2` 张牌；`+1` 秘能；铭刻 `Aether` | 使魔/秘能 | `PlayFamiliarFetch` |
| B0+1 | C15 | `QuillFlourish` | `quill_flourish` | 羽笔收束 / Quill Flourish | Common | Skill | Self | 0E | - | 获得 `4→7` 点格挡；抽 `1` 张；满槽咏唱 `WovenSpell`，否则铭刻 `Aether` | 编织 | `PlayArcaneChannel(QuillFlourish)` |
| B0+1 | C16 | `AlchemyBrew` | `alchemy_brew` | 炼金调和 / Alchemy Brew | Common | Skill | Self | 0E | - | 获得 `4→6` 点格挡；`+2→3` 秘能；抽 `1` 张 | 秘能 | `PlayArcaneChannel(AlchemyBrew)` |
| B0+1 | C17 | `AstralSurge` | `astral_surge` | 星辰涌动 / Astral Surge | Uncommon | Skill | Self | 0E / 花2A | - | 获得 `2` 能量；抽 `2→3` 张牌 | 秘能 | `PlayArcaneChannel(AstralSurge)` |
| B0+1 | C18 | `RoseJudgment` | `rose_judgment` | 蔷薇审判 / Rose Judgment | Uncommon | Attack | AnyEnemy | 1E | - | 造成 `10→14` 点伤害；`2→3` 易伤；生成 `2→3` 张 `RoseBlade`；满槽咏唱 `WovenSpell` | 编织/飞刃 | `PlayRoseJudgmentFinisher` |
| B0+1 | C19 | `GrimoireResonance` | `grimoire_resonance` | 魔导共鸣 / Grimoire Resonance | Uncommon | Power | Self | 1E | - | 施加 `6→9` 层 `GrimoireResonancePower` | 编织 | `PlayArcaneChannel(GrimoireResonance)` |
| B0+1 | C20 | `ArcanaBeam` | `arcana_beam` | 秘能贯射 / Arcana Beam | Uncommon | Attack | AnyEnemy | 1E / 花2A | - | 造成 `16→22` 点伤害；抽 `2` 张 | 秘能 | `PlayArcanaBeamFinisher` |
| B0+1 | C21 | `InvertVerse` | `invert_verse` | 倒装咏唱 / Invert Verse | Uncommon | Skill | Self | 0E | - | 翻转魔导书顺序；`6→9` 格挡；`+1→2` 秘能；抽 1 张 | 编织 | `PlayArcaneChannel(InvertVerse)` |
| B0+1 | C22 | `ThornGarden` | `thorn_garden` | 棘蔷花障 / Thorn Garden | Uncommon | Skill | Self | 1E | - | `8→11` 格挡；`3→5` 荆棘；生成 `1→2` 张 `RoseBlade`；铭刻 `Rose` | 蔷薇/飞刃 | `PlayBarrierWard(ThornGarden)` |
| B0+1 | C23 | `PentagramSeal` | `pentagram_seal` | 五芒秘印 / Pentagram Seal | Rare | Skill | Self | 1E | - | `+2→3` 秘能；按 `Rose/Gleam/Aether` 填满并立即咏唱 `WovenSpell` | 编织/秘能 | `PlayPentagramSealFinisher` |
| B0+1 | C24 | `CrimsonStarfall` | `crimson_starfall` | 绯星陨落 / Crimson Starfall | Rare | Attack | AllEnemies | 1E / 花3A | - | 全体 `22→28` 点伤害；抽 `1` 张；铭刻 `Rose` | 秘能 | `PlayCrimsonStarfallFinisher` |
| B0+1 | C25 | `WovenSpell` | `woven_spell` | 编织法术 / Woven Spell | Token | Attack | AnyEnemy | 0E / 花2A | 消耗 | 基础 `8→12` 伤 + `6→10` 盾（叠加魔导书公式） | 编织 | `PlayWovenSpellRelease` |

### 1.2 批次 2（美术 `T1` 已完成，代码 `T3` 待领，特效 `T9` 已完成，16 张）

| 批次 | 编号 | C# 类名 | 图片 Slug | 中文 / 英文名 | 稀有度 | 类型 | 目标 | 费用 | 关键词 | 基础 → 升级效果 | 流派 | VFX 调用 (`MeixuVfx.Batch2.cs`) |
|------|------|---------|-----------|---------------|--------|------|------|------|--------|-----------------|------|--------------------------------|
| B2 | C26 | `RoseNote` | `rose_note` | 玫瑰音符 / Rose Note | Token | Skill | Self | 0E | 消耗 | `3→6` 格挡；抽 1 张；`+1` 秘能；铭刻 `Aether`（`GainsBlock => true`） | 音符/通用 | `PlayRoseNote` |
| B2 | C27 | `VenomRose` | `venom_rose` | 毒刺玫瑰 / Venom Rose | Common | Attack | AnyEnemy | 1E | - | 造成 `5→7` 点伤害；`4→6` 中毒；生成 `1` 张 `RoseBlade`；铭刻 `Rose` | 毒刺/编织/飞刃 | `PlayVenomRose` |
| B2 | C28 | `BroomDive` | `broom_dive` | 扫帚俯冲 / Broom Dive | Common | Attack | AnyEnemy | 1E | - | 造成 `11→15` 点伤害；若本回合打过技能牌，抽 1 张并 `+1` 秘能 | 音符/秘能 | `PlayBroomDive` |
| B2 | C29 | `QuickCast` | `quick_cast` | 瞬发咏唱 / Quick Cast | Common | Attack | AnyEnemy | 0E | - | 造成 `5→7` 点伤害；将 `1→2` 张 `RoseNote` 加入手牌 | 音符 | `PlayQuickCast` |
| B2 | C30 | `GleamPulse` | `gleam_pulse` | 辉光脉冲 / Gleam Pulse | Common | Attack | AllEnemies | 1E | - | 全体 `5→8` 点伤害；`1→2` 虚弱；抽 `1` 张；铭刻 `Gleam` | 编织/控制 | `PlayGleamPulse` |
| B2 | C31 | `ThornLash` | `thorn_lash` | 荆棘鞭挞 / Thorn Lash | Common | Attack | AnyEnemy | 1E | - | 获得 `2→3` 荆棘；造成 `9→12 + 2×荆棘` 伤害（`ComputedDamage`） | 蔷薇 | `PlayThornLash` |
| B2 | C32 | `ArcanaWard` | `arcana_ward` | 秘能护罩 / Arcana Ward | Common | Skill | Self | 1E | - | 获得 `7→10 + (2→3)×秘能` 格挡（`ComputedBlock`） | 秘能 | `PlayArcanaWard` |
| B2 | C33 | `BottledStarlight` | `bottled_starlight` | 瓶装星光 / Bottled Starlight | Common | Skill | Self | 1E | - | `+2→3` 秘能；将 `1→2` 张 `RoseNote` 加入手牌；铭刻 `Gleam` | 秘能/音符 | `PlayBottledStarlight` |
| B2 | C34 | `CatMortar` | `cat_mortar` | 猫猫研钵 / Cat Mortar | Common | Skill | AllEnemies | 1E | - | 获得 `5→7` 格挡；全体 `4→6` 中毒；抽 `1` 张 | 毒刺/使魔 | `PlayCatMortar` |
| B2 | C35 | `PrologueScribe` | `prologue_scribe` | 序章抄录 / Prologue Scribe | Common | Skill | Self | 0E | 固有 | 抽 `1→2` 张；铭刻 `Rose`（若满则 `+2` 秘能） | 编织/通用 | `PlayPrologueScribe` |
| B2 | C36 | `StardustTwirl` | `stardust_twirl` | 星尘旋舞 / Stardust Twirl | Common | Skill | Self | 1E | - | 获得 `9→13` 格挡；若魔导书含 `≥2` 种不同铭纹，`+1` 能量并抽 1 张 | 编织 | `PlayStardustTwirl` |
| B2 | C37 | `ManaAegis` | `mana_aegis` | 魔力神盾 / Mana Aegis | Uncommon | Power | Self | 1E | - | 施加 `4→6` 层 `ManaAegisPower` | 秘能 | `PlayManaAegisCast` |
| B2 | C38 | `FamiliarPatrol` | `familiar_patrol` | 使魔巡逻 / Familiar Patrol | Uncommon | Power | Self | 1E | - | 施加 `4→6` 层 `FamiliarPatrolPower` | 使魔/音符/飞刃 | `PlayFamiliarPatrolCast` |
| B2 | C39 | `BloomingVenom` | `blooming_venom` | 绽放之毒 / Blooming Venom | Uncommon | Power | Self | 1E | - | 施加 `3→5` 层 `BloomingVenomPower` | 毒刺/编织 | `PlayBloomingVenomCast` |
| B2 | C40 | `StarlightCannon` | `starlight_cannon` | 星光巨炮 / Starlight Cannon | Uncommon | Attack | AnyEnemy | 1E / 需1A+耗尽 | - | 耗尽秘能，造成 `9→12 × (1 + extra)` 点伤害 | 秘能 | `PlayStarlightCannonFinisher` |
| B2 | C41 | `RapidReweave` | `rapid_reweave` | 疾速重编 / Rapid Reweave | Uncommon | Skill | Self | 1E | - | 若满槽咏唱 1 张本回合 0 费 `WovenSpell`；铭刻 `Gleam`；抽 `2→3` 张 | 编织 | `PlayRapidReweave` |

### 1.3 批次 3（美术 `T5` 本步完成，代码待领，18 张罕见）

| 批次 | 编号 | C# 类名 | 图片 Slug | 中文 / 英文名 | 稀有度 | 类型 | 目标 | 费用 | 关键词 | 基础 → 升级效果 | 流派 | VFX 调用 (`Archetypes`) |
|------|------|---------|-----------|---------------|--------|------|------|------|--------|-----------------|------|------------------------|
| B3 | C42 | `RoseBarrage` | `rose_barrage` | 蔷薇齐射 / Rose Barrage | Uncommon | Attack | AnyEnemy | 1E / 耗尽A | - | 耗尽秘能，造成 `10→14 × (1 + spent)` 点伤害；铭刻 `Rose` | 秘能/编织 | `PlayElementalBolt(..., Rose, heavy: true)` |
| B3 | C43 | `CrimsonBrier` | `crimson_brier` | 绯红棘墙 / Crimson Brier | Uncommon | Skill | Self | 1E | - | 获得 `10→14` 格挡、`3→5` 荆棘；铭刻 `Rose` | 蔷薇 | `PlayElementalNova(..., Rose)` |
| B3 | C44 | `BriarBurst` | `briar_burst` | 荆棘爆裂 / Briar Burst | Uncommon | Attack | AllEnemies | 1E | - | 全体 `8→11 + (2→3)×荆棘` 计算伤害 | 蔷薇 | `PlayElementalNova(..., Rose)` |
| B3 | C45 | `VenomCatalyst` | `venom_catalyst` | 毒液触媒 / Venom Catalyst | Uncommon | Skill | AnyEnemy | 1E | 消耗 / 升级保留 | 使目标中毒层数翻倍；铭刻 `Aether` | 毒刺 | `PlayElementalBolt(..., Venom)` |
| B3 | C46 | `NightshadePetal` | `nightshade_petal` | 茄毒花瓣 / Nightshade Petal | Uncommon | Attack | AllEnemies | 1E | - | 全体 `6→8` 伤害、`4→6` 中毒、`1→2` 虚弱；生成 `1→2` 张 `RoseBlade` | 毒刺/飞刃 | `PlayElementalNova(..., Venom)` |
| B3 | C47 | `CatnipChorus` | `catnip_chorus` | 猫薄荷协奏 / Catnip Chorus | Uncommon | Skill | Self | 1E | - | 将 `2→3` 张 `RoseNote` 加入手牌；`+1` 能量 | 音符/使魔 | `PlayPowerTriggerPing(..., Starlight)` |
| B3 | C48 | `AetherLens` | `aether_lens` | 秘流透镜 / Aether Lens | Uncommon | Skill | Self | 1E | - | 抽 `2→3` 张；`+2` 秘能；铭刻 `Aether` | 秘能/编织 | `PlayPowerTriggerPing(..., Aether)` |
| B3 | C49 | `VerseEcho` | `verse_echo` | 诗节回响 / Verse Echo | Uncommon | Skill | Self | `1→0E` | - | 若满槽咏唱 2 张本回合 0 费 `WovenSpell`；否则铭刻 `Aether` 并 `+2→3` 秘能 | 编织 | `PlayPowerTriggerPing(..., Prism)` |
| B3 | C50 | `MoonlitCadence` | `moonlit_cadence` | 月华节拍 / Moonlit Cadence | Uncommon | Power | Self | 1E | - | 施加 `6→9` 层 `MoonlitCadencePower` | 编织 | `PlayPowerTriggerPing(..., Gleam)` |
| B3 | C51 | `ArcanaConduit` | `arcana_conduit` | 秘能导管 / Arcana Conduit | Uncommon | Power | Self | 1E | - | 施加 `1→2` 层 `ArcanaConduitPower`（每层秘能上限 +2、回合开始 +1 秘能） | 秘能 | `PlayPowerTriggerPing(..., Aether)` |
| B3 | C52 | `ThornAura` | `thorn_aura` | 棘冠光环 / Thorn Aura | Uncommon | Power | Self | 1E | - | 施加 `3→5` 层 `ThornAuraPower` | 蔷薇 | `PlayPowerTriggerPing(..., Rose)` |
| B3 | C53 | `FamiliarDelivery` | `familiar_delivery` | 使魔快递 / Familiar Delivery | Uncommon | Power | Self | 1E | - | 施加 `1→2` 层 `FamiliarDeliveryPower` | 使魔/音符 | `PlayPowerTriggerPing(..., Starlight)` |
| B3 | C54 | `StarlightParry` | `starlight_parry` | 星光格挡 / Starlight Parry | Uncommon | Skill | Self | 1E | - | `10→14` 格挡、`5→8` 活力；铭刻 `Gleam` | 通用/编织 | `PlayPowerTriggerPing(..., Starlight)` |
| B3 | C55 | `CrimsonReprieve` | `crimson_reprieve` | 绯红喘息 / Crimson Reprieve | Uncommon | Skill | Self | 1E | - | `11→15` 格挡、`1→2` 残影；铭刻 `Gleam` | 防御/编织 | `PlayBarrierWard(CrimsonMantle)` |
| B3 | C56 | `AlchemistFlask` | `alchemist_flask` | 炼金烧瓶 / Alchemist Flask | Uncommon | Skill | AllEnemies | 1E | - | 全体 `6→9` 中毒；`+2→3` 秘能 | 毒刺/秘能 | `PlayElementalNova(..., Venom)` |
| B3 | C57 | `GrimoireBookmark` | `grimoire_bookmark` | 魔导书签 / Grimoire Bookmark | Uncommon | Skill | Self | 0E | 保留 | 抽 `1→2` 张；重复铭刻最新一枚铭纹（空书时铭刻 `Rose`） | 编织 | `PlayPowerTriggerPing(..., Prism)` |
| B3 | C58 | `WitchCackle` | `witch_cackle` | 魔女轻笑 / Witch Cackle | Uncommon | Skill | AllEnemies | 1E | - | 全体 `2→3` 易伤、`2→3` 虚弱；将 1 张 `RoseNote` 加入手牌 | 控制/音符 | `PlayElementalNova(..., Prism)` |
| B3 | C59 | `PetalCyclone` | `petal_cyclone` | 花瓣旋风 / Petal Cyclone | Uncommon | Attack | AllEnemies | 1E | - | 全体 `5→7 × (2 + 不同铭纹种类数)` 点伤害；抽 `1` 张 | 编织/蔷薇 | `PlayElementalNova(..., Rose)` |

### 1.4 批次 4（`T6` 待出图，16 张稀有）

| 批次 | 编号 | C# 类名 | 图片 Slug | 中文 / 英文名 | 稀有度 | 类型 | 目标 | 费用 | 关键词 | 基础 → 升级效果 | 流派 | VFX 调用 (`Archetypes`) |
|------|------|---------|-----------|---------------|--------|------|------|------|--------|-----------------|------|------------------------|
| B4 | C60 | `GrandGrimoire` | `grand_grimoire` | 大魔导典 / Grand Grimoire | Rare | Power | Self | `1→0E` | - | 施加 1 层 `GrandGrimoirePower` | 编织 | `PlayPowerTriggerPing(..., Prism)` |
| B4 | C61 | `ArcanaAscension` | `arcana_ascension` | 秘能升华 / Arcana Ascension | Rare | Power | Self | `1→0E` | - | 施加 1 层 `ArcanaAscensionPower` | 秘能 | `PlayPowerTriggerPing(..., Aether)` |
| B4 | C62 | `QueenOfThorns` | `queen_of_thorns` | 荆棘女王 / Queen of Thorns | Rare | Power | Self | `1→0E` | - | 施加 1 层 `QueenOfThornsPower` | 蔷薇 | `PlayPowerTriggerPing(..., Rose)` |
| B4 | C63 | `VenomousBloom` | `venomous_bloom` | 剧毒盛放 / Venomous Bloom | Rare | Power | Self | `1→0E` | - | 施加 1 层 `VenomousBloomPower` | 毒刺 | `PlayPowerTriggerPing(..., Venom)` |
| B4 | C64 | `FamiliarSymphony` | `familiar_symphony` | 使魔交响 / Familiar Symphony | Rare | Power | Self | `1→0E` | - | 施加 1 层 `FamiliarSymphonyPower` | 使魔/音符 | `PlayPowerTriggerPing(..., Starlight)` |
| B4 | C65 | `RoseApocalypse` | `rose_apocalypse` | 蔷薇末世 / Rose Apocalypse | Rare | Attack | AllEnemies | 2E | - | 全体 `24→32 + (6→9)×CompileCount` 点伤害；抽 `2` 张 | 编织 | `PlayAnimeFinisher(..., Rose, aoe: true)` |
| B4 | C66 | `SupernovaGrimoire` | `supernova_grimoire` | 超新星书 / Supernova Grimoire | Rare | Attack | AnyEnemy | 1E / 需3A | - | 造成 `26→36` 伤害；若含 3 种不同铭纹，对其余敌人造成 50% 溅射伤害、`+1` 能量并抽 `1` 张 | 编织/秘能 | `PlayAnimeFinisher(..., Prism)` |
| B4 | C67 | `AstralSovereign` | `astral_sovereign` | 星穹主权 / Astral Sovereign | Rare | Skill | Self | `1→0E` | 消耗 | 补满秘能；获得 `2→3` 缓冲；按 `Rose/Gleam/Aether` 写入魔导书 | 秘能/防御 | `PlayPowerTriggerPing(..., Prism)` |
| B4 | C68 | `CrimsonCataclysm` | `crimson_cataclysm` | 绯红灾变 / Crimson Cataclysm | Rare | Attack | AllEnemies | XE | - | 全体 `10→14 × X` 伤害、`4→6 × X` 中毒 | 毒刺/爆发 | `PlayAnimeFinisher(..., Venom, aoe: true)` |
| B4 | C69 | `EternalBriar` | `eternal_briar` | 永恒棘堡 / Eternal Briar | Rare | Skill | Self | 1E | - | `15→21` 格挡、`4→6` 荆棘、`3→5` 覆甲 | 蔷薇 | `PlayElementalNova(..., Rose)` |
| B4 | C70 | `PlagueRose` | `plague_rose` | 瘟疫蔷薇 / Plague Rose | Rare | Skill | AllEnemies | 1E | 消耗 | 全体 `6→9` 中毒，随后立即触发所有敌人中毒结算 1 次；抽 `1` 张 | 毒刺 | `PlayAnimeFinisher(..., Venom, aoe: true)` |
| B4 | C71 | `StarlightMirage` | `starlight_mirage` | 星光幻影 / Starlight Mirage | Rare | Skill | Self | `1→0E` | 消耗、保留 | 选择 1 张手牌，生成 `1→2` 张本回合 0 费消耗复制品 | 通用 | `PlayPowerTriggerPing(..., Starlight)` |
| B4 | C72 | `FamiliarStampede` | `familiar_stampede` | 使魔群扑 / Familiar Stampede | Rare | Attack | RandomEnemy | 1E | - | 对随机敌人造成 `8→11` 伤害 × `(3 + 本回合已打出的 0 费牌数)` 次 | 使魔/音符 | `PlayElementalBolt(..., Starlight, heavy: true)` |
| B4 | C73 | `GrimoireOverclock` | `grimoire_overclock` | 魔导超频 / Grimoire Overclock | Rare | Skill | Self | 1E | 消耗 | 抽 `3→4` 张；`+2` 能量；`+3` 秘能；将 2 张 `RoseNote` 加入手牌 | 通用/音符 | `PlayPowerTriggerPing(..., Prism)` |
| B4 | C74 | `PrismRift` | `prism_rift` | 棱镜裂隙 / Prism Rift | Rare | Attack | AnyEnemy | 1E / 耗尽A | - | 耗尽秘能，造成 `14→18 + (5→7)×spent` 伤害；若 `spent ≥ 4`，额外 `14→18` 格挡；抽 `1` 张 | 秘能 | `PlayAnimeFinisher(..., Prism)` |
| B4 | C75 | `TwilightWaltz` | `twilight_waltz` | 暮光圆舞 / Twilight Waltz | Rare | Skill | Self | 1E | - | `14→18` 格挡；翻转魔导书顺序；若满槽咏唱 1 张本回合 0 费 `WovenSpell` 并 `+1→2` 能量 | 编织 | `PlayPowerTriggerPing(..., Gleam)` |

### 1.5 批次 5（`T7` 待出图，13 张：6 稀有 + 2 先古竖版 `606×852` + 5 多人专属）

| 批次 | 编号 | C# 类名 | 图片 Slug | 中文 / 英文名 | 稀有度 | 类型 | 目标 | 费用 | 关键词 | 基础 → 升级效果 | 流派 | VFX 调用 (`Archetypes`) |
|------|------|---------|-----------|---------------|--------|------|------|------|--------|-----------------|------|------------------------|
| B5 | C76 | `RoseExecution` | `rose_execution` | 蔷薇处决 / Rose Execution | Rare | Attack | AnyEnemy | 1E | - | 造成 `18→24` 伤害；目标每有 1 层易伤/虚弱/中毒，额外 `+3→5` 伤害；抽 `1` 张 | 毒刺/终结 | `PlayAnimeFinisher(..., Rose)` |
| B5 | C77 | `CelestialSanctum` | `celestial_sanctum` | 星界圣域 / Celestial Sanctum | Rare | Skill | Self | 1E | 消耗 | `14→20` 格挡、`2→3` 残影；将 2 张 `RoseNote` 加入手牌 | 防御/音符 | `PlayElementalNova(..., Gleam)` |
| B5 | C78 | `VenomousWaltz` | `venomous_waltz` | 毒蔷圆舞 / Venomous Waltz | Rare | Attack | AllEnemies | 1E | - | 全体 `10→14` 伤害；使所有敌人中毒层数 `+5→7`；铭刻 `Rose` | 毒刺/编织 | `PlayElementalNova(..., Venom)` |
| B5 | C79 | `StarlightOmnibus` | `starlight_omnibus` | 星光全集 / Starlight Omnibus | Rare | Skill | Self | 1E | 消耗 | 从抽牌堆与弃牌堆各随机检索 `1→2` 张不同铭纹/0 费牌并置入本回合 0 费手牌；`+2` 秘能 | 编织/音符 | `PlayPowerTriggerPing(..., Starlight)` |
| B5 | C80 | `AetherTempest` | `aether_tempest` | 秘流风暴 / Aether Tempest | Rare | Attack | AllEnemies | 1E | - | 全体 `11→15` 伤害；每有 1 点当前秘能额外对随机敌人造成 `3→5` 伤害；抽 `1` 张 | 秘能 | `PlayAnimeFinisher(..., Aether, aoe: true)` |
| B5 | C81 | `BroomstickComet` | `broomstick_comet` | 彗星扫帚 / Broomstick Comet | Rare | Attack | AllEnemies | 1E | - | 全体 `14→18` 伤害；抽 `2→3` 张；本回合打过 `≥3` 张牌时费用改为 0 并获得 `10→14` 格挡 | 音符/节奏 | `PlayElementalNova(..., Starlight)` |
| B5 | C82 | `CrimsonFinale` | `crimson_finale` | 绯红终章 / Crimson Finale | Ancient (`ArchaicTooth`: `RoseInscription`) | Attack | AnyEnemy | 1E | 先古竖版 `606×852` | 造成 `18→24` 伤害；铭刻 `Rose`；若满槽则咏唱 0 秘能 `WovenSpell` 并额外 `+10→14` 伤害 | 编织 | `PlayAnimeFinisher(..., Rose)` |
| B5 | C83 | `AstralGrimoire` | `astral_grimoire` | 星穹魔典 / Astral Grimoire | Ancient (`DustyTome`) | Power | Self | `1→0E` | 固有、先古竖版 `606×852` | 打出攻击/技能/能力时若有空位自动铭刻 `Rose`/`Gleam`/`Aether`；`WovenSpell` 基础伤盾翻倍（复用 `grimoire_resonance` 图标） | 编织 | `PlayPowerTriggerPing(..., Prism)` |
| B5 | C84 | `StarlightCanopy` | `starlight_canopy` | 星光穹顶 / Starlight Canopy | Uncommon | Skill | AllAllies | 1E | `MultiplayerOnly` | 所有玩家获得 `11→15` 格挡；若你 `≥2` 秘能，所有玩家再获 `1` 残影 | 多人/秘能 | `PlayAllyBlessing(..., Gleam)` |
| B5 | C85 | `SharedGrimoire` | `shared_grimoire` | 共享魔导书 / Shared Grimoire | Uncommon | Skill | AllAllies | `1→0E` | `MultiplayerOnly` | 所有玩家抽 `2` 张并 `+1` 能量；自身 `+2` 秘能 | 多人/通用 | `PlayAllyBlessing(..., Aether)` |
| B5 | C86 | `RoseBanner` | `rose_banner` | 蔷薇战旗 / Rose Banner | Uncommon | Skill | AllEnemies | 1E | `MultiplayerOnly` | 移除所有敌人至多 1 层人工制品，并施加 `2→3` 易伤、`2→3` 虚弱、`4→6` 中毒 | 多人/毒刺 | `PlayElementalNova(..., Rose)` |
| B5 | C87 | `ChorusOfFamiliars` | `chorus_of_familiars` | 使魔大合唱 / Chorus of Familiars | Rare | Skill | AllAllies | 1E | 保留、消耗、`MultiplayerOnly` | 每有一名持有负面状态的敌人，所有玩家 `+1` 能量、抽 `1` 张、`5→8` 格挡 | 多人/爆发 | `PlayAllyBlessing(..., Starlight)` |
| B5 | C88 | `CrimsonPact` | `crimson_pact` | 绯红契约 / Crimson Pact | Rare | Skill | AllAllies | `2→1E` | `MultiplayerOnly` | 所有玩家获 `6→9` 活力、`4→6` 荆棘、`1` 缓冲；自身铭刻 `Rose` 并 `+3` 秘能 | 多人/终结 | `PlayAllyBlessing(..., Prism)` |
| 高频 | C89 | `RoseBlade` | `rose_blade` | 蔷薇飞刃 / Rose Blade | Token | Attack | AnyEnemy | 0E | 消耗 | 造成 `4→6` 点伤害 | 飞刃/通用 | `PlayRoseBladeSlash` |
| 雷电 | C90 | `ChainArc` | `chain_arc` | 连锁电弧 / Chain Arc | Common | Attack | AnyEnemy | 1E | - | 造成 `7→9` 伤害并向其他敌人弹射 `2→3` 次造成 `5→7` 伤害（无其他敌人时追加 1 次 `5→7` 落雷）；铭刻 `Aether` 并抽 1 张 | 雷电/秘流 | `PlayChainLightningHop` |
| 雷电 | C91 | `StormConduit` | `storm_conduit` | 雷暴导管 / Storm Conduit | Uncommon | Power | Self | `1→0E` | - | 施加 `4` 层 `StormConduitPower`（升级降为 0 费） | 雷电/高频 | `PlayStormConduitCast` |
| 雷电 | C92 | `AstralThunderbolt` | `astral_thunderbolt` | 天罚雷链 / Astral Thunderbolt | Rare | Attack | AnyEnemy | 1E / 耗尽A | - | 花费全部秘能；造成 `14→18` 伤害并弹射 `2+耗费A` 次造成 `7→10` 伤害（仅剩 1 敌时改为 `4→6` 落雷）；抽 1 张 | 雷电/终结 | `PlayAstralThunderboltClimax` + `PlayChainLightningHop` |

---

## 2. 全量 13 个自定义能力（Powers）设计表

| # | 批次 | C# 类名 | 图标 Slug | 中文 / 英文名 | 类型 | 效果（`Amount` 为层数） | 图标状态 |
|---|------|---------|-----------|---------------|------|-------------------------|----------|
| 1 | B0+1 | `GrimoireResonancePower` | `grimoire_resonance` | 魔导共鸣 / Grimoire Resonance | Buff | 每当你咏唱生成 `WovenSpell` 时，获得 `{Amount}` 点格挡 | 已完成并上线 |
| 2 | B2 | `ManaAegisPower` | `mana_aegis` | 魔力神盾 / Mana Aegis | Buff | `ISecondaryResourceHookListener.AfterSecondaryResourceSpent`：每消耗 1 点秘能，获得 `{Amount}` 点格挡 | T1 已完成 (`session_a`) |
| 3 | B2 | `FamiliarPatrolPower` | `familiar_patrol` | 使魔巡逻 / Familiar Patrol | Buff | 回合开始将 1 张 `RoseNote` 与 1 张 `RoseBlade` 加入手牌；打出 0 费牌时对随机敌人造成 `{Amount}` 点无加成伤害 | T1 已完成 (`session_a`) |
| 4 | B2 | `BloomingVenomPower` | `blooming_venom` | 绽放之毒 / Blooming Venom | Buff | 每当你向魔导书写入 `Rose` 铭纹时，对所有敌人施加 `{Amount}` 层中毒 | T1 已完成 (`session_a`) |
| 5 | B3 | `MoonlitCadencePower` | `moonlit_cadence` | 月华节拍 / Moonlit Cadence | Buff | 每当你触发「交错韵律」或咏唱满 3 铭纹时，获得 `{Amount}` 格挡并抽 1 张（抽牌每回合至多 2 次） | T5 已完成 (`session_a`) |
| 6 | B3 | `ArcanaConduitPower` | `arcana_conduit` | 秘能导管 / Arcana Conduit | Buff | 秘能上限 `+{Amount×2}`（封顶 `HardMaxArcana=12`）；每回合开始获得 `{Amount}` 点秘能 | T5 已完成 (`session_a`) |
| 7 | B3 | `ThornAuraPower` | `thorn_aura` | 棘冠光环 / Thorn Aura | Buff | 每回合开始获得 `{Amount}` 点荆棘；受到攻击时对攻击者额外施加 1 层虚弱 | T5 已完成 (`session_a`) |
| 8 | B3 | `FamiliarDeliveryPower` | `familiar_delivery` | 使魔快递 / Familiar Delivery | Buff | 每回合开始将 `{Amount}` 张 `RoseNote` 加入手牌，且本回合首张 `RoseNote` 额外抽 1 张 | T5 已完成 (`session_a`) |
| 9 | B4 | `GrandGrimoirePower` | `grand_grimoire` | 大魔导典 / Grand Grimoire | Buff | 每次咏唱 `WovenSpell` 时额外复制 1 张本回合 0 费 `WovenSpell`（不耗秘能，每回合至多 `{Amount}` 次） | T6 待画 |
| 10 | B4 | `ArcanaAscensionPower` | `arcana_ascension` | 秘能升华 / Arcana Ascension | Buff | 秘能上限 +3；每当你消耗秘能后，获得 `{Amount}` 层活力并抽 1 张（抽牌每回合至多 2 次） | T6 待画 |
| 11 | B4 | `QueenOfThornsPower` | `queen_of_thorns` | 荆棘女王 / Queen of Thorns | Buff | 每当你获得荆棘时，对随机敌人造成等同于当前荆棘 `{Amount}` 倍的伤害；获得 1 点格挡同步追加 1 荆棘（封顶每回合 4 次） | T6 待画 |
| 12 | B4 | `VenomousBloomPower` | `venomous_bloom` | 剧毒盛放 / Venomous Bloom | Buff | 施加中毒时额外 `+{Amount×2}` 层；敌人中毒回合末结算后**不衰减** | T6 待画 |
| 13 | B4 | `FamiliarSymphonyPower` | `familiar_symphony` | 使魔交响 / Familiar Symphony | Buff | 每打出 3 张 0 费牌，获得 `{Amount}` 点能量、抽 1 张并铭刻 1 枚随机缺失铭纹 | T6 待画 |
| 15 | 雷电 | `StormConduitPower` | `storm_conduit` | 雷暴导管 / Storm Conduit | Buff | 每当你打出 0 费牌或向魔导书写入 `Aether` 铭纹时，对随机敌人造成 `{Amount}` 点伤害并向另一名敌人传导 1 次 `{Amount}` 点电弧伤害 | 已完成 |

> 注：`AstralGrimoire`（B5 先古卡 C83）对应的 `AstralGrimoirePower` 共享 `grimoire_resonance` 图标（或整合会话可决定是否复用）。

---

## 3. 全量 9 件角色遗物（Relics）设计表（`1 初始 + 1 先古 + 1 商店 + 1 普通 + 2 罕见 + 3 稀有`）

| # | 批次 | C# 类名 | 图标 Slug | 中文 / 英文名 | 稀有度 | 获取途径 | 效果 | 图标状态 |
|---|------|---------|-----------|---------------|--------|----------|------|----------|
| 1 | B0+1 | `FamiliarSatchel` | `familiar_satchel` | 使魔五芒袋 / Familiar Satchel | Starter | 开局自带 | 每场战斗开始时获得 1 点能量；每回合每打出 3 张牌获 1 点能量并抽 1 张（至多 2 次） | 已完成并上线 |
| 2 | B6 | `StarlightSatchel` | `starlight_satchel` | 星穹五芒袋 / Starlight Satchel | Ancient | `TouchOfOrobas` 替换 `FamiliarSatchel` | 每场战斗开始获得 2 点能量、2 点秘能，并将 1 张 `RoseNote+` 加入手牌；每回合每打出 3 张牌获 1 点能量并抽 1 张（至多 3 次） | 已完成 |
| 3 | B6 | `RoseWaxSeal` | `rose_wax_seal` | 蔷薇火漆 / Rose Wax Seal | Common | 普通/宝箱/商人 | 每场战斗首次向魔导书写入 `Rose` 时，获得 8 点格挡并对所有敌人施加 3 层中毒 | T8 待画 |
| 4 | B6 | `SilverQuill` | `silver_quill` | 银羽魔笔 / Silver Quill | Shop | 商人 | 每当你咏唱生成 `WovenSpell` 时，获得 1 点秘能并抽 1 张牌（每回合至多 2 次） | T8 待画 |
| 5 | B6 | `ThornBrooch` | `thorn_brooch` | 棘花胸针 / Thorn Brooch | Uncommon | 奖励/宝箱/商人 | 每场战斗开始获得 4 点荆棘；每当你打出含 `Thorns` 的牌时获得 4 点格挡 | T8 待画 |
| 6 | B6 | `VenomVialPendant` | `venom_vial_pendant` | 毒瓶吊坠 / Venom Vial Pendant | Uncommon | 奖励/宝箱/商人 | 战斗开始对所有敌人施加 4 层中毒；敌人首次中毒 ≥10 时施加 2 层虚弱 | T8 待画 |
| 7 | B6 | `PrismAstrolabe` | `prism_astrolabe` | 棱镜星盘 / Prism Astrolabe | Rare | 精英/Boss/宝箱/商人 | 秘能上限 +2；每当你消耗 `≥3` 点秘能时，对随机敌人造成 12 点伤害并获 6 点格挡 | T8 待画 |
| 8 | B6 | `CrimsonDiadem` | `crimson_diadem` | 绯红花冠 / Crimson Diadem | Rare | 精英/Boss/宝箱/商人 | 每当你触发「交错韵律」时，获 1 点能量与 2 点荆棘 | T8 待画 |
| 9 | B6 | `WitchsCatBell` | `witchs_cat_bell` | 魔女猫铃 / Witch's Cat Bell | Rare | 精英/Boss/宝箱/商人 | 每打出 3 张 0 费牌，对所有敌人造成 7 点伤害并获 5 点格挡 | T8 待画 |

> 所有遗物图标均需 `256×256` RGBA 主图 + `big/<slug>.png` + 8px 白色描边 `<slug>_outline.png`。

---

## 4. 全量 3 瓶角色药水（Potions）设计表（均限战斗内使用 `CombatOnly`）

| # | 批次 | C# 类名 | 图标 Slug | 中文 / 英文名 | 稀有度 | 目标 | 效果 | 图标状态 |
|---|------|---------|-----------|---------------|--------|------|------|----------|
| 1 | B0+1 | `StarlightTonic` | `starlight_tonic` | 星露药剂 / Starlight Tonic | Common | AnyPlayer | 获得 3 点秘能并抽 2 张牌 | 已完成并上线 |
| 2 | B6 | `VenomRoseElixir` | `venom_rose_elixir` | 毒蔷甘露 / Venom Rose Elixir | Uncommon | AllEnemies | 对所有敌人施加 7 层中毒、2 层易伤与 2 层虚弱 | T8 待画 |
| 3 | B6 | `GrandArcanaDraught` | `grand_arcana_draught` | 秘能圣饮 / Grand Arcana Draught | Rare | Self | 补满秘能、获 2 点能量并立即按 `Rose/Gleam/Aether` 填满咏唱 1 张 0 费 `WovenSpell` | T8 待画 |

> 所有药水图标均需 `256×256` RGBA（向右倾斜约 `45°`）+ 8px 白色描边 `<slug>_outline.png`。

---

## 5. 9 位原版先古之民对话与内容包注册清单

- **已有**：`THE_ARCHITECT`（建筑师，v0.2.0 已有双语对话）。
- **批次 6 新增 8 位**：`NEOW`、`OROBAS`、`PAEL`、`TEZCATARA`、`NONUPEIPE`、`TANX`、`VAKUU`、`DARV`（全部用 `ancient_dialogue.py` 校验）。
- **RitsuLib 内容包挂载（整合会话 / 批次 5–6 代码）**：
  - `.ArchaicToothTranscendence<RoseInscription, CrimsonFinale>()`
  - `.DustyTomeCard<MeixuCharacter, AstralGrimoire>()`
  - `.TouchOfOrobasRefinement<FamiliarSatchel, StarlightSatchel>()`

---

## 6. 美术资产进度与规格总览

| 批次 | 看板任务 | 内容 | 规格 | 状态 |
|------|----------|------|------|------|
| B0+1 | - | 25 卡 + 1 遗物 + 1 药水 + 1 能力 + 选角/战斗/能量球/HUD | `1000×760` RGB / `256×256` RGBA | 已合入上线 (`v0.2.0`) |
| B2 | `T1` | 16 卡 + 3 能力（含 `big/`） | `1000×760` RGB / `256×256` RGBA | 完成（在 `art-staging/session_a/`） |
| B3 | `T5` | 18 卡 + 4 能力（含 `big/`） | `1000×760` RGB / `256×256` RGBA | 完成（在 `art-staging/session_a/`） |
| B4 | `T6` | 16 稀有卡 + 5 能力（含 `big/`） | `1000×760` RGB / `256×256` RGBA | 待画 |
| B5 | `T7` | 6 稀有 + 2 先古竖版 + 5 多人卡 | `1000×760` / 先古 **`606×852`** RGB | 待画 |
| B6 | `T8` | 8 遗物（含 `outline/big`）+ 2 药水（含 `outline`） | `256×256` RGBA | 待画 |
