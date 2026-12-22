# 玫叙（Meixu）全量 VFX 调用速查表

> 权威对应 [DESIGN_TABLE.md](../../DESIGN_TABLE.md)。所有方法均位于 `namespace Meixu.Visuals; internal static partial class MeixuVfx`。
> - **一档（Tier 1）**：古典精致魔法感——无震屏、无全屏压暗，高频出牌清爽不晃眼。
> - **二档（Tier 2）**：日系动漫三段式大招——短促蓄力压暗（`0.08~0.12s`）→ 高对比白芯斩痕/光柱/超新星/毒爆/裂隙 + 适度 `ScreenShake` → 余波星瓣消散。
> - 所有敌人触发特效均锚定胸口中心 `ResolveGlobalAnchor(..., waist: false)`，玩家头顶符号锚定 `ResolveGlobalTopClearance(...)`，避开血条、格挡与敌人意图。

## 文件组成

- `MeixuVfxTextures.cs`：23 张程序化 RGBA8 贴图 + 4 条宽度曲线 + 6 个内联 Godot `canvas_item` Shader（`ArcaneCircleShader`、`ShieldFlowShader`、`PillarFlowShader`、`VenomWispShader`、`PrismBeamShader`、`VortexSwirlShader`）
- `MeixuGrimoireHalo.cs`：常驻头顶 3 槽魔导书铭纹光环（含 `InvertVerse` 旋换与满槽呼吸环）
- `MeixuVfx.cs`：批次 0+1 全部 25 张卡 + 引擎底座（`partial`）
- `MeixuVfx.Batch2.cs`：批次 2 全部 16 张卡（C26–C41）+ 3 个能力（含 3 处 `DESIGN_TABLE.md` 签名回校重载）
- `MeixuVfx.Batch3.cs`：批次 3 全部 18 张罕见卡（C42–C59）+ 4 个罕见能力
- `MeixuVfx.Batch4.cs`：批次 4 全部 16 张稀有卡（C60–C75）+ 5 个稀有能力
- `MeixuVfx.Batch5And6.cs`：批次 5 全部 13 张卡（C76–C88）+ 批次 6 全部 8 件遗物 + 2 瓶药水
- `MeixuVfx.Archetypes.cs`：通用元素/遗物/药水/多人赐福/二档大招参数化预设库

## 1. 全量 88 张卡牌速查（C01–C88）

### 批次 0+1（25 张，已接入 `MeixuVfx.cs`）
| 编号 | 类名 | 调用入口 | 档位 |
|------|------|----------|------|
| C01 | `MeixuStrike` | `MeixuVfx.PlayWandShot(player, target, WandShotStyle.Strike)` | 一档 |
| C02 | `MeixuDefend` | `MeixuVfx.PlayBarrierWard(player, ShieldStyle.Defend)` | 一档 |
| C03 | `RoseInscription` | `MeixuVfx.PlayWandShot(player, target, WandShotStyle.RoseInscription)` | 一档 |
| C04 | `ReciteVerse` | `MeixuVfx.PlayBarrierWard(player, ShieldStyle.ReciteVerse)` | 一档 |
| C05 | `ThornStarbolt` | `MeixuVfx.PlayWandShot(player, target, WandShotStyle.ThornStarbolt)` | 一档 |
| C06 | `BroomstickSweep` | `MeixuVfx.PlayBroomstickSweep(player, targets)` | 一档 |
| C07 | `CrimsonMantle` | `MeixuVfx.PlayBarrierWard(player, ShieldStyle.CrimsonMantle)` | 一档 |
| C08 | `AlchemicalInfusion` | `MeixuVfx.PlayArcaneChannel(player, ChannelStyle.AlchemicalInfusion)` | 一档 |
| C09 | `RoseDart` | `MeixuVfx.PlayWandShot(player, target, WandShotStyle.RoseDart)` | 一档 |
| C10 | `FamiliarPounce` | `MeixuVfx.PlayFamiliarPounce(player, target)` | 一档 |
| C11 | `PetalVolley` | `MeixuVfx.PlayPetalVolley(player, target, hitCount)` | 一档 |
| C12 | `StarlightSlash` | `MeixuVfx.PlayWandShot(player, target, WandShotStyle.StarlightSlash)` | 一档 |
| C13 | `WitchHatWard` | `MeixuVfx.PlayBarrierWard(player, ShieldStyle.WitchHatWard)` | 一档 |
| C14 | `FamiliarFetch` | `MeixuVfx.PlayFamiliarFetch(player)` | 一档 |
| C15 | `QuillFlourish` | `MeixuVfx.PlayArcaneChannel(player, ChannelStyle.QuillFlourish)` | 一档 |
| C16 | `AlchemyBrew` | `MeixuVfx.PlayArcaneChannel(player, ChannelStyle.AlchemyBrew)` | 一档 |
| C17 | `AstralSurge` | `MeixuVfx.PlayArcaneChannel(player, ChannelStyle.AstralSurge)` | 一档 |
| C18 | `RoseJudgment` | `MeixuVfx.PlayRoseJudgmentFinisher(player, target)` | 二档 |
| C19 | `GrimoireResonance` | `MeixuVfx.PlayArcaneChannel(player, ChannelStyle.GrimoireResonance)` | 一档 |
| C20 | `ArcanaBeam` | `MeixuVfx.PlayArcanaBeamFinisher(player, target)` | 二档 |
| C21 | `InvertVerse` | `MeixuVfx.PlayArcaneChannel(player, ChannelStyle.InvertVerse)` | 一档 |
| C22 | `ThornGarden` | `MeixuVfx.PlayBarrierWard(player, ShieldStyle.ThornGarden)` | 一档 |
| C23 | `PentagramSeal` | `MeixuVfx.PlayPentagramSealFinisher(player)` | 二档 |
| C24 | `CrimsonStarfall` | `MeixuVfx.PlayCrimsonStarfallFinisher(player, targets)` | 二档 |
| C25 | `WovenSpell` | `MeixuVfx.PlayWovenSpellRelease(player, target, snapshotRunes)` | 二档 |

