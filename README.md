<div align="center">

<img src="./docs/previews/cover.png" width="180" alt="Meixu / 玫叙" />

# 玫叙 · Meixu

**《杀戮尖塔 2》原创魔法师可玩角色模组 / Playable Traveling Mage Character Mod for Slay the Spire 2**

[![Latest Release](https://img.shields.io/github/v/release/fastbit-ljb/SlayTheSpire2-Meixu?label=Download&color=d93860)](https://github.com/fastbit-ljb/SlayTheSpire2-Meixu/releases/latest)
[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3859384550-1b2838?logo=steam)](https://steamcommunity.com/sharedfiles/filedetails/?id=3859384550)
[![STS2 Version](https://img.shields.io/badge/STS2-%3E%3D%200.114.0%20(Tested%200.115.0)-2b6cb0)](#安装方法--installation)
[![Dependency](https://img.shields.io/badge/Requires-STS2--RitsuLib%20%3E%3D%200.6.22-d97706)](#安装方法--installation)
[![Languages](https://img.shields.io/badge/Lang-简体中文%20%7C%20English-4f46e5)](#角色与内容总览--overview)

<p>
  <a href="#安装方法--installation">📥 安装与订阅 / Install</a> ·
  <a href="#核心机制--core-mechanics">📖 核心机制 / Mechanics</a> ·
  <a href="#实机展示--in-game-showcase">✨ 实机展示 / Showcase</a> ·
  <a href="#从源码构建--build-from-source">🛠️ 源码构建 / Build</a> ·
  <a href="#更新记录--changelog">📋 更新记录 / Changelog</a>
</p>

</div>

---

> **白发红瞳的旅途魔法师。** 携着魔导书与戴巫师帽的小白猫使魔，按序铭刻**蔷薇 / 星芒 / 秘流**铭纹，将其编织成受顺序影响的强力法术。  
> **A white-haired, crimson-eyed traveling mage** accompanied by her winged witch-hat cat familiar—inscribing **Rose, Gleam, and Aether** Runes in order to weave sequence-sensitive spells.

> **开源说明 / Source & Assets Note:**  
> 本仓库包含全部 C# 源代码（`MeixuCode/`）、双语本地化（`Meixu/localization/`）、Godot 场景与材质配置（`Meixu/scenes/`、`Meixu/materials/`）、Spine 4.2 骨架数据（`Meixu/spine/`）、完整设计总表（`DESIGN_TABLE.md`）与打包工具（`tools/`）。可直接游玩的一键整合包（含已打包好的 `Meixu.dll`、`Meixu.pck` 与 `mod_manifest.json`）请前往 [**GitHub Releases**](https://github.com/fastbit-ljb/SlayTheSpire2-Meixu/releases/latest) 或 [**Steam 创意工坊 (3859384550)**](https://steamcommunity.com/sharedfiles/filedetails/?id=3859384550) 获取。

---

## 📥 安装方法 / Installation

### 前置要求 / Requirements
- **Slay the Spire 2**: `>= 0.114.0`（已在 `v0.115.0` 实测通过 / tested on `v0.115.0`）
- **STS2-RitsuLib**: `>= 0.6.22`（Steam 创意工坊 ID：`3747602295`）
- **可选软依赖联动 / Optional Synergy**：《海克斯大乱斗 / ARAM: Mayhem》（`HextechRunes`, `3747501308`）——同时安装时自动解锁 **6 枚玫叙专属海克斯符文**，未安装时零依赖零影响。

### 方式一：Steam 创意工坊一键订阅（推荐）
直接订阅 [Steam Workshop #3859384550](https://steamcommunity.com/sharedfiles/filedetails/?id=3859384550) 并同时订阅前置库 `STS2-RitsuLib`（`3747602295`）。

### 方式二：GitHub Release 手动安装
1. 前往 [**Releases**](https://github.com/fastbit-ljb/SlayTheSpire2-Meixu/releases/latest) 下载最新的 `Meixu_v0.8.1_Release.zip`。
2. 确保游戏已安装 **STS2-RitsuLib（>= 0.6.22）**。
3. 解压后将 **`Meixu`** 文件夹放入 `<Slay the Spire 2>/mods/`，结构如下：
   ```text
   <Slay the Spire 2>/
   └── mods/
       └── Meixu/
           ├── Meixu.dll
           ├── Meixu.pck
           └── mod_manifest.json
   ```
4. 启动《杀戮尖塔 2》并在模组列表中启用 **Meixu / 玫叙**。

---

## 📊 角色与内容总览 / Overview

| 项目 / Feature | 详情 / Details |
| :--- | :--- |
| **角色 / Character** | **玫叙 / Meixu** — 初始生命 `80` HP · 初始金币 `99` · 初始能量 `3` · 初始遗物 **使魔五芒袋 / Familiar Satchel** |
| **外观与骨骼切换 / Appearance** | 选人界面左侧正中 **`≡`** 抽屉支持自由切换并持久化：**2 套高清选人立绘**（炼金工坊 / 铁轨花草，均带独立环境特效）与 **2 套战斗形象**（经典 Q 版帧动画 / **原生 Spine 4.2 魔女骨骼动画**），展开抽屉右侧带**可点击交互的实时动态预览框** |
| **原生 Spine 4.2 骨骼 / Spine Rig** | 83 根骨骼、15 组软体权重网格、42 组 Spine 4.2 临界阻尼物理约束、2 组脚底 IK、5 层透明动漫眼、三层夹心握持（魔导书/魔杖）、13 段战斗与互动动作，并配**护边锐化 Lanczos Mipmap + 各向异性过滤** |
| **死亡演出 / Death VFX** | 专属**「化作玫瑰花瓣落地」**消散特效（骨骼 / Q 版通用）：死亡时全身沿绯红金光噪波波纹消散为百余片翻飞玫瑰花瓣与小玫瑰，飘落并永久停留在脚下草地；多人模式复活时平滑逆向聚拢复原 |
| **专属卡池 / Card Pool** | **96 张原创卡面卡牌**（4 基础 · 23 普通 · 30 罕见 · 25 稀有 · 3 衍生 · 2 先古 · 5 多人专属 · 4 事件专属；打击 6→9 / 防御 5→8 保留原版基准，整体强度约原版 1.6×） |
| **能力 / 遗物 / 药水** | **16 种专属能力** · **9 件角色遗物**（含 6 枚可选《海克斯大乱斗》联动符文）· **3 瓶专属药水** |
| **事件 / 先古 / 联机** | **4 个玫叙专属问号房事件**（无缝扩展宽幅立绘）· **9 位原版先古双语对话** · **原版多人表情轮盘内置 4 款玫叙 Q 版表情包**（按住 `V` + 滚轮 / 右键 / `Tab` 原地翻页） |
| **视听表现 / Presentation** | 原创程序化战斗特效（全部 29 张稀有/先古金卡配动漫级大招演出 + 连锁雷电弧）、动态篝火休息骨架、玫瑰五芒星过场转场、6 条定制 BGM/SFX 音轨、完整 **简体中文 & English** 双语 |

---

## 📖 核心机制 / Core Mechanics

1. **魔导书（Grimoire，3 格有序铭纹槽）**
   - 打出铭刻牌按顺序写入 **蔷薇（Rose）/ 星芒（Gleam）/ 秘流（Aether）** 铭纹，每次写入获得 `+1` 秘能。
   - 写满 3 枚时咏唱生成 0 费消耗的**「编织法术（Woven Spell）」**：**第 3 枚铭纹效果翻倍**，相邻铭纹全不相同时触发**「交错韵律」**额外追加伤害与格挡——可搭配**「倒装咏唱」**翻转顺序精细控轴。
   - 战斗中血条右侧挂载紧凑型魔导书角标（零遮挡状态栏），悬停实时显示当前铭纹与下一发编织法术伤害/格挡预览。
2. **秘能（Arcana，基础上限 6，可扩展至 12）**
   - 专属次级战斗资源，用于驱动编织法术、秘能贯射、星光巨炮、绯星陨落、星穹雷殛等核心爆发牌。
3. **连锁雷电 & 多元构筑**
   - 涵盖 **铭纹连击 / 秘能爆发 / 荆棘中毒 / 使魔协奏 / 连锁雷电（Storm Conduit）** 五大流派，起始遗物「使魔五芒袋」内置每回合每打 3 张牌回能过牌连击引擎，流畅支撑高频连打。

---

## ✨ 实机展示 / In-Game Showcase

<table>
<tbody>
<tr>
  <td align="center" width="50%"><img src="./docs/previews/select_spine_preview.jpg" width="440" alt="Character Select & Live Spine Preview" /><br><b>选人外观抽屉 &amp; 实时 Spine 交互预览</b><br><sub>Character Select Drawer &amp; Clickable Spine 4.2 Preview</sub></td>
  <td align="center" width="50%"><img src="./docs/previews/combat_spine_idle.jpg" width="440" alt="Combat Spine Rig" /><br><b>原生 Spine 4.2 战斗骨骼（护边锐化 Mipmap）</b><br><sub>Native Spine 4.2 Combat Rig with Sharpened Lanczos Mipmaps</sub></td>
</tr>
<tr>
  <td align="center" width="50%"><img src="./docs/previews/death_rose_dissolving.jpg" width="440" alt="Rose Petal Dissolution" /><br><b>死亡演出：化作玫瑰花瓣消散中</b><br><sub>Death VFX: Dissolving into Fluttering Rose Petals</sub></td>
  <td align="center" width="50%"><img src="./docs/previews/death_rose_settled.jpg" width="440" alt="Rose Petals Settled" /><br><b>死亡演出：百余片花瓣散落脚下草地</b><br><sub>Death VFX: Rose Petals Settled on the Battlefield Floor</sub></td>
</tr>
<tr>
  <td align="center" width="50%"><img src="./docs/previews/combat_grimoire.gif" width="440" alt="Grimoire Weaving" /><br><b>魔导书铭刻与编织法术连打</b><br><sub>Grimoire Inscribing &amp; Woven Spell Combo</sub></td>
  <td align="center" width="50%"><img src="./docs/previews/vfx_lightning_storm.gif" width="440" alt="Chain Lightning Pack" /><br><b>连锁雷电卡包 &amp; 稀有大招演出</b><br><sub>Chain Lightning Pack &amp; Rare Spectacle VFX</sub></td>
</tr>
<tr>
  <td align="center" width="50%"><img src="./docs/previews/vfx_starlight_cannon.gif" width="440" alt="Starlight Cannon" /><br><b>星光巨炮三色魔炮</b><br><sub>Starlight Cannon Climax VFX</sub></td>
  <td align="center" width="50%"><img src="./docs/previews/emote_wheel.gif" width="440" alt="In-Wheel Chibi Emotes" /><br><b>原版多人表情轮盘内置 4 款玫叙表情包</b><br><sub>In-Wheel Multiplayer Chibi Emote Page</sub></td>
</tr>
</tbody>
</table>

---

## 🛠️ 从源码构建 / Build from Source

本项目使用 **.NET 9 SDK** 与 **Python 3 + Pillow**（打包 `.pck` 时需要），架构遵循 **零 Harmony、零反射、纯官方/RitsuLib API**。

### 1. 编译模组 DLL
通过命令行指定你本机的《杀戮尖塔 2》安装目录（以及 `STS2-RitsuLib` 目录，若已订阅工坊会自动回落到工坊目录 `3747602295`）：

```powershell
dotnet build .\Meixu.csproj -c Release `
  -p:Sts2Dir="C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2"
```

编译产物输出至 `bin/Release/net9.0/Meixu.dll`。

### 2. 打包资源包（PCK）
> 注：为控制 Git 仓库体积，`Meixu/images/`、`Meixu/audio/` 与 `Meixu/spine/meixu_witch.png` 大体积二进制素材随 [GitHub Releases](https://github.com/fastbit-ljb/SlayTheSpire2-Meixu/releases/latest) 中的预构建 `Meixu.pck` 分发。若自行准备完整 `Meixu/` 资源目录，可用内置多核打包脚本生成带护边锐化 Lanczos Mipmap 的 Godot 4.5 PCK v3：

```powershell
python .\tools\pack_meixu_pck.py
```

### 3. 代码结构一览
```text
MeixuCode/
├── Audio/          # 《星辰泪》流式循环 BGM 与程序化合成 SFX（6 轨）
├── Cards/          # 96 张角色/衍生/先古/多人/事件卡牌实现
├── Character/      # MeixuCharacter、外观切换抽屉、原生 Spine 4.2 桥接、Q 版帧动画
├── Events/         # 4 个玫叙专属问号房事件
├── Hextech/        # 《海克斯大乱斗》软依赖桥接与 6 枚专属符文
├── Mechanics/      # 魔导书有序铭纹与秘能次级资源核心引擎
├── Multiplayer/    # 原版 NReactionWheel 双页扩展与联机表情同步
├── Potions/        # 3 瓶角色专属药水
├── Powers/         # 16 种自定义能力
├── Relics/         # 9 件角色遗物
├── Visuals/        # 程序化战斗 VFX、稀有大招导演、死亡玫瑰消散特效、篝火/选人/转场演出
└── SelfTest*.cs    # 自动化回归自测套件
```

---

## 📋 更新记录 / Changelog

### `v0.8.1` (Latest)
- **新增战斗与全局 BGM 独立开关（RitsuLib 模组设置 + 选人抽屉快捷入口）**：在主菜单或战斗暂停菜单进入「模组设置 → 玫叙 / Meixu」可随时实时开关 **战斗时播放玫叙专属音乐**、**Boss 战使用原版或模组音乐**、**非战斗房间播放玫叙音乐**、**选人界面预览玫叙音乐**，持久化保存且不覆盖原版 Boss 或其他模组 BGM；选人左侧 `≡` 抽屉同步提供战斗音乐快捷开关。

### `v0.8.0`
- **选人「≡」抽屉新增「战斗形象」切换与实时交互预览**：支持在「Q 版帧动画（1/2）」与「魔女骨骼动画（2/2）」之间自由切换并持久化，展开抽屉右侧同步展示可点击轮播动作的实时预览卡片。
- **原生 Spine 4.2 魔女骨骼战斗动画（83 骨 / 42 物理 / 13 动作）**：完整接入原版状态机及大招升空、护盾、使魔指令、胜利专属动作；通过护边锐化 Lanczos Mipmap + `LinearWithMipmapsAnisotropic` 消除缩小锯齿，并校准战斗缩放至 `0.62×`。
- **死亡「化作玫瑰花瓣落地」消散特效**：死亡时全身沿绯红金光波纹分解为 96 片单瓣玫瑰花瓣 + 6 朵小玫瑰 + 24 颗金红微尘，飘落并永久停留在脚下草地（不遮挡血条）；多人复活平滑逆向复原。

### `v0.7.0`
- 新增《海克斯大乱斗（ARAM: Mayhem / HextechRunes）》软依赖适配与 6 枚玫叙专属海克斯符文。
- 新增 4 个玫叙专属问号房事件（无缝外扩宽幅立绘）、4 张事件牌与「心动拥怀」能力。
- 原版多人表情轮盘内置双页翻页切换，加入 4 款玫叙 Q 版表情包并原生联机同步。
- 修复顶栏左上角角色图标白边，同步优化工坊封面与 12 条实机 GIF 预览。

### `v0.6.0` & 早期版本
- 扩充至全量 92 张卡牌、15 种能力、9 件遗物、3 瓶药水与 9 位先古双语对话；加入连锁雷电卡包、全部 29 张金卡动漫大招演出、动态篝火坐姿骨架、选人界面专属环境特效与《星辰泪》BGM。

---

## ⚖️ 声明 / Notice

*Slay the Spire 2* and its original IP belong to **Mega Crit**. This is an unofficial, non-commercial fan mod created in accordance with the [Mega Crit Fan Content Policy](https://megacrit.com/content-policy/).