### 批次 2（16 张，`MeixuVfx.Batch2.cs`）
| 编号 | 类名 | 推荐调用入口 | 档位 | 备注 |
|------|------|--------------|------|------|
| C26 | `RoseNote` | `MeixuVfx.PlayRoseNote(player, null)` | 一档 | 自身 0 费音符 |
| C27 | `VenomRose` | `MeixuVfx.PlayVenomRose(player, target)` | 一档 | 单体攻击+毒 |
| C28 | `BroomDive` | `MeixuVfx.PlayBroomDive(player, target)` | 一档 | 单体俯冲 |
| C29 | `QuickCast` | `MeixuVfx.PlayQuickCast(player, target)` | 一档 | 已回校：`AnyEnemy` 攻击新增流光命中重载 |
| C30 | `GleamPulse` | `MeixuVfx.PlayGleamPulse(player, targets)` | 一档 | 全体脉冲 |
| C31 | `ThornLash` | `MeixuVfx.PlayThornLash(player, target)` | 一档 | S 形棘鞭 |
| C32 | `ArcanaWard` | `MeixuVfx.PlayArcanaWard(player)` | 一档 | 水晶护罩 |
| C33 | `BottledStarlight` | `MeixuVfx.PlayBottledStarlight(player)` | 一档 | 3 枚星光瓶球 |
| C34 | `CatMortar` | `MeixuVfx.PlayCatMortar(player, targets)` | 一档 | 已回校：`AllEnemies` 新增全体毒粉溅洒重载 |
| C35 | `PrologueScribe` | `MeixuVfx.PlayPrologueScribe(player)` | 一档 | 蔷薇铭印勾勒 |
| C36 | `StardustTwirl` | `MeixuVfx.PlayStardustTwirl(player, null)` | 一档 | 三色旋舞丝带 |
| C37 | `ManaAegis` | `MeixuVfx.PlayManaAegisCast(player)` | 一档 | 鸢形玫瑰圣盾 |
| C38 | `FamiliarPatrol` | `MeixuVfx.PlayFamiliarPatrolCast(player)` | 一档 | 巡哨星标弧 |
| C39 | `BloomingVenom` | `MeixuVfx.PlayBloomingVenomCast(player)` | 一档 | 已回校：`Self` 能力施放新增自身棘环毒雾重载 |
| C40 | `StarlightCannon` | `MeixuVfx.PlayStarlightCannonFinisher(player, target)` | 二档 | 三色棱镜魔炮大招 |
| C41 | `RapidReweave` | `MeixuVfx.PlayRapidReweave(player)` | 一档 | 翻花绳丝线网 |

### 批次 3（18 张罕见，`MeixuVfx.Batch3.cs`，全一档）
| 编号 | 类名 | 调用入口 |
|------|------|----------|
| C42 | `RoseBarrage` | `MeixuVfx.PlayRoseBarrage(player, target, spentArcana)` |
| C43 | `CrimsonBrier` | `MeixuVfx.PlayCrimsonBrier(player)` |
| C44 | `BriarBurst` | `MeixuVfx.PlayBriarBurst(player, targets)` |
| C45 | `VenomCatalyst` | `MeixuVfx.PlayVenomCatalyst(player, target)` |
| C46 | `NightshadePetal` | `MeixuVfx.PlayNightshadePetal(player, targets)` |
| C47 | `CatnipChorus` | `MeixuVfx.PlayCatnipChorus(player)` |
| C48 | `AetherLens` | `MeixuVfx.PlayAetherLens(player)` |
| C49 | `VerseEcho` | `MeixuVfx.PlayVerseEcho(player)` |
| C50 | `MoonlitCadence` | `MeixuVfx.PlayMoonlitCadenceCast(player)` |
| C51 | `ArcanaConduit` | `MeixuVfx.PlayArcanaConduitCast(player)` |
| C52 | `ThornAura` | `MeixuVfx.PlayThornAuraCast(player)` |
| C53 | `FamiliarDelivery` | `MeixuVfx.PlayFamiliarDeliveryCast(player)` |
| C54 | `StarlightParry` | `MeixuVfx.PlayStarlightParry(player)` |
| C55 | `CrimsonReprieve` | `MeixuVfx.PlayCrimsonReprieve(player)` |
| C56 | `AlchemistFlask` | `MeixuVfx.PlayAlchemistFlask(player, targets)` |
| C57 | `GrimoireBookmark` | `MeixuVfx.PlayGrimoireBookmark(player)` |
| C58 | `WitchCackle` | `MeixuVfx.PlayWitchCackle(player, targets)` |
| C59 | `PetalCyclone` | `MeixuVfx.PlayPetalCyclone(player, targets)` |

### 批次 4（16 张稀有，`MeixuVfx.Batch4.cs`）
| 编号 | 类名 | 调用入口 | 档位 |
|------|------|----------|------|
| C60 | `GrandGrimoire` | `MeixuVfx.PlayGrandGrimoireCast(player)` | 一档 |
| C61 | `ArcanaAscension` | `MeixuVfx.PlayArcanaAscensionCast(player)` | 一档 |
| C62 | `QueenOfThorns` | `MeixuVfx.PlayQueenOfThornsCast(player)` | 一档 |
| C63 | `VenomousBloom` | `MeixuVfx.PlayVenomousBloomCast(player)` | 一档 |
| C64 | `FamiliarSymphony` | `MeixuVfx.PlayFamiliarSymphonyCast(player)` | 一档 |
| C65 | `RoseApocalypse` | `MeixuVfx.PlayRoseApocalypseFinisher(player, targets, compileCount)` | 二档 |
| C66 | `SupernovaGrimoire` | `MeixuVfx.PlaySupernovaGrimoireFinisher(player, target, splashTargets)` | 二档 |
| C67 | `AstralSovereign` | `MeixuVfx.PlayAstralSovereign(player)` | 一档 |
| C68 | `CrimsonCataclysm` | `MeixuVfx.PlayCrimsonCataclysmFinisher(player, targets, xValue)` | 二档 |
| C69 | `EternalBriar` | `MeixuVfx.PlayEternalBriar(player)` | 一档 |
| C70 | `PlagueRose` | `MeixuVfx.PlayPlagueRoseFinisher(player, targets)` | 二档 |
| C71 | `StarlightMirage` | `MeixuVfx.PlayStarlightMirage(player)` | 一档 |
| C72 | `FamiliarStampede` | `MeixuVfx.PlayFamiliarStampede(player, hitTargets)` 或 `PlayFamiliarStampedeHit(player, target, hitIndex)` | 一档 |
| C73 | `GrimoireOverclock` | `MeixuVfx.PlayGrimoireOverclock(player)` | 一档 |
| C74 | `PrismRift` | `MeixuVfx.PlayPrismRiftFinisher(player, target, spentArcana)` | 二档 |
| C75 | `TwilightWaltz` | `MeixuVfx.PlayTwilightWaltz(player)` | 一档 |

### 批次 5（6 稀有 + 2 先古 + 5 多人，`MeixuVfx.Batch5And6.cs`）
| 编号 | 类名 | 调用入口 | 档位 |
|------|------|----------|------|
| C76 | `RoseExecution` | `MeixuVfx.PlayRoseExecutionFinisher(player, target, debuffCount)` | 二档 |
| C77 | `CelestialSanctum` | `MeixuVfx.PlayCelestialSanctum(player)` | 一档 |
| C78 | `VenomousWaltz` | `MeixuVfx.PlayVenomousWaltz(player, targets)` | 一档 |
| C79 | `StarlightOmnibus` | `MeixuVfx.PlayStarlightOmnibus(player)` | 一档 |
| C80 | `AetherTempest` | `MeixuVfx.PlayAetherTempestFinisher(player, targets, arcanaCount)` | 二档 |
| C81 | `BroomstickComet` | `MeixuVfx.PlayBroomstickComet(player, targets, zeroCostBoosted)` | 一档 |
| C82 | `CrimsonFinale` | `MeixuVfx.PlayCrimsonFinaleFinisher(player, target, compiledWoven)` | 二档 |
| C83 | `AstralGrimoire` | `MeixuVfx.PlayAstralGrimoireCast(player)` | 二档（克制弱震） |
| C84 | `StarlightCanopy` | `MeixuVfx.PlayStarlightCanopy(caster, allies, grantsBlur)` | 一档 |
| C85 | `SharedGrimoire` | `MeixuVfx.PlaySharedGrimoire(caster, allies)` | 一档 |
| C86 | `RoseBanner` | `MeixuVfx.PlayRoseBanner(caster, enemies)` | 一档 |
| C87 | `ChorusOfFamiliars` | `MeixuVfx.PlayChorusOfFamiliars(caster, allies, debuffedEnemyCount)` | 一档 |
| C88 | `CrimsonPact` | `MeixuVfx.PlayCrimsonPactFinisher(caster, allies)` | 二档（弱震） |

## 2. 全量 13 个自定义能力触发速查（+ `AstralGrimoirePower`）

| # | 能力 | 施放 | 触发（Proc） |
|---|------|------|--------------|
| 1 | `GrimoireResonancePower` | `PlayArcaneChannel(player, ChannelStyle.GrimoireResonance)` | `PlayPowerTriggerPing(player.Creature, MagicElement.Gleam)` |
| 2 | `ManaAegisPower` | `PlayManaAegisCast(player)` | `PlayManaAegisProc(player)` |
| 3 | `FamiliarPatrolPower` | `PlayFamiliarPatrolCast(player)` | `PlayFamiliarPatrolProc(player, target)` |
| 4 | `BloomingVenomPower` | `PlayBloomingVenomCast(player)` | `PlayBloomingVenomProc(enemies)` 或 `PlayBloomingVenomProc(target)` |
| 5 | `MoonlitCadencePower` | `PlayMoonlitCadenceCast(player)` | `PlayMoonlitCadenceProc(player)` |
| 6 | `ArcanaConduitPower` | `PlayArcanaConduitCast(player)` | `PlayArcanaConduitProc(player)` |
| 7 | `ThornAuraPower` | `PlayThornAuraCast(player)` | `PlayThornAuraProc(player, attacker)` |
| 8 | `FamiliarDeliveryPower` | `PlayFamiliarDeliveryCast(player)` | `PlayFamiliarDeliveryProc(player)` |
| 9 | `GrandGrimoirePower` | `PlayGrandGrimoireCast(player)` | `PlayGrandGrimoireProc(player)` |
| 10 | `ArcanaAscensionPower` | `PlayArcanaAscensionCast(player)` | `PlayArcanaAscensionProc(player)` |
| 11 | `QueenOfThornsPower` | `PlayQueenOfThornsCast(player)` | `PlayQueenOfThornsProc(player, target)` |
| 12 | `VenomousBloomPower` | `PlayVenomousBloomCast(player)` | `PlayVenomousBloomProc(target)` |
| 13 | `FamiliarSymphonyPower` | `PlayFamiliarSymphonyCast(player)` | `PlayFamiliarSymphonyProc(player)` |
| 14 | `AstralGrimoirePower` | `PlayAstralGrimoireCast(player)` | `PlayAstralGrimoireProc(player, inscribedRune)` |

## 3. 全量 9 件角色遗物触发速查

| # | 遗物 | 调用入口 |
|---|------|----------|
| 1 | `FamiliarSatchel` | `MeixuVfx.PlayRelicPulse(player, MagicElement.Starlight)` |
| 2 | `StarlightSatchel` | `MeixuVfx.PlayRelicStarlightSatchel(player)` |
| 3 | `RoseWaxSeal` | `MeixuVfx.PlayRelicRoseWaxSeal(player, enemies)` |
| 4 | `SilverQuill` | `MeixuVfx.PlayRelicSilverQuill(player)` |
| 5 | `ThornBrooch` | `MeixuVfx.PlayRelicThornBrooch(player)` |
| 6 | `VenomVialPendant` | `MeixuVfx.PlayRelicVenomVialPendant(player, enemies)` |
| 7 | `PrismAstrolabe` | `MeixuVfx.PlayRelicPrismAstrolabe(player, target)` |
| 8 | `CrimsonDiadem` | `MeixuVfx.PlayRelicCrimsonDiadem(player)` |
| 9 | `WitchsCatBell` | `MeixuVfx.PlayRelicWitchsCatBell(player, enemies)` |

## 4. 全量 3 瓶角色药水速查

| # | 药水 | 调用入口 |
|---|------|----------|
| 1 | `StarlightTonic` | `MeixuVfx.PlayArcaneChannel(player, ChannelStyle.StarlightTonic)` |
| 2 | `VenomRoseElixir` | `MeixuVfx.PlayPotionVenomRoseElixir(player, enemies)` |
| 3 | `GrandArcanaDraught` | `MeixuVfx.PlayPotionGrandArcanaDraught(player)` |
