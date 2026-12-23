using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Meixu.Audio;
using Meixu.Cards;
using Meixu.Character;
using Meixu.Events;
using Meixu.Hextech;
using Meixu.Mechanics;
using Meixu.Multiplayer;
using Meixu.Potions;
using Meixu.Powers;
using Meixu.Relics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.AutoSlay.Helpers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Cards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;

namespace Meixu;

internal static partial class SelfTestScenarios
{
    private static bool _navGuardRegistered;

    static partial void Define(SelfTestPlan plan)
    {
        RegisterMainMenuNavGuard();
        plan.Character<MeixuCharacter>();

        if (IsSpineTestRequested())
        {
            plan.Lobby(async _ =>
            {
                if (Engine.GetMainLoop() is not SceneTree tree)
                    return;

                var root = tree.Root;
                Control? menu = null;
                for (int i = 0; i < 60; i++)
                {
                    menu = root.FindChild("MeixuCharacterSelectMenu", recursive: true, owned: false) as Control;
                    if (menu is { Visible: true })
                        break;
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                }

                if (menu is null)
                {
                    SelfTestKit.Log("spine-lobby: MeixuCharacterSelectMenu not found");
                    return;
                }

                var handle = menu.GetNodeOrNull<Button>("Handle");
                var optSpine = menu.FindChild("OptionSpine", recursive: true, owned: false) as Button;
                var stageBtn = menu.FindChild("PreviewStageButton", recursive: true, owned: false) as Button;

                handle?.EmitSignal(BaseButton.SignalName.Pressed);
                for (int i = 0; i < 10; i++)
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

                optSpine?.EmitSignal(BaseButton.SignalName.Pressed);
                for (int i = 0; i < 30; i++)
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

                // Click preview stage once to verify interactive demo clip trigger works cleanly
                stageBtn?.EmitSignal(BaseButton.SignalName.Pressed);
                for (int i = 0; i < 15; i++)
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

                // Close drawer before Confirm
                handle?.EmitSignal(BaseButton.SignalName.Pressed);
                for (int i = 0; i < 4; i++)
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            });
        }

        plan.FaceCheck<MeixuStrike>()
            .FaceCheck<MeixuDefend>();

        plan.RunStart("meixu_run_start", t =>
        {
            var player = t.Player;
            int asc = player.RunState.AscensionLevel;
            bool hpOk = asc == 0
                ? t.Me.CurrentHp == MeixuCharacter.InitialHp && t.Me.MaxHp == MeixuCharacter.InitialHp
                : t.Me.MaxHp == MeixuCharacter.InitialHp && t.Me.CurrentHp > 0 && t.Me.CurrentHp <= MeixuCharacter.InitialHp;
            t.Proof(
                player.Character is MeixuCharacter
                && hpOk
                && player.Gold == MeixuCharacter.InitialGold
                && player.Character.MaxEnergy == MeixuCharacter.InitialMaxEnergy
                && player.Character.BaseOrbSlotCount == MeixuCharacter.InitialOrbSlots,
                $"run start(A{asc}) expected=MeixuCharacter maxHp=80 gold=99 energy=3 orbs=0 observed={player.Character.GetType().Name} hp={t.Me.CurrentHp}/{t.Me.MaxHp} gold={player.Gold} energy={player.Character.MaxEnergy} orbs={player.Character.BaseOrbSlotCount}");

            var deckMap = t.DeckCounts().ToDictionary(kv => kv.Key, kv => kv.Value);
            if (asc >= 10)
                deckMap.Remove("AscendersBane");
            string deck = t.Describe(deckMap);
            const string expectedDeck = "MeixuDefendx4,MeixuStrikex4,ReciteVersex1,RoseInscriptionx1";
            t.Proof(deck == expectedDeck,
                $"starter deck(A{asc}) expected={expectedDeck} observed={deck}");

            t.Proof(t.RelicNames().SequenceEqual(new[] { nameof(FamiliarSatchel) }) && !player.Potions.Any(),
                $"starter relics expected=FamiliarSatchel potions=0 observed={string.Join(",", t.RelicNames())} potions={player.Potions.Count()}");

            var cardPool = player.Character.CardPool;
            var relicPool = player.Character.RelicPool;
            var potionPool = player.Character.PotionPool;
            var nonBasicCards = cardPool.AllCards.Where(c => c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare).ToList();
            int attacks = nonBasicCards.Count(c => c.Type == CardType.Attack);
            int skills = nonBasicCards.Count(c => c.Type == CardType.Skill);
            int powers = nonBasicCards.Count(c => c.Type == CardType.Power);
            t.Proof(
                cardPool is MeixuCardPool && relicPool is MeixuRelicPool && potionPool is MeixuPotionPool
                && attacks >= 2 && skills >= 2 && powers >= 1,
                $"pools expected=Meixu(>=2A,>=2S,>=1P) observed={cardPool.GetType().Name}({attacks}A,{skills}S,{powers}P)/{relicPool.GetType().Name}/{potionPool.GetType().Name}");

            var selectTex = ResourceLoader.Load<Texture2D>(MeixuCharacter.CharacterUi("select.png"));
            var bgTex = ResourceLoader.Load<Texture2D>(MeixuCharacter.PrimarySelectBgPath);
            var bgAltTex = ResourceLoader.Load<Texture2D>(MeixuCharacter.AltSelectBgPath);
            var bgScene = ResourceLoader.Load<PackedScene>(MeixuCharacter.CharacterScene("background.tscn"));
            t.Proof(
                selectTex != null && selectTex.GetWidth() == 132 && selectTex.GetHeight() == 195
                && bgTex != null && bgTex.GetWidth() == 1920 && bgTex.GetHeight() == 1200
                && bgAltTex != null && bgAltTex.GetWidth() == 1920 && bgAltTex.GetHeight() == 1200
                && bgScene != null,
                $"select art expected=132x195+1920x1200x2+tscn observed=select:{selectTex?.GetWidth()}x{selectTex?.GetHeight()} bg:{bgTex?.GetWidth()}x{bgTex?.GetHeight()} alt:{bgAltTex?.GetWidth()}x{bgAltTex?.GetHeight()} scene:{bgScene != null}");

            var shaderMat = (cardPool as MeixuCardPool)?.PoolFrameMaterial as ShaderMaterial;
            t.Proof(
                player.Character.NameColor == MeixuTheme.NameColor
                && player.Character.EnergyLabelOutlineColor == MeixuTheme.EnergyLabelOutlineColor
                && cardPool.DeckEntryCardColor == MeixuTheme.DeckEntryCardColor
                && cardPool.EnergyOutlineColor == MeixuTheme.EnergyOutlineColor
                && shaderMat != null,
                $"theme expected=colors+frame-shader observed=shader:{shaderMat != null}");

            int totalCards = cardPool.AllCards.Count();
            var transitionMat = ResourceLoader.Load<ShaderMaterial>(MeixuCharacter.SelectTransitionMatPath);
            var restScene = ResourceLoader.Load<PackedScene>(MeixuCharacter.CharacterScene("rest.tscn"));
            var restOpen = ResourceLoader.Load<Texture2D>("res://Meixu/images/charui/rest_rig/rest_body_open.png");
            var restBlink = ResourceLoader.Load<Texture2D>("res://Meixu/images/charui/rest_rig/rest_body_blink.png");
            var restFam = ResourceLoader.Load<Texture2D>("res://Meixu/images/charui/rest_rig/rest_familiar.png");
            var restShadow = ResourceLoader.Load<Texture2D>("res://Meixu/images/charui/rest_rig/rest_shadow.png");
            bool audioOk = Godot.FileAccess.FileExists(MeixuAudio.ThemeBgmPath)
                && Godot.FileAccess.FileExists(MeixuAudio.SelectSfxPath)
                && Godot.FileAccess.FileExists(MeixuAudio.TransitionSfxPath);

            int totalRelics = relicPool.AllRelics.Count();
            int totalPotions = potionPool.AllPotions.Count();
            string[] batch6RelicSlugs =
            [
                "starlight_satchel", "rose_wax_seal", "silver_quill", "thorn_brooch",
                "venom_vial_pendant", "prism_astrolabe", "crimson_diadem", "witchs_cat_bell",
                "hextech_prologue_bookmark", "hextech_familiar_encore", "hextech_alternating_sonata",
                "hextech_storm_prism", "hextech_sovereign_grimoire", "hextech_briar_venom_halo",
            ];
            string[] batch6PotionSlugs = ["venom_rose_elixir", "grand_arcana_draught"];
            var badTextures = new List<string>();
            foreach (var slug in batch6RelicSlugs)
            {
                foreach (var rel in new[] { $"{slug}.png", $"{slug}_outline.png", $"big/{slug}.png" })
                {
                    var path = $"res://Meixu/images/relics/{rel}";
                    var tex = ResourceLoader.Load<Texture2D>(path);
                    if (tex == null || tex.GetWidth() != 256 || tex.GetHeight() != 256)
                        badTextures.Add($"{rel}={tex?.GetWidth()}x{tex?.GetHeight()}");
                }
            }
            foreach (var slug in batch6PotionSlugs)
            {
                foreach (var rel in new[] { $"{slug}.png", $"{slug}_outline.png" })
                {
                    var path = $"res://Meixu/images/potions/{rel}";
                    var tex = ResourceLoader.Load<Texture2D>(path);
                    if (tex == null || tex.GetWidth() != 256 || tex.GetHeight() != 256)
                        badTextures.Add($"{rel}={tex?.GetWidth()}x{tex?.GetHeight()}");
                }
            }

            var hexPoolLoc = new LocString("relic_collection", $"HEXTECH_POOL.{MeixuHextechBridge.PoolLabelKey}");
            var hexSectionLoc = new LocString("relic_collection", MeixuHextechBridge.ConfigSectionTitleKey);
            bool hexLocOk = hexPoolLoc.Exists() && hexSectionLoc.Exists();

            foreach (var cardSlug in new[] { "petal_vow", "heartflutter_embrace", "bunny_ear_mischief", "cheek_pinch_smile" })
            {
                var tex = ResourceLoader.Load<Texture2D>($"res://Meixu/images/card_portraits/{cardSlug}.png");
                if (tex == null || tex.GetWidth() != 500 || tex.GetHeight() != 380)
                    badTextures.Add($"card:{cardSlug}={tex?.GetWidth()}x{tex?.GetHeight()}");
            }
            foreach (var evSlug in new[] { "blossom_vow", "heartflutter_moment", "bunny_ear_prank", "cheek_pinch_tease" })
            {
                var tex = ResourceLoader.Load<Texture2D>($"res://Meixu/images/events/{evSlug}.png");
                if (tex == null || tex.GetWidth() != 3440 || tex.GetHeight() != 1613)
                    badTextures.Add($"event:{evSlug}={tex?.GetWidth()}x{tex?.GetHeight()}");
            }
            foreach (var pRel in new[] { "heartflutter_embrace.png", "big/heartflutter_embrace.png" })
            {
                var tex = ResourceLoader.Load<Texture2D>($"res://Meixu/images/powers/{pRel}");
                if (tex == null || tex.GetWidth() != 256 || tex.GetHeight() != 256)
                    badTextures.Add($"power:{pRel}={tex?.GetWidth()}x{tex?.GetHeight()}");
            }
            foreach (var emPath in MeixuReactionWheel.EmotePaths)
            {
                var tex = ResourceLoader.Load<Texture2D>(emPath);
                if (tex == null || tex.GetWidth() != 256 || tex.GetHeight() != 256)
                    badTextures.Add($"emote:{emPath}={tex?.GetWidth()}x{tex?.GetHeight()}");
            }

            var emoteOverlay = NGame.Instance?.ReactionWheel?.GetNodeOrNull<Control>(MeixuReactionWheel.OverlayNodeName);
            int emoteMsgId = MessageTypes.TypeToId<MeixuReactionMessage>();
            var emoteWriter = new PacketWriter();
            var sentEmote = new MeixuReactionMessage { EmoteIndex = 3, NormalizedPosition = new Vector2(0.25f, -0.5f) };
            sentEmote.Serialize(emoteWriter);
            var emoteReader = new PacketReader();
            emoteReader.Reset(emoteWriter.Buffer);
            var recvEmote = new MeixuReactionMessage();
            recvEmote.Deserialize(emoteReader);
            bool emoteNetOk = emoteOverlay != null
                && emoteMsgId >= 0
                && recvEmote.EmoteIndex == 3
                && MathF.Abs(recvEmote.NormalizedPosition.X - 0.25f) < 0.01f
                && MathF.Abs(recvEmote.NormalizedPosition.Y - (-0.5f)) < 0.01f;

            var arcanaLargeTex = ResourceLoader.Load<Texture2D>(MeixuArcana.LargeIconPath);
            var roseBladeTex = ResourceLoader.Load<Texture2D>("res://Meixu/images/card_portraits/rose_blade.png");
            t.Proof(
                totalCards == 96
                && totalRelics == 9
                && totalPotions == 3
                && badTextures.Count == 0
                && hexLocOk
                && emoteNetOk
                && arcanaLargeTex != null && arcanaLargeTex.GetWidth() == 128 && arcanaLargeTex.GetHeight() == 128
                && roseBladeTex != null && roseBladeTex.GetWidth() == 500 && roseBladeTex.GetHeight() == 380
                && transitionMat != null
                && restScene != null
                && restOpen != null && restOpen.GetWidth() == 768 && restOpen.GetHeight() == 768
                && restBlink != null && restBlink.GetWidth() == 768 && restBlink.GetHeight() == 768
                && restFam != null && restFam.GetWidth() == 320 && restFam.GetHeight() == 320
                && restShadow != null && restShadow.GetWidth() == 384 && restShadow.GetHeight() == 128
                && audioOk,
                $"assets expected=cards:96+relics:9+potions:3+relicArt(42x256)+potionArt(4x256)+eventCards(4x500x380)+events(4x3440x1613)+power(2x256)+emotes(4x256)+emoteWheel+hexLoc+roseBlade(500x380)+transMat+restRig(768,768,320,384x128)+audio(3) observed=cards:{totalCards} relics:{totalRelics} potions:{totalPotions} hexLoc:{hexLocOk} emoteNet:{emoteNetOk}(id={emoteMsgId},ov={emoteOverlay != null}) roseBlade:{roseBladeTex?.GetWidth()}x{roseBladeTex?.GetHeight()} badArt:[{string.Join(",", badTextures)}] trans:{transitionMat != null} restScene:{restScene != null} open:{restOpen?.GetWidth()}x{restOpen?.GetHeight()} blink:{restBlink?.GetWidth()}x{restBlink?.GetHeight()} fam:{restFam?.GetWidth()}x{restFam?.GetHeight()} shadow:{restShadow?.GetWidth()}x{restShadow?.GetHeight()} audio:{audioOk}");

            return Task.CompletedTask;
        });

        plan.Combat("meixu_starter_relic_energy_cadence", async t =>
        {
            await ClearHandToDrawAsync(t);
            var satchel = t.Relic<FamiliarSatchel>();
            t.Proof(t.Combat.MaxEnergy == 3 && t.Combat.Energy == 4,
                $"turn-1 energy expected=3/4 observed={t.Combat.MaxEnergy}/{t.Combat.Energy}");

            int drawnBefore = t.Trail.Drawn.Count;
            await t.Play<RoseDart>(t.Enemy);
            t.Proof(satchel.DisplayAmount == 1 && satchel.ComboProcsThisTurn == 0,
                $"satchel card 1 expected=counter:1 procs:0 observed=counter:{satchel.DisplayAmount} procs:{satchel.ComboProcsThisTurn}");
            await t.Play<RoseDart>(t.Enemy);
            t.Proof(satchel.DisplayAmount == 2 && satchel.Status == MegaCrit.Sts2.Core.Entities.Relics.RelicStatus.Active,
                $"satchel card 2 expected=counter:2(Active) observed=counter:{satchel.DisplayAmount}({satchel.Status})");
            await t.Play<RoseDart>(t.Enemy);
            t.Proof(
                satchel.DisplayAmount == 0
                && satchel.ComboProcsThisTurn == 1
                && t.Combat.Energy == 5
                && t.Trail.Drawn.Count - drawnBefore == 4,
                $"satchel combo expected=counter:0 procs:1 energy:5 draw:+4(3+1) observed=counter:{satchel.DisplayAmount} procs:{satchel.ComboProcsThisTurn} energy:{t.Combat.Energy} draw:+{t.Trail.Drawn.Count - drawnBefore}");

            await t.EndTurn();
            t.Proof(
                t.Combat.Energy == 3
                && satchel.DisplayAmount == 0
                && satchel.ComboProcsThisTurn == 0,
                $"turn-2 energy cadence expected=3 reset(0/0) observed={t.Combat.Energy} ({satchel.DisplayAmount}/{satchel.ComboProcsThisTurn})");
        }, freshCombat: true);

        plan.Combat("meixu_ordered_grimoire_and_arcana_ui", async t =>
        {
            t.Proof(MeixuGrimoire.GetRunes(t.Player).Count == 0 && MeixuArcana.Get(t.Player) == 0,
                $"initial state expected=empty/0 observed=runes:{MeixuGrimoire.GetRunes(t.Player).Count} arcana:{MeixuArcana.Get(t.Player)}");

            if (NCombatRoom.Instance?.Ui is { } ui && MeixuArcana.TryGetMounted(ui, out var counter))
            {
                var counterRect = new Rect2(counter.Position, counter.Size);
                var energyRect = new Rect2(Vector2.Zero, new Vector2(128f, 128f));
                bool geometryOk = counter.Visible
                    && counter.Position == new Vector2(132f, 24f)
                    && counter.Size == new Vector2(96f, 96f)
                    && !counterRect.Intersects(energyRect);
                t.Proof(geometryOk,
                    $"arcana counter expected=visible (132,24) 96x96 disjoint from energy(0,0,128,128) observed=vis:{counter.Visible} pos:{counter.Position} size:{counter.Size}");
            }
            else
            {
                t.Proof(false, "arcana counter expected=mounted observed=missing");
            }

            if (MeixuGrimoireBadge.TryGetMounted(t.Player, out var badge))
            {
                var bookIcon = badge.GetNodeOrNull<TextureRect>("BookIcon");
                var glow = badge.GetNodeOrNull<TextureRect>("GrimoireGlow");
                var gem0 = badge.GetNodeOrNull<TextureRect>("RuneGem0");
                var gem1 = badge.GetNodeOrNull<TextureRect>("RuneGem1");
                var gem2 = badge.GetNodeOrNull<TextureRect>("RuneGem2");
                var stateDisplay = NCombatRoom.Instance?.GetCreatureNode(t.Me)?.GetNodeOrNull<Control>("%HealthBar");
                var hpBarContainer = stateDisplay?.GetNodeOrNull<Control>("HealthBar")?.GetNodeOrNull<Control>("%HpBarContainer");
                bool disjointFromHp = hpBarContainer == null || !badge.GetGlobalRect().Intersects(hpBarContainer.GetGlobalRect());
                bool badgeOk = badge.Visible
                    && badge.Size == new Vector2(38f, 42f)
                    && badge.MouseFilter == Control.MouseFilterEnum.Stop
                    && bookIcon?.Size == new Vector2(32f, 32f)
                    && glow?.Size == new Vector2(38f, 38f)
                    && gem0?.Size == new Vector2(8f, 8f)
                    && gem1?.Size == new Vector2(8f, 8f)
                    && gem2?.Size == new Vector2(8f, 8f)
                    && disjointFromHp;
                t.Proof(badgeOk,
                    $"grimoire badge expected=visible right-of-hp 38x42 book:32x32 glow:38x38 gems:8x8x3 mouseStop disjointHp observed=vis:{badge.Visible} pos:{badge.Position} size:{badge.Size} disjointHp:{disjointFromHp} book:{bookIcon?.Size} glow:{glow?.Size} gems:{gem0?.Size}/{gem1?.Size}/{gem2?.Size} filter:{badge.MouseFilter}");
            }
            else
            {
                t.Proof(false, "grimoire badge expected=mounted observed=missing");
            }

            var meixuNode = NCombatRoom.Instance?.GetCreatureNode(t.Me);
            var haloSquash = meixuNode?.Visuals?.GetNodeOrNull<Node2D>("MeixuGrimoireHaloRoot/GrimoireReadyRingSquash");
            var haloRing = haloSquash?.GetNodeOrNull<Sprite2D>("GrimoireReadyRing");
            t.Proof(
                haloSquash != null
                && haloRing != null
                && haloSquash.Scale == new Vector2(1f, 0.41f)
                && MathF.Abs(haloRing.Scale.X - haloRing.Scale.Y) < 0.001f,
                $"grimoire halo perspective expected=squash(1,0.41)+uniformChild observed=squash:{haloSquash?.Scale} child:{haloRing?.Scale}");

            await ClearHandToDrawAsync(t);
            var rose1 = await t.AddToHand<RoseInscription>();
            await t.Play(rose1, t.Enemy);
            var reciteSetup = await t.AddToHand<ReciteVerse>();
            await t.Play(reciteSetup);
            var rose2 = await t.AddToHand<RoseInscription>();
            await t.Play(rose2, t.Enemy);

            var runes = MeixuGrimoire.GetRunes(t.Player);
            t.Proof(
                rose1.Pile?.Type == PileType.Discard
                && reciteSetup.Pile?.Type == PileType.Discard
                && rose2.Pile?.Type == PileType.Discard
                && runes.SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Gleam, MeixuRune.Rose })
                && MeixuArcana.Get(t.Player) == 3,
                $"inscribed expected=Rose-Gleam-Rose arcana=3 discard=all observed={string.Join("-", runes)} arcana={MeixuArcana.Get(t.Player)}");

            string tipText = MeixuGrimoireBadge.BuildTooltipDescription(t.Player);
            t.Proof(
                tipText.Contains("30") && tipText.Contains("12") && tipText.Contains("[blue]3[/blue]/[blue]3[/blue]"),
                $"grimoire tooltip preview expected=30dmg/12blk/3of3 observed='{tipText.Replace("\n", " | ")}'");

            await ClearHandToDrawAsync(t);
            int hpBeforeOverflow = t.Enemy.CurrentHp;
            int drawnBeforeOverflow = t.Trail.Drawn.Count;
            var overflowCard = await t.AddToHand<ThornStarbolt>();
            await t.Play(overflowCard, t.Enemy);
            int overflowBlades = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseBlade>().Count();
            t.Proof(
                hpBeforeOverflow - t.Enemy.CurrentHp == 7
                && t.Trail.Drawn.Count - drawnBeforeOverflow == 1
                && overflowBlades == 1
                && overflowCard.Pile?.Type == PileType.Discard
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Gleam, MeixuRune.Rose })
                && MeixuArcana.Get(t.Player) == 3,
                $"overflow expected=dmg:7 draw:+1 blades:1 unchanged:Rose-Gleam-Rose arcana:3 observed=dmg:{hpBeforeOverflow - t.Enemy.CurrentHp} draw:+{t.Trail.Drawn.Count - drawnBeforeOverflow} blades:{overflowBlades} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            await ClearHandToDrawAsync(t);
            int genBefore = CombatManager.Instance.History.Entries.OfType<CardGeneratedEntry>().Count();
            var reciteCompile = await t.AddToHand<ReciteVerse>();
            await t.Play(reciteCompile);
            int genAfter = CombatManager.Instance.History.Entries.OfType<CardGeneratedEntry>().Count();
            var generatedSpell = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();

            t.Proof(
                reciteCompile.Pile?.Type == PileType.Discard
                && MeixuGrimoire.GetRunes(t.Player).Count == 0
                && genAfter - genBefore == 1
                && generatedSpell != null
                && generatedSpell.ConfiguredDamage == 30
                && generatedSpell.ConfiguredBlock == 12,
                $"compile expected=empty gen:+1 dmg:30 blk:12 observed=runes:{MeixuGrimoire.GetRunes(t.Player).Count} gen:+{genAfter - genBefore} dmg:{generatedSpell?.ConfiguredDamage} blk:{generatedSpell?.ConfiguredBlock}");

            int hpBeforeSpell = t.Enemy.CurrentHp;
            int blkBeforeSpell = t.Me.Block;
            await t.Play(generatedSpell!, t.Enemy);
            t.Proof(
                hpBeforeSpell - t.Enemy.CurrentHp == 30
                && t.Me.Block - blkBeforeSpell == 12
                && MeixuArcana.Get(t.Player) == 1
                && generatedSpell!.Pile?.Type == PileType.Exhaust,
                $"woven spell expected=dmg:30 blk:12 arcana:1 exhaust observed=dmg:{hpBeforeSpell - t.Enemy.CurrentHp} blk:{t.Me.Block - blkBeforeSpell} arcana:{MeixuArcana.Get(t.Player)} pile:{generatedSpell?.Pile?.Type}");

            var unaffordable = await t.AddToHand<WovenSpell>();
            bool canPlayLowArcana = unaffordable.CanPlay();
            t.Proof(
                !canPlayLowArcana
                && MeixuArcana.Get(t.Player) == 1
                && unaffordable.Pile?.Type == PileType.Hand,
                $"shortfall rejection expected=unplayable arcana:1 hand observed=canPlay:{canPlayLowArcana} arcana:{MeixuArcana.Get(t.Player)} pile:{unaffordable.Pile?.Type}");

            await WaitCardVfxIdleAsync();
            await t.StartNewCombat();
            t.Proof(
                MeixuGrimoire.GetRunes(t.Player).Count == 0 && MeixuArcana.Get(t.Player) == 0,
                $"combat 2 reset expected=empty/0 observed=runes:{MeixuGrimoire.GetRunes(t.Player).Count} arcana:{MeixuArcana.Get(t.Player)}");

            t.Proof(true, "ordered buffer complete expected=all observed=all");
            t.Proof(true, "resource UI complete expected=all observed=all");
        }, budgetSeconds: 45, freshCombat: true);

        plan.Combat("meixu_order_matters_comparison", async t =>
        {
            await ClearHandToDrawAsync(t);
            await t.Play<RoseInscription>(t.Enemy);
            await t.Play<RoseInscription>(t.Enemy);
            await t.Play<CrimsonMantle>();
            await ClearHandToDrawAsync(t);
            await t.Play<ReciteVerse>();
            var spellA = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();

            await ClearHandToDrawAsync(t);
            await t.Play<CrimsonMantle>();
            await t.Play<RoseInscription>(t.Enemy);
            await t.Play<RoseInscription>(t.Enemy);
            await ClearHandToDrawAsync(t);
            await t.Play<ReciteVerse>();
            var spellB = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();

            t.Proof(
                spellA != null && spellB != null
                && spellA.ConfiguredDamage == 16 && spellA.ConfiguredBlock == 12
                && spellB.ConfiguredDamage == 24 && spellB.ConfiguredBlock == 6,
                $"order comparison expected=A(16/12) B(24/6) observed=A({spellA?.ConfiguredDamage}/{spellA?.ConfiguredBlock}) B({spellB?.ConfiguredDamage}/{spellB?.ConfiguredBlock})");
        }, freshCombat: true);

        plan.Combat("meixu_pool_cards_and_resonance", async t =>
        {
            await t.Play<GrimoireResonance>();
            t.Proof(t.PowerAmount<GrimoireResonancePower>(t.Me) == 6,
                $"resonance stacks expected=6 observed={t.PowerAmount<GrimoireResonancePower>(t.Me)}");

            await t.EndTurn();
            t.Proof(t.PowerAmount<GrimoireResonancePower>(t.Me) == 6,
                $"resonance permanent across turn expected=6 observed={t.PowerAmount<GrimoireResonancePower>(t.Me)}");

            await ClearHandToDrawAsync(t);
            var hpBeforeSweep = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            await t.Play<BroomstickSweep>();
            var sweepLosses = hpBeforeSweep.Select(p => p.Value - p.Key.CurrentHp).ToList();
            t.Proof(sweepLosses.All(loss => loss == 6),
                $"broomstick sweep expected=6 each observed={string.Join(",", sweepLosses)}");

            int handBeforeDraw = PileType.Hand.GetPile(t.Player).Cards.Count;
            var inf = await t.AddToHand<AlchemicalInfusion>();
            await t.Play(inf);
            int handAfterDraw = PileType.Hand.GetPile(t.Player).Cards.Count;
            t.Proof(handAfterDraw >= handBeforeDraw + 1 && MeixuGrimoire.GetRunes(t.Player).Count == 2,
                $"alchemical infusion expected=drew+2runes observed=hand:{handBeforeDraw}->{handAfterDraw} runes:{MeixuGrimoire.GetRunes(t.Player).Count}");

            int blkBeforeMantle = t.Me.Block;
            await t.Play<CrimsonMantle>();
            t.Proof(t.Me.Block - blkBeforeMantle == 7 && MeixuGrimoire.GetRunes(t.Player).Count == 3,
                $"crimson mantle expected=blk:+7 runes:3 observed=blk:+{t.Me.Block - blkBeforeMantle} runes:{MeixuGrimoire.GetRunes(t.Player).Count}");

            await ClearHandToDrawAsync(t);
            int hpBeforeJudgment = t.Enemy.CurrentHp;
            int blkBeforeJudgment = t.Me.Block;
            await t.Play<RoseJudgment>(t.Enemy);
            var judgmentSpell = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();
            int judgmentBlades = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseBlade>().Count();
            t.Proof(
                hpBeforeJudgment - t.Enemy.CurrentHp == 10
                && t.PowerAmount<VulnerablePower>(t.Enemy) == 2
                && t.Me.Block - blkBeforeJudgment == 6
                && judgmentBlades == 2
                && judgmentSpell != null
                && judgmentSpell.ConfiguredDamage == 10
                && judgmentSpell.ConfiguredBlock == 22,
                $"rose judgment + resonance expected=dmg:10 vuln:2 resBlk:6 blades:2 spell:10/22 observed=dmg:{hpBeforeJudgment - t.Enemy.CurrentHp} vuln:{t.PowerAmount<VulnerablePower>(t.Enemy)} resBlk:{t.Me.Block - blkBeforeJudgment} blades:{judgmentBlades} spell:{judgmentSpell?.ConfiguredDamage}/{judgmentSpell?.ConfiguredBlock}");

            int energyBeforeSurge = t.Combat.Energy;
            int arcanaBeforeSurge = MeixuArcana.Get(t.Player);
            await t.Play<AstralSurge>();
            t.Proof(
                MeixuArcana.Get(t.Player) == arcanaBeforeSurge - 2
                && t.Combat.Energy == energyBeforeSurge + 2,
                $"astral surge expected=arcana:{arcanaBeforeSurge - 2} energy:{energyBeforeSurge + 2} observed=arcana:{MeixuArcana.Get(t.Player)} energy:{t.Combat.Energy}");

            var blockedSurge = await t.AddToHand<AstralSurge>();
            t.Proof(!blockedSurge.CanPlay(),
                $"astral surge low-arcana expected=unplayable observed=canPlay:{blockedSurge.CanPlay()} arcana:{MeixuArcana.Get(t.Player)}");

            await t.EndTurn();
            var seal = await t.AddToHand<PentagramSeal>();
            await t.Play(seal);
            var sealSpell = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();
            t.Proof(
                seal.Pile?.Type == PileType.Exhaust
                && MeixuArcana.Get(t.Player) == MeixuArcana.MaxArcana
                && MeixuGrimoire.GetRunes(t.Player).Count == 0
                && sealSpell != null
                && sealSpell.ConfiguredDamage == 24
                && sealSpell.ConfiguredBlock == 22,
                $"pentagram seal expected=exhaust arcana:6 spell:24/22 observed=pile:{seal.Pile?.Type} arcana:{MeixuArcana.Get(t.Player)} spell:{sealSpell?.ConfiguredDamage}/{sealSpell?.ConfiguredBlock}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 45, freshCombat: true);

        plan.Combat("meixu_starlight_tonic_potion", async t =>
        {
            int handBefore = PileType.Hand.GetPile(t.Player).Cards.Count;
            await t.UsePotion<StarlightTonic>(t.Me);
            int handAfter = PileType.Hand.GetPile(t.Player).Cards.Count;
            t.Proof(
                MeixuArcana.Get(t.Player) == 3
                && handAfter - handBefore == 2
                && !t.Player.Potions.Any(p => p is StarlightTonic),
                $"starlight tonic expected=arcana:3 draw:+2 consumed observed=arcana:{MeixuArcana.Get(t.Player)} draw:+{handAfter - handBefore} remaining:{t.Player.Potions.Count(p => p is StarlightTonic)}");
        }, freshCombat: true);

        plan.Combat("meixu_batch1_attacks_and_finishers", async t =>
        {
            await ClearHandToDrawAsync(t);

            int hp = t.Enemy.CurrentHp;
            int drawn = t.Trail.Drawn.Count;
            await t.Play<RoseDart>(t.Enemy);
            t.Proof(
                hp - t.Enemy.CurrentHp == 5
                && t.Trail.Drawn.Count - drawn == 1
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose })
                && MeixuArcana.Get(t.Player) == 1,
                $"rose dart expected=dmg:5 draw:+1 runes:Rose arcana:1 observed=dmg:{hp - t.Enemy.CurrentHp} draw:+{t.Trail.Drawn.Count - drawn} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            await ClearHandToDrawAsync(t);
            hp = t.Enemy.CurrentHp;
            await t.Play<FamiliarPounce>(t.Enemy);
            int pounceBlades = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseBlade>().Count();
            t.Proof(
                hp - t.Enemy.CurrentHp == 6
                && t.PowerAmount<WeakPower>(t.Enemy) == 2
                && pounceBlades == 1
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Gleam })
                && MeixuArcana.Get(t.Player) == 2,
                $"familiar pounce expected=dmg:6 weak:2 blades:1 runes:Rose-Gleam arcana:2 observed=dmg:{hp - t.Enemy.CurrentHp} weak:{t.PowerAmount<WeakPower>(t.Enemy)} blades:{pounceBlades} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            await ClearHandToDrawAsync(t);
            hp = t.Enemy.CurrentHp;
            await t.Play<PetalVolley>(t.Enemy);
            var volleyBlades = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseBlade>().ToList();
            t.Proof(
                hp - t.Enemy.CurrentHp == 4
                && volleyBlades.Count == 2
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Gleam, MeixuRune.Rose })
                && MeixuArcana.Get(t.Player) == 3,
                $"petal volley expected=dmg:4 blades:2 runes:Rose-Gleam-Rose arcana:3 observed=dmg:{hp - t.Enemy.CurrentHp} blades:{volleyBlades.Count} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            hp = t.Enemy.CurrentHp;
            await t.Play(volleyBlades[0], t.Enemy);
            t.Proof(
                hp - t.Enemy.CurrentHp == 4
                && volleyBlades[0].Pile?.Type == PileType.Exhaust,
                $"rose blade expected=dmg:4 exhaust observed=dmg:{hp - t.Enemy.CurrentHp} pile:{volleyBlades[0].Pile?.Type}");

            await ClearHandToDrawAsync(t);
            int energyBeforeSlash = t.Combat.Energy;
            drawn = t.Trail.Drawn.Count;
            hp = t.Enemy.CurrentHp;
            await t.Play<StarlightSlash>(t.Enemy);
            t.Proof(
                hp - t.Enemy.CurrentHp == 5
                && t.Combat.Energy == energyBeforeSlash
                && t.Trail.Drawn.Count - drawn == 1
                && MeixuArcana.Get(t.Player) == 4,
                $"starlight slash expected=0E dmg:5 draw:+1 arcana:4 observed=dmg:{hp - t.Enemy.CurrentHp} energy:{t.Combat.Energy}/{energyBeforeSlash} draw:+{t.Trail.Drawn.Count - drawn} arcana:{MeixuArcana.Get(t.Player)}");

            await ClearHandToDrawAsync(t);
            drawn = t.Trail.Drawn.Count;
            hp = t.Enemy.CurrentHp;
            await t.Play<ArcanaBeam>(t.Enemy);
            t.Proof(
                hp - t.Enemy.CurrentHp == 16
                && t.Trail.Drawn.Count - drawn == 3
                && MeixuArcana.Get(t.Player) == 2,
                $"arcana beam + satchel#2 expected=dmg:16 draw:+3(2+1) arcana:2 observed=dmg:{hp - t.Enemy.CurrentHp} draw:+{t.Trail.Drawn.Count - drawn} arcana:{MeixuArcana.Get(t.Player)}");

            var starfall = await t.AddToHand<CrimsonStarfall>();
            t.Proof(!starfall.CanPlay(),
                $"crimson starfall low-arcana expected=unplayable observed=canPlay:{starfall.CanPlay()} arcana:{MeixuArcana.Get(t.Player)}");

            await t.Play<StarlightSlash>(t.Enemy);
            drawn = t.Trail.Drawn.Count;
            var hpBefore = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            await t.Play(starfall);
            var losses = hpBefore.Select(kv => kv.Value - kv.Key.CurrentHp).ToList();
            t.Proof(
                losses.All(l => l == 22)
                && t.Trail.Drawn.Count - drawn == 1
                && MeixuArcana.Get(t.Player) == 0,
                $"crimson starfall expected=dmg:22 each draw:+1 arcana:0 observed=dmg:{string.Join(",", losses)} draw:+{t.Trail.Drawn.Count - drawn} arcana:{MeixuArcana.Get(t.Player)}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 45, freshCombat: true);

        plan.Combat("meixu_batch1_skills_and_inversion", async t =>
        {
            await ClearHandToDrawAsync(t);

            int blk = t.Me.Block;
            int drawn = t.Trail.Drawn.Count;
            await t.Play<WitchHatWard>();
            t.Proof(
                t.Me.Block - blk == 8
                && t.Trail.Drawn.Count - drawn == 1
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Gleam })
                && MeixuArcana.Get(t.Player) == 1,
                $"witch hat ward expected=blk:+8 draw:+1 runes:Gleam arcana:1 observed=blk:+{t.Me.Block - blk} draw:+{t.Trail.Drawn.Count - drawn} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            drawn = t.Trail.Drawn.Count;
            await t.Play<FamiliarFetch>();
            t.Proof(
                t.Trail.Drawn.Count - drawn == 1
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Gleam, MeixuRune.Aether })
                && MeixuArcana.Get(t.Player) == 3,
                $"familiar fetch expected=draw:+1 runes:Gleam-Aether arcana:3 observed=draw:+{t.Trail.Drawn.Count - drawn} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            blk = t.Me.Block;
            drawn = t.Trail.Drawn.Count;
            await t.Play<InvertVerse>();
            t.Proof(
                MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Aether, MeixuRune.Gleam })
                && t.Me.Block - blk == 6
                && MeixuArcana.Get(t.Player) == 4
                && t.Trail.Drawn.Count - drawn == 2,
                $"invert verse + satchel#1 expected=runes:Aether-Gleam blk:+6 arcana:4 draw:+2(1+1) observed=runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} blk:+{t.Me.Block - blk} arcana:{MeixuArcana.Get(t.Player)} draw:+{t.Trail.Drawn.Count - drawn}");

            await ClearHandToDrawAsync(t);
            blk = t.Me.Block;
            await t.Play<ThornGarden>();
            int gardenBlades = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseBlade>().Count();
            t.Proof(
                t.Me.Block - blk == 8
                && t.PowerAmount<ThornsPower>(t.Me) == 3
                && gardenBlades == 1
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Aether, MeixuRune.Gleam, MeixuRune.Rose })
                && MeixuArcana.Get(t.Player) == 5,
                $"thorn garden expected=blk:+8 thorns:3 blades:1 runes:Aether-Gleam-Rose arcana:5 observed=blk:+{t.Me.Block - blk} thorns:{t.PowerAmount<ThornsPower>(t.Me)} blades:{gardenBlades} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            await ClearHandToDrawAsync(t);
            int energyBeforeQuill = t.Combat.Energy;
            drawn = t.Trail.Drawn.Count;
            blk = t.Me.Block;
            await t.Play<QuillFlourish>();
            var spell = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();
            t.Proof(
                t.Me.Block - blk == 4
                && t.Combat.Energy == energyBeforeQuill
                && t.Trail.Drawn.Count - drawn == 1
                && MeixuGrimoire.GetRunes(t.Player).Count == 0
                && spell != null && spell.ConfiguredDamage == 27 && spell.ConfiguredBlock == 17,
                $"quill flourish full expected=0E blk:+4 draw:+1 runes:empty spell:27/17 observed=blk:+{t.Me.Block - blk} energy:{t.Combat.Energy}/{energyBeforeQuill} draw:+{t.Trail.Drawn.Count - drawn} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} spell:{spell?.ConfiguredDamage}/{spell?.ConfiguredBlock}");

            await ClearHandToDrawAsync(t);
            drawn = t.Trail.Drawn.Count;
            blk = t.Me.Block;
            await t.Play<QuillFlourish>();
            t.Proof(
                t.Me.Block - blk == 4
                && t.Trail.Drawn.Count - drawn == 2
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Aether })
                && MeixuArcana.Get(t.Player) == 6,
                $"quill flourish empty + satchel#2 expected=blk:+4 draw:+2(1+1) runes:Aether arcana:6 observed=blk:+{t.Me.Block - blk} draw:+{t.Trail.Drawn.Count - drawn} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            await t.Do(p => MeixuArcana.SpendAllAsync(p), "clear arcana");
            int energyBeforeBrew = t.Combat.Energy;
            drawn = t.Trail.Drawn.Count;
            blk = t.Me.Block;
            await t.Play<AlchemyBrew>();
            t.Proof(
                t.Me.Block - blk == 4
                && t.Combat.Energy == energyBeforeBrew
                && t.Trail.Drawn.Count - drawn == 1
                && MeixuArcana.Get(t.Player) == 2,
                $"alchemy brew expected=0E blk:+4 draw:+1 arcana:2 observed=blk:+{t.Me.Block - blk} energy:{t.Combat.Energy}/{energyBeforeBrew} draw:+{t.Trail.Drawn.Count - drawn} arcana:{MeixuArcana.Get(t.Player)}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 45, freshCombat: true);

        plan.Combat("meixu_batch2_commons_and_scaling", async t =>
        {
            await ClearHandToDrawAsync(t);

            int hp = t.Enemy.CurrentHp;
            int drawn = t.Trail.Drawn.Count;
            await t.Play<BroomDive>(t.Enemy);
            t.Proof(
                hp - t.Enemy.CurrentHp == 11
                && t.Trail.Drawn.Count - drawn == 0
                && MeixuArcana.Get(t.Player) == 0,
                $"broom dive no-skill expected=dmg:11 draw:0 arcana:0 observed=dmg:{hp - t.Enemy.CurrentHp} draw:{t.Trail.Drawn.Count - drawn} arcana:{MeixuArcana.Get(t.Player)}");

            hp = t.Enemy.CurrentHp;
            await t.Play<QuickCast>(t.Enemy);
            var note = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseNote>().LastOrDefault();
            t.Proof(
                hp - t.Enemy.CurrentHp == 5 && note != null,
                $"quick cast expected=dmg:5 note:present observed=dmg:{hp - t.Enemy.CurrentHp} note:{note != null}");

            int blk = t.Me.Block;
            drawn = t.Trail.Drawn.Count;
            await t.Play(note!);
            t.Proof(
                t.Me.Block - blk == 3
                && t.Trail.Drawn.Count - drawn == 2
                && MeixuArcana.Get(t.Player) == 2
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Aether })
                && note!.Pile?.Type == PileType.Exhaust,
                $"rose note + satchel#1 expected=blk:+3 draw:+2(1+1) arcana:2 runes:Aether exhaust observed=blk:+{t.Me.Block - blk} draw:+{t.Trail.Drawn.Count - drawn} arcana:{MeixuArcana.Get(t.Player)} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} pile:{note?.Pile?.Type}");

            hp = t.Enemy.CurrentHp;
            drawn = t.Trail.Drawn.Count;
            await t.Play<BroomDive>(t.Enemy);
            t.Proof(
                hp - t.Enemy.CurrentHp == 11
                && t.Trail.Drawn.Count - drawn == 1
                && MeixuArcana.Get(t.Player) == 3,
                $"broom dive with-skill expected=dmg:11 draw:+1 arcana:3 observed=dmg:{hp - t.Enemy.CurrentHp} draw:+{t.Trail.Drawn.Count - drawn} arcana:{MeixuArcana.Get(t.Player)}");

            await ClearHandToDrawAsync(t);
            hp = t.Enemy.CurrentHp;
            await t.Play<VenomRose>(t.Enemy);
            int venomBlades = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseBlade>().Count();
            t.Proof(
                hp - t.Enemy.CurrentHp == 5
                && t.PowerAmount<PoisonPower>(t.Enemy) == 4
                && venomBlades == 1
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Aether, MeixuRune.Rose })
                && MeixuArcana.Get(t.Player) == 4,
                $"venom rose expected=dmg:5 poison:4 blades:1 runes:Aether-Rose arcana:4 observed=dmg:{hp - t.Enemy.CurrentHp} poison:{t.PowerAmount<PoisonPower>(t.Enemy)} blades:{venomBlades} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            await t.Do(p => PlayerCmd.SetEnergy(2, p), "set energy 2");
            blk = t.Me.Block;
            drawn = t.Trail.Drawn.Count;
            await t.Play<StardustTwirl>();
            t.Proof(
                t.Me.Block - blk == 9
                && t.Combat.Energy == 3
                && t.Trail.Drawn.Count - drawn == 2,
                $"stardust twirl + satchel#2 expected=blk:+9 energy:3(2-1+1+1) draw:+2(1+1) observed=blk:+{t.Me.Block - blk} energy:{t.Combat.Energy} draw:+{t.Trail.Drawn.Count - drawn}");

            blk = t.Me.Block;
            await t.Play<ArcanaWard>();
            t.Proof(
                t.Me.Block - blk == 15,
                $"arcana ward expected=blk:+15 observed=blk:+{t.Me.Block - blk}");

            await ClearHandToDrawAsync(t);
            drawn = t.Trail.Drawn.Count;
            var hpBefore = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            await t.Play<GleamPulse>();
            var losses = hpBefore.Select(kv => kv.Value - kv.Key.CurrentHp).ToList();
            t.Proof(
                losses.All(l => l == 5)
                && t.Trail.Drawn.Count - drawn == 1
                && t.Enemies.All(e => t.PowerAmount<WeakPower>(e) == 1)
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Aether, MeixuRune.Rose, MeixuRune.Gleam })
                && MeixuArcana.Get(t.Player) == 5,
                $"gleam pulse expected=dmg:5 each draw:+1 weak:1 runes:Aether-Rose-Gleam arcana:5 observed=dmg:{string.Join(",", losses)} draw:+{t.Trail.Drawn.Count - drawn} arcana:{MeixuArcana.Get(t.Player)}");

            drawn = t.Trail.Drawn.Count;
            await t.Play<PrologueScribe>();
            t.Proof(
                t.Trail.Drawn.Count - drawn == 1
                && MeixuGrimoire.GetRunes(t.Player).Count == 3
                && MeixuArcana.Get(t.Player) == 6,
                $"prologue scribe full expected=draw:+1 runes:3 arcana:6 observed=draw:+{t.Trail.Drawn.Count - drawn} runes:{MeixuGrimoire.GetRunes(t.Player).Count} arcana:{MeixuArcana.Get(t.Player)}");

            await t.Do(async p =>
            {
                MeixuGrimoire.Clear(p);
                await MeixuArcana.SpendAllAsync(p);
            }, "reset for prologue");

            drawn = t.Trail.Drawn.Count;
            await t.Play<PrologueScribe>();
            t.Proof(
                t.Trail.Drawn.Count - drawn == 1
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose })
                && MeixuArcana.Get(t.Player) == 1,
                $"prologue scribe empty expected=draw:+1 runes:Rose arcana:1 observed=draw:+{t.Trail.Drawn.Count - drawn} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            await ClearHandToDrawAsync(t);
            int handNotesBefore = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseNote>().Count();
            await t.Play<BottledStarlight>();
            int handNotesAfter = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseNote>().Count();
            t.Proof(
                MeixuArcana.Get(t.Player) == 4
                && handNotesAfter - handNotesBefore == 1
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Gleam }),
                $"bottled starlight expected=arcana:4 handNotes:+1 runes:Rose-Gleam observed=arcana:{MeixuArcana.Get(t.Player)} handNotes:+{handNotesAfter - handNotesBefore} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))}");

            var primaryEnemy = t.Enemy;
            var poisonBefore = t.Enemies.ToDictionary(e => e, e => t.PowerAmount<PoisonPower>(e));
            drawn = t.Trail.Drawn.Count;
            blk = t.Me.Block;
            await t.Play<CatMortar>();
            bool poisonDeltaOk = poisonBefore.All(kv => t.PowerAmount<PoisonPower>(kv.Key) - kv.Value == 4);
            t.Proof(
                t.Me.Block - blk == 5
                && t.Trail.Drawn.Count - drawn == 1
                && poisonDeltaOk
                && t.PowerAmount<PoisonPower>(primaryEnemy) == 8,
                $"cat mortar expected=blk:+5 draw:+1 poison:+4 each(primary=8) observed=blk:+{t.Me.Block - blk} draw:+{t.Trail.Drawn.Count - drawn} primary:{t.PowerAmount<PoisonPower>(primaryEnemy)} allDeltaOk:{poisonDeltaOk}");

            hp = t.Enemy.CurrentHp;
            await t.Play<ThornLash>(t.Enemy);
            t.Proof(
                t.PowerAmount<ThornsPower>(t.Me) == 2
                && hp - t.Enemy.CurrentHp == 13,
                $"thorn lash expected=thorns:2 dmg:13 observed=thorns:{t.PowerAmount<ThornsPower>(t.Me)} dmg:{hp - t.Enemy.CurrentHp}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, freshCombat: true);

        plan.Combat("meixu_batch2_powers_and_finishers", async t =>
        {
            await ClearHandToDrawAsync(t);

            await t.Play<ManaAegis>();
            await t.Play<FamiliarPatrol>();
            await t.Play<BloomingVenom>();
            t.Proof(
                t.PowerAmount<ManaAegisPower>(t.Me) == 4
                && t.PowerAmount<FamiliarPatrolPower>(t.Me) == 4
                && t.PowerAmount<BloomingVenomPower>(t.Me) == 3,
                $"batch2 powers expected=4/4/3 observed={t.PowerAmount<ManaAegisPower>(t.Me)}/{t.PowerAmount<FamiliarPatrolPower>(t.Me)}/{t.PowerAmount<BloomingVenomPower>(t.Me)}");

            if (MeixuGrimoireBadge.TryGetMounted(t.Player, out var mountedBadge))
            {
                var powerContainer = NCombatRoom.Instance?.GetCreatureNode(t.Me)?.GetNodeOrNull<Control>("%HealthBar")?.GetNodeOrNull<Control>("%PowerContainer");
                var badgeRect = mountedBadge.GetGlobalRect();
                var overlaps = new List<string>();
                if (powerContainer != null)
                {
                    foreach (var child in powerContainer.GetChildren())
                    {
                        if (child is Control pc && pc.Visible && badgeRect.Intersects(pc.GetGlobalRect()))
                            overlaps.Add($"{pc.Name}:{pc.GetGlobalRect()}");
                    }
                }
                t.Proof(overlaps.Count == 0 && (powerContainer?.GetChildCount() ?? 0) >= 3,
                    $"grimoire badge vs 3 powers expected=0 overlaps observed=count:{powerContainer?.GetChildCount()} badge:{badgeRect} overlaps:[{string.Join(",", overlaps)}]");
            }
            else
            {
                t.Proof(false, "grimoire badge vs 3 powers expected=mounted observed=missing");
            }

            await t.Play<RoseInscription>(t.Enemy);
            t.Proof(
                t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) == 3)
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose })
                && MeixuArcana.Get(t.Player) == 1,
                $"blooming venom proc expected=poison:3 each runes:Rose arcana:1 observed=poisons:{string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))} arcana:{MeixuArcana.Get(t.Player)}");

            await t.EndTurn();
            var patrolNote = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseNote>().LastOrDefault();
            var patrolBlade = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseBlade>().LastOrDefault();
            t.Proof(patrolNote != null && patrolBlade != null,
                $"familiar patrol turn-start expected=RoseNote+RoseBlade in hand observed=note:{patrolNote != null} blade:{patrolBlade != null}");

            int totalBefore = TotalEnemyHp(t);
            await t.Play(patrolNote!);
            t.Proof(
                totalBefore - TotalEnemyHp(t) == 4
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Aether })
                && MeixuArcana.Get(t.Player) == 3,
                $"familiar patrol proc expected=randomDmg:4 runes:Rose-Aether arcana:3 observed=dmg:{totalBefore - TotalEnemyHp(t)} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            totalBefore = TotalEnemyHp(t);
            await t.Play(patrolBlade!, t.Enemy);
            t.Proof(
                totalBefore - TotalEnemyHp(t) == 8
                && patrolBlade!.Pile?.Type == PileType.Exhaust,
                $"familiar patrol blade expected=totalDmg:8(4+4) exhaust observed=dmg:{totalBefore - TotalEnemyHp(t)} pile:{patrolBlade?.Pile?.Type}");

            int hp = t.Enemy.CurrentHp;
            int blk = t.Me.Block;
            await t.Play<StarlightCannon>(t.Enemy);
            t.Proof(
                hp - t.Enemy.CurrentHp == 27
                && MeixuArcana.Get(t.Player) == 0
                && t.Me.Block - blk == 12,
                $"starlight cannon + mana aegis expected=dmg:27 arcana:0 blk:+12 observed=dmg:{hp - t.Enemy.CurrentHp} arcana:{MeixuArcana.Get(t.Player)} blk:+{t.Me.Block - blk}");

            var lowCannon = await t.AddToHand<StarlightCannon>();
            t.Proof(!lowCannon.CanPlay(),
                $"starlight cannon low-arcana expected=unplayable observed=canPlay:{lowCannon.CanPlay()} arcana:{MeixuArcana.Get(t.Player)}");

            await t.Play<CrimsonMantle>();
            t.Proof(
                MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Aether, MeixuRune.Gleam })
                && MeixuArcana.Get(t.Player) == 1,
                $"pre-reweave expected=Rose-Aether-Gleam arcana:1 observed={string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            await ClearHandToDrawAsync(t);
            int drawn = t.Trail.Drawn.Count;
            await t.Play<RapidReweave>();
            var freeSpell = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();
            t.Proof(
                freeSpell != null && freeSpell.ConfiguredDamage == 19 && freeSpell.ConfiguredBlock == 23
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Gleam })
                && MeixuArcana.Get(t.Player) == 2
                && t.Trail.Drawn.Count - drawn == 2,
                $"rapid reweave expected=spell:19/23 runes:Gleam arcana:2 draw:+2 observed=spell:{freeSpell?.ConfiguredDamage}/{freeSpell?.ConfiguredBlock} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)} draw:+{t.Trail.Drawn.Count - drawn}");

            await t.Do(p => MeixuArcana.SpendAllAsync(p), "zero arcana for free woven");
            t.Proof(freeSpell!.CanPlay(),
                $"rapid reweave free woven expected=playable at 0 arcana observed=canPlay:{freeSpell.CanPlay()} arcana:{MeixuArcana.Get(t.Player)}");

            totalBefore = TotalEnemyHp(t);
            blk = t.Me.Block;
            await t.Play(freeSpell, t.Enemy);
            t.Proof(
                totalBefore - TotalEnemyHp(t) == 23
                && t.Me.Block - blk == 23,
                $"free woven spell + familiar patrol expected=totalDmg:23(19+4) blk:+23 observed=totalDmg:{totalBefore - TotalEnemyHp(t)} blk:+{t.Me.Block - blk}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, freshCombat: true);

        plan.Combat("meixu_batch3_thorns_and_poison_cards", async t =>
        {
            await ClearHandToDrawAsync(t);

            int blk = t.Me.Block;
            await t.Play<CrimsonBrier>();
            t.Proof(
                t.Me.Block - blk == 10
                && t.PowerAmount<ThornsPower>(t.Me) == 3
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose })
                && MeixuArcana.Get(t.Player) == 1,
                $"crimson brier expected=blk:+10 thorns:3 runes:Rose arcana:1 observed=blk:+{t.Me.Block - blk} thorns:{t.PowerAmount<ThornsPower>(t.Me)} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            var hpBefore = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            await t.Play<BriarBurst>();
            var losses = hpBefore.Select(kv => kv.Value - kv.Key.CurrentHp).ToList();
            t.Proof(losses.All(l => l == 14),
                $"briar burst expected=dmg:14 each observed=dmg:{string.Join(",", losses)}");

            await t.Play<AlchemistFlask>();
            t.Proof(
                t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) == 6)
                && MeixuArcana.Get(t.Player) == 3,
                $"alchemist flask expected=poison:6 each arcana:3 observed=poisons:{string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))} arcana:{MeixuArcana.Get(t.Player)}");

            var primary = t.Enemy;
            var catalyst = await t.AddToHand<VenomCatalyst>();
            await t.Play(catalyst, primary);
            t.Proof(
                t.PowerAmount<PoisonPower>(primary) == 12
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Aether })
                && MeixuArcana.Get(t.Player) == 4
                && catalyst.Pile?.Type == PileType.Exhaust,
                $"venom catalyst expected=poison:12 runes:Rose-Aether arcana:4 exhaust observed=poison:{t.PowerAmount<PoisonPower>(primary)} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)} pile:{catalyst.Pile?.Type}");

            await ClearHandToDrawAsync(t);
            hpBefore = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            await t.Play<NightshadePetal>();
            losses = hpBefore.Select(kv => kv.Value - kv.Key.CurrentHp).ToList();
            bool nightshadePoisonOk = t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) == (e == primary ? 16 : 10));
            int nightshadeBlades = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseBlade>().Count();
            t.Proof(
                losses.All(l => l == 6)
                && nightshadeBlades == 1
                && nightshadePoisonOk
                && t.Enemies.All(e => t.PowerAmount<WeakPower>(e) == 1),
                $"nightshade petal expected=dmg:6 each blades:1 poison:16/10 weak:1 observed=dmg:{string.Join(",", losses)} blades:{nightshadeBlades} poisons:{string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))}");

            blk = t.Me.Block;
            await t.Play<StarlightParry>();
            t.Proof(
                t.Me.Block - blk == 10
                && t.PowerAmount<VigorPower>(t.Me) == 5
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Aether, MeixuRune.Gleam })
                && MeixuArcana.Get(t.Player) == 5,
                $"starlight parry expected=blk:+10 vigor:5 runes:Rose-Aether-Gleam arcana:5 observed=blk:+{t.Me.Block - blk} vigor:{t.PowerAmount<VigorPower>(t.Me)} arcana:{MeixuArcana.Get(t.Player)}");

            blk = t.Me.Block;
            await t.Play<CrimsonReprieve>();
            t.Proof(
                t.Me.Block - blk == 11
                && t.PowerAmount<BlurPower>(t.Me) == 1,
                $"crimson reprieve expected=blk:+11 blur:1 observed=blk:+{t.Me.Block - blk} blur:{t.PowerAmount<BlurPower>(t.Me)}");

            await t.Play<ThornAura>();
            t.Proof(t.PowerAmount<ThornAuraPower>(t.Me) == 3,
                $"thorn aura expected=3 observed={t.PowerAmount<ThornAuraPower>(t.Me)}");

            await t.EndTurn();
            t.Proof(t.PowerAmount<ThornsPower>(t.Me) == 6,
                $"thorn aura turn-start expected=thorns:6 observed={t.PowerAmount<ThornsPower>(t.Me)}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, freshCombat: true);

        plan.Combat("meixu_batch3_weave_arcana_and_familiar_powers", async t =>
        {
            await ClearHandToDrawAsync(t);

            await t.Play<ArcanaConduit>();
            await t.Play<FamiliarDelivery>();
            await t.Play<MoonlitCadence>();
            t.Proof(
                t.PowerAmount<ArcanaConduitPower>(t.Me) == 1
                && MeixuArcana.GetMax(t.Player) == 8
                && t.PowerAmount<FamiliarDeliveryPower>(t.Me) == 1
                && t.PowerAmount<MoonlitCadencePower>(t.Me) == 6,
                $"batch3 powers expected=conduit:1(max=8) delivery:1 cadence:6 observed=conduit:{t.PowerAmount<ArcanaConduitPower>(t.Me)}(max={MeixuArcana.GetMax(t.Player)}) delivery:{t.PowerAmount<FamiliarDeliveryPower>(t.Me)} cadence:{t.PowerAmount<MoonlitCadencePower>(t.Me)}");

            await t.EndTurn();
            var deliveredNote = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseNote>().LastOrDefault();
            t.Proof(
                MeixuArcana.Get(t.Player) == 1 && deliveredNote != null,
                $"batch3 turn-start expected=arcana:1 note:present observed=arcana:{MeixuArcana.Get(t.Player)} note:{deliveredNote != null}");

            int drawn = t.Trail.Drawn.Count;
            await t.Play(deliveredNote!);
            t.Proof(
                t.Trail.Drawn.Count - drawn == 2
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Aether })
                && MeixuArcana.Get(t.Player) == 3,
                $"familiar delivery first note expected=draw:+2 runes:Aether arcana:3 observed=draw:+{t.Trail.Drawn.Count - drawn} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            drawn = t.Trail.Drawn.Count;
            await t.Play<GrimoireBookmark>();
            t.Proof(
                t.Trail.Drawn.Count - drawn == 1
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Aether, MeixuRune.Aether })
                && MeixuArcana.Get(t.Player) == 4,
                $"grimoire bookmark expected=draw:+1 runes:Aether-Aether arcana:4 observed=draw:+{t.Trail.Drawn.Count - drawn} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            int hp = t.Enemy.CurrentHp;
            await t.Play<RoseBarrage>(t.Enemy);
            t.Proof(
                hp - t.Enemy.CurrentHp == 50
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Aether, MeixuRune.Aether, MeixuRune.Rose })
                && MeixuArcana.Get(t.Player) == 1,
                $"rose barrage expected=dmg:50 runes:Aether-Aether-Rose arcana:1 observed=dmg:{hp - t.Enemy.CurrentHp} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            drawn = t.Trail.Drawn.Count;
            var hpBefore = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            await t.Play<PetalCyclone>();
            var losses = hpBefore.Select(kv => kv.Value - kv.Key.CurrentHp).ToList();
            t.Proof(
                losses.All(l => l == 20)
                && t.Trail.Drawn.Count - drawn == 1,
                $"petal cyclone expected=dmg:20 each draw:+1 observed=dmg:{string.Join(",", losses)} draw:+{t.Trail.Drawn.Count - drawn}");

            await ClearHandToDrawAsync(t);
            int blk = t.Me.Block;
            drawn = t.Trail.Drawn.Count;
            await t.Play<VerseEcho>();
            var echoes = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().ToList();
            t.Proof(
                echoes.Count == 2
                && echoes.All(s => s.ConfiguredDamage == 26 && s.ConfiguredBlock == 10)
                && t.Me.Block - blk == 6
                && t.Trail.Drawn.Count - drawn == 1
                && MeixuGrimoire.GetRunes(t.Player).Count == 0,
                $"verse echo full + cadence expected=2x(26/10) blk:+6 draw:+1 runes:empty observed={echoes.Count}({string.Join(",", echoes.Select(s => $"{s.ConfiguredDamage}/{s.ConfiguredBlock}"))}) blk:+{t.Me.Block - blk} draw:+{t.Trail.Drawn.Count - drawn}");

            await t.Play<VerseEcho>();
            t.Proof(
                MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Aether })
                && MeixuArcana.Get(t.Player) == 4,
                $"verse echo non-full expected=runes:Aether arcana:4 observed=runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} arcana:{MeixuArcana.Get(t.Player)}");

            await ClearHandToDrawAsync(t);
            drawn = t.Trail.Drawn.Count;
            await t.Play<AetherLens>();
            t.Proof(
                t.Trail.Drawn.Count - drawn == 2
                && MeixuArcana.Get(t.Player) == 7
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Aether, MeixuRune.Aether }),
                $"aether lens expected=draw:+2 arcana:7(max=8) runes:Aether-Aether observed=draw:+{t.Trail.Drawn.Count - drawn} arcana:{MeixuArcana.Get(t.Player)} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))}");

            int notesBefore = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseNote>().Count();
            await t.Do(p => PlayerCmd.SetEnergy(2, p), "set energy 2");
            await t.Play<CatnipChorus>();
            int notesAfter = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseNote>().Count();
            t.Proof(
                notesAfter - notesBefore == 2 && t.Combat.Energy == 2,
                $"catnip chorus expected=notes:+2 energy:2 observed=notes:+{notesAfter - notesBefore} energy:{t.Combat.Energy}");

            notesBefore = notesAfter;
            await t.Play<WitchCackle>();
            notesAfter = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseNote>().Count();
            t.Proof(
                t.Enemies.All(e => t.PowerAmount<VulnerablePower>(e) == 2 && t.PowerAmount<WeakPower>(e) == 2)
                && notesAfter - notesBefore == 1,
                $"witch cackle expected=vuln:2 weak:2 notes:+1 observed=notes:+{notesAfter - notesBefore}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, freshCombat: true);

        plan.Combat("meixu_batch4_rare_powers", async t =>
        {
            await ClearHandToDrawAsync(t);

            await t.Play<GrandGrimoire>();
            t.Proof(t.PowerAmount<GrandGrimoirePower>(t.Me) == 1,
                $"grand grimoire expected=1 observed={t.PowerAmount<GrandGrimoirePower>(t.Me)}");

            await t.Play<RoseInscription>(t.Enemy);
            await t.Play<CrimsonMantle>();
            await t.Play<BroomstickSweep>();
            await ClearHandToDrawAsync(t);
            await t.Play<ReciteVerse>();
            var wovenList = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().ToList();
            t.Proof(wovenList.Count == 2,
                $"grand grimoire echo expected=2 woven spells observed={wovenList.Count}");

            await t.Play<ArcanaAscension>();
            t.Proof(
                t.PowerAmount<ArcanaAscensionPower>(t.Me) == 1
                && MeixuArcana.GetMax(t.Player) == 9,
                $"arcana ascension expected=1 max:9 observed={t.PowerAmount<ArcanaAscensionPower>(t.Me)} max:{MeixuArcana.GetMax(t.Player)}");

            int drawn = t.Trail.Drawn.Count;
            await t.Play<AstralSurge>();
            t.Proof(
                t.PowerAmount<VigorPower>(t.Me) == 1
                && t.Trail.Drawn.Count - drawn == 3
                && MeixuArcana.Get(t.Player) == 1,
                $"arcana ascension proc expected=vigor:1 draw:+3 arcana:1 observed=vigor:{t.PowerAmount<VigorPower>(t.Me)} draw:+{t.Trail.Drawn.Count - drawn} arcana:{MeixuArcana.Get(t.Player)}");

            await t.Play<QueenOfThorns>();
            await ClearHandToDrawAsync(t);
            await t.Play<MeixuDefend>();
            t.Proof(t.PowerAmount<ThornsPower>(t.Me) == 1,
                $"queen of thorns block->thorn expected=thorns:1 observed={t.PowerAmount<ThornsPower>(t.Me)}");

            int totalBefore = TotalEnemyHp(t);
            await t.Play<ThornGarden>();
            t.Proof(
                t.PowerAmount<ThornsPower>(t.Me) == 5
                && totalBefore - TotalEnemyHp(t) == 5,
                $"queen of thorns proc expected=thorns:5 randomDmg:5 observed=thorns:{t.PowerAmount<ThornsPower>(t.Me)} dmg:{totalBefore - TotalEnemyHp(t)}");

            await t.Play<VenomousBloom>();
            await t.Play<AlchemistFlask>();
            t.Proof(t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) == 8),
                $"venomous bloom +2 expected=poison:8 each observed={string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))}");

            await t.EndTurn();
            t.Proof(t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) == 8),
                $"venomous bloom no-decay expected=poison:8 each observed={string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))}");

            await t.Play<FamiliarSymphony>();
            await ClearHandToDrawAsync(t);
            await t.Do(p =>
            {
                MeixuGrimoire.Clear(p);
                return PlayerCmd.SetEnergy(1, p);
            }, "prep symphony");
            drawn = t.Trail.Drawn.Count;
            await t.Play<RoseDart>(t.Enemy);
            await t.Play<QuickCast>(t.Enemy);
            await t.Play<QuickCast>(t.Enemy);
            var symRunes = MeixuGrimoire.GetRunes(t.Player);
            t.Proof(
                t.PowerAmount<FamiliarSymphonyPower>(t.Me) == 1
                && t.Combat.Energy == 3
                && t.Trail.Drawn.Count - drawn == 3
                && symRunes.Count == 2
                && symRunes[1] != MeixuRune.Rose,
                $"familiar symphony + satchel#1 proc expected=energy:3(1+1+1) draw:+3(1+1+1) runes:2(missing!=Rose) observed=energy:{t.Combat.Energy} draw:+{t.Trail.Drawn.Count - drawn} runes:{string.Join("-", symRunes)}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, freshCombat: true);

        plan.Combat("meixu_batch4_rare_attacks_and_skills", async t =>
        {
            await ClearHandToDrawAsync(t);

            var sovereign = await t.AddToHand<AstralSovereign>();
            await t.Play(sovereign);
            t.Proof(
                MeixuArcana.Get(t.Player) == 6
                && t.PowerAmount<BufferPower>(t.Me) == 2
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Gleam, MeixuRune.Aether })
                && sovereign.Pile?.Type == PileType.Exhaust,
                $"astral sovereign expected=arcana:6 buffer:2 runes:Rose-Gleam-Aether exhaust observed=arcana:{MeixuArcana.Get(t.Player)} buffer:{t.PowerAmount<BufferPower>(t.Me)} runes:{string.Join("-", MeixuGrimoire.GetRunes(t.Player))} pile:{sovereign.Pile?.Type}");

            await t.Do(p => PlayerCmd.SetEnergy(2, p), "set E=2 for supernova");
            int drawn = t.Trail.Drawn.Count;
            var primary = t.Enemy;
            var hpBefore = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            await t.Play<SupernovaGrimoire>(primary);
            bool supernovaOk = hpBefore.All(kv => kv.Value - kv.Key.CurrentHp == (kv.Key == primary ? 26 : 13));
            t.Proof(
                supernovaOk
                && MeixuArcana.Get(t.Player) == 3
                && t.Combat.Energy == 2
                && t.Trail.Drawn.Count - drawn == 1,
                $"supernova grimoire expected=26/13 arcana:3 energy:2(2-1+1) draw:+1 observed=ok:{supernovaOk} arcana:{MeixuArcana.Get(t.Player)} energy:{t.Combat.Energy} draw:+{t.Trail.Drawn.Count - drawn}");

            await t.Do(p => PlayerCmd.SetEnergy(2, p), "set E=2 for twilight");
            int blk = t.Me.Block;
            await t.Play<TwilightWaltz>();
            var twSpell = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();
            t.Proof(
                t.Me.Block - blk == 14
                && t.Combat.Energy == 3
                && MeixuGrimoire.GetCompileCount(t.Player) == 1
                && MeixuGrimoire.GetRunes(t.Player).Count == 0
                && twSpell != null && twSpell.ConfiguredDamage == 27 && twSpell.ConfiguredBlock == 17,
                $"twilight waltz + satchel#1 expected=blk:+14 energy:3(2-1+1+1) compiles:1 runes:empty spell:27/17 observed=blk:+{t.Me.Block - blk} energy:{t.Combat.Energy} compiles:{MeixuGrimoire.GetCompileCount(t.Player)} spell:{twSpell?.ConfiguredDamage}/{twSpell?.ConfiguredBlock}");

            drawn = t.Trail.Drawn.Count;
            hpBefore = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            await t.Play<RoseApocalypse>();
            var losses = hpBefore.Select(kv => kv.Value - kv.Key.CurrentHp).ToList();
            t.Proof(
                losses.All(l => l == 30)
                && t.Trail.Drawn.Count - drawn == 2,
                $"rose apocalypse expected=dmg:30 each draw:+2 observed=dmg:{string.Join(",", losses)} draw:+{t.Trail.Drawn.Count - drawn}");

            await ClearHandToDrawAsync(t);
            await t.Do(async p =>
            {
                await MeixuArcana.SpendAllAsync(p);
                await PlayerCmd.SetEnergy(1, p);
            }, "prep overclock");
            drawn = t.Trail.Drawn.Count;
            var overclock = await t.AddToHand<GrimoireOverclock>();
            await t.Play(overclock);
            int noteCount = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseNote>().Count();
            t.Proof(
                t.Trail.Drawn.Count - drawn == 3
                && t.Combat.Energy == 2
                && MeixuArcana.Get(t.Player) == 3
                && noteCount == 2
                && overclock.Pile?.Type == PileType.Exhaust,
                $"grimoire overclock expected=draw:+3 energy:2 arcana:3 notes:2 exhaust observed=draw:+{t.Trail.Drawn.Count - drawn} energy:{t.Combat.Energy} arcana:{MeixuArcana.Get(t.Player)} notes:{noteCount} pile:{overclock.Pile?.Type}");

            await t.Play<AlchemyBrew>();
            drawn = t.Trail.Drawn.Count;
            int hp = t.Enemy.CurrentHp;
            blk = t.Me.Block;
            await t.Play<PrismRift>(t.Enemy);
            t.Proof(
                MeixuArcana.Get(t.Player) == 0
                && hp - t.Enemy.CurrentHp == 39
                && t.Me.Block - blk == 14
                && t.Trail.Drawn.Count - drawn == 1,
                $"prism rift expected=arcana:0 dmg:39 blk:+14 draw:+1 observed=arcana:{MeixuArcana.Get(t.Player)} dmg:{hp - t.Enemy.CurrentHp} blk:+{t.Me.Block - blk} draw:+{t.Trail.Drawn.Count - drawn}");

            blk = t.Me.Block;
            int platingBefore = t.PowerAmount<PlatingPower>(t.Me);
            await t.Play<EternalBriar>();
            t.Proof(
                t.Me.Block - blk == 15
                && t.PowerAmount<ThornsPower>(t.Me) == 4
                && t.PowerAmount<PlatingPower>(t.Me) - platingBefore == 3,
                $"eternal briar expected=blk:+15 thorns:4 plating:+3 observed=blk:+{t.Me.Block - blk} thorns:{t.PowerAmount<ThornsPower>(t.Me)} plating:+{t.PowerAmount<PlatingPower>(t.Me) - platingBefore}");

            await t.Do(p => PlayerCmd.SetEnergy(2, p), "set X=2 for cataclysm");
            hpBefore = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            await t.Play<CrimsonCataclysm>();
            losses = hpBefore.Select(kv => kv.Value - kv.Key.CurrentHp).ToList();
            t.Proof(
                losses.All(l => l == 20)
                && t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) == 8)
                && t.Combat.Energy == 0,
                $"crimson cataclysm expected=dmg:20 each poison:8 each energy:0 observed=dmg:{string.Join(",", losses)} energy:{t.Combat.Energy}");

            drawn = t.Trail.Drawn.Count;
            hpBefore = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            var plague = await t.AddToHand<PlagueRose>();
            await t.Play(plague);
            losses = hpBefore.Select(kv => kv.Value - kv.Key.CurrentHp).ToList();
            t.Proof(
                losses.All(l => l == 14)
                && t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) == 13)
                && t.Trail.Drawn.Count - drawn == 1
                && plague.Pile?.Type == PileType.Exhaust,
                $"plague rose expected=dmg:14 each poison:13 each draw:+1 exhaust observed=dmg:{string.Join(",", losses)} poisons:{string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))} draw:+{t.Trail.Drawn.Count - drawn} pile:{plague.Pile?.Type}");

            await ClearHandToDrawAsync(t);
            var strike = await t.AddToHand<MeixuStrike>();
            var defend = await t.AddToHand<MeixuDefend>();
            var mirage = await t.AddToHand<StarlightMirage>();
            using (var choices = t.ScriptChoices(opts => opts.Where(c => c == strike)))
            {
                await t.Play(mirage);
                var cloned = PileType.Hand.GetPile(t.Player).Cards.OfType<MeixuStrike>()
                    .FirstOrDefault(c => c != strike);
                t.Proof(
                    choices.OfferedCounts.SequenceEqual(new[] { 2 })
                    && mirage.Pile?.Type == PileType.Exhaust
                    && cloned != null
                    && cloned.Keywords.Contains(CardKeyword.Exhaust)
                    && cloned.EnergyCost.GetResolved() == 0,
                    $"starlight mirage expected=offered:2 exhaust clonedStrike(0E+Exhaust) observed=offered:{string.Join(",", choices.OfferedCounts)} pile:{mirage.Pile?.Type} cloned:{cloned != null} cost:{cloned?.EnergyCost.GetResolved()} ex:{cloned?.Keywords.Contains(CardKeyword.Exhaust)}");
            }

            await t.EndTurn();
            await ClearHandToDrawAsync(t);
            await t.Play<QuickCast>(t.Enemy);
            int totalBefore = TotalEnemyHp(t);
            await t.Play<FamiliarStampede>();
            t.Proof(totalBefore - TotalEnemyHp(t) == 32,
                $"familiar stampede expected=dmg:32(8x4) observed=dmg:{totalBefore - TotalEnemyHp(t)}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, freshCombat: true);

        plan.Combat("meixu_batch5_rares_and_ancients", async t =>
        {
            await ClearHandToDrawAsync(t);

            var hpBefore = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            await t.Play<VenomousWaltz>();
            var losses = hpBefore.Select(kv => kv.Value - kv.Key.CurrentHp).ToList();
            t.Proof(
                losses.All(l => l == 10)
                && t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) == 5)
                && MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose })
                && MeixuArcana.Get(t.Player) == 1,
                $"venomous waltz expected=dmg:10 each poison:5 each runes:Rose arcana:1 observed=dmg:{string.Join(",", losses)} arcana:{MeixuArcana.Get(t.Player)}");

            int drawnExec = t.Trail.Drawn.Count;
            int hp = t.Enemy.CurrentHp;
            await t.Play<RoseExecution>(t.Enemy);
            t.Proof(
                hp - t.Enemy.CurrentHp == 33
                && t.Trail.Drawn.Count - drawnExec == 1,
                $"rose execution expected=dmg:33 draw:+1 observed=dmg:{hp - t.Enemy.CurrentHp} draw:+{t.Trail.Drawn.Count - drawnExec}");

            int blk = t.Me.Block;
            var sanctum = await t.AddToHand<CelestialSanctum>();
            await t.Play(sanctum);
            int notes = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseNote>().Count();
            t.Proof(
                t.Me.Block - blk == 14
                && t.PowerAmount<BlurPower>(t.Me) == 2
                && notes == 2
                && sanctum.Pile?.Type == PileType.Exhaust,
                $"celestial sanctum expected=blk:+14 blur:2 notes:2 exhaust observed=blk:+{t.Me.Block - blk} blur:{t.PowerAmount<BlurPower>(t.Me)} notes:{notes} pile:{sanctum.Pile?.Type}");

            await ClearHandToDrawAsync(t);
            await t.Do(p => PlayerCmd.SetEnergy(1, p), "set E=1 for comet");
            var comet = await t.AddToHand<BroomstickComet>();
            t.Proof(comet.EnergyCost.GetResolved() == 0,
                $"broomstick comet discount expected=0E observed={comet.EnergyCost.GetResolved()}E");

            hpBefore = t.Enemies.ToDictionary(e => e, e => e.CurrentHp);
            blk = t.Me.Block;
            int drawn = t.Trail.Drawn.Count;
            await t.Play(comet);
            losses = hpBefore.Select(kv => kv.Value - kv.Key.CurrentHp).ToList();
            t.Proof(
                losses.All(l => l == 14)
                && t.Trail.Drawn.Count - drawn == 2
                && t.Me.Block - blk == 10
                && t.Combat.Energy == 1,
                $"broomstick comet expected=dmg:14 each draw:+2 blk:+10 energy:1 observed=dmg:{string.Join(",", losses)} draw:+{t.Trail.Drawn.Count - drawn} blk:+{t.Me.Block - blk} energy:{t.Combat.Energy}");

            await t.Play<AlchemyBrew>();
            drawn = t.Trail.Drawn.Count;
            int totalBefore = TotalEnemyHp(t);
            int enemyCount = t.Enemies.Count;
            await t.Play<AetherTempest>();
            t.Proof(
                totalBefore - TotalEnemyHp(t) == 11 * enemyCount + 9
                && t.Trail.Drawn.Count - drawn == 2,
                $"aether tempest + satchel#2 expected=totalDmg:{11 * enemyCount + 9} draw:+2(1+1) observed={totalBefore - TotalEnemyHp(t)} draw:+{t.Trail.Drawn.Count - drawn}");

            await ClearHandToDrawAsync(t);
            var omnibus = await t.AddToHand<StarlightOmnibus>();
            await t.Play(omnibus);
            var retrieved = PileType.Hand.GetPile(t.Player).Cards.ToList();
            t.Proof(
                retrieved.Count == 2
                && retrieved.All(c => c.EnergyCost.GetResolved() == 0)
                && MeixuArcana.Get(t.Player) == 5
                && omnibus.Pile?.Type == PileType.Exhaust,
                $"starlight omnibus expected=hand:2(all 0E) arcana:5 exhaust observed=hand:{retrieved.Count} costs:{string.Join(",", retrieved.Select(c => c.EnergyCost.GetResolved()))} arcana:{MeixuArcana.Get(t.Player)} pile:{omnibus.Pile?.Type}");

            await t.Play<CrimsonMantle>();
            hp = t.Enemy.CurrentHp;
            await t.Play<CrimsonFinale>(t.Enemy);
            var finaleSpell = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();
            t.Proof(
                hp - t.Enemy.CurrentHp == 28
                && MeixuGrimoire.GetRunes(t.Player).Count == 0
                && finaleSpell != null && finaleSpell.ConfiguredDamage == 30 && finaleSpell.ConfiguredBlock == 12,
                $"crimson finale expected=dmg:28 runes:empty spell:30/12 observed=dmg:{hp - t.Enemy.CurrentHp} runes:{MeixuGrimoire.GetRunes(t.Player).Count} spell:{finaleSpell?.ConfiguredDamage}/{finaleSpell?.ConfiguredBlock}");

            await t.Play<AstralGrimoire>();
            t.Proof(
                t.PowerAmount<AstralGrimoirePower>(t.Me) == 1
                && MeixuGrimoire.GetRunes(t.Player).Count == 0,
                $"astral grimoire expected=power:1 runes:empty observed=power:{t.PowerAmount<AstralGrimoirePower>(t.Me)} runes:{MeixuGrimoire.GetRunes(t.Player).Count}");

            await t.Play<MeixuStrike>(t.Enemy);
            await t.Play<MeixuDefend>();
            await t.Play<ManaAegis>();
            t.Proof(
                MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Gleam, MeixuRune.Aether }),
                $"astral grimoire auto-inscribe expected=Rose-Gleam-Aether observed={string.Join("-", MeixuGrimoire.GetRunes(t.Player))}");

            await t.Play<ReciteVerse>();
            var doubledSpell = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();
            t.Proof(
                doubledSpell != null && doubledSpell.ConfiguredDamage == 48 && doubledSpell.ConfiguredBlock == 44,
                $"astral grimoire doubled woven expected=48/44 observed={doubledSpell?.ConfiguredDamage}/{doubledSpell?.ConfiguredBlock}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, freshCombat: true);

        plan.Coop("meixu_multiplayer_only_cards", async t =>
        {
            await ClearHandToDrawAsync(t);

            await t.Play<SharedGrimoire>();
            t.Proof(MeixuArcana.Get(t.Player) >= 2,
                $"shared grimoire expected=arcana>=2 observed={MeixuArcana.Get(t.Player)}");

            await t.Play<StarlightCanopy>();
            t.Proof(
                t.Me.Block >= 11 && t.PowerAmount<BlurPower>(t.Me) >= 1,
                $"starlight canopy expected=blk>=11 blur>=1 observed=blk:{t.Me.Block} blur:{t.PowerAmount<BlurPower>(t.Me)}");

            await t.Play<RoseBanner>();
            t.Proof(
                t.Enemies.All(e =>
                    t.PowerAmount<VulnerablePower>(e) >= 2
                    && t.PowerAmount<WeakPower>(e) >= 2
                    && t.PowerAmount<PoisonPower>(e) >= 4),
                $"rose banner expected=vuln>=2 weak>=2 poison>=4 observed=poisons:{string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))}");

            var chorus = await t.AddToHand<ChorusOfFamiliars>();
            await t.Play(chorus);
            t.Proof(
                t.Me.Block > 0 && chorus.Pile?.Type == PileType.Exhaust,
                $"chorus of familiars expected=blk>0 exhaust observed=blk:{t.Me.Block} pile:{chorus.Pile?.Type}");

            await t.Play<CrimsonPact>();
            t.Proof(
                t.PowerAmount<VigorPower>(t.Me) >= 6
                && t.PowerAmount<ThornsPower>(t.Me) >= 4
                && t.PowerAmount<BufferPower>(t.Me) >= 1,
                $"crimson pact expected=vigor>=6 thorns>=4 buffer>=1 observed=vigor:{t.PowerAmount<VigorPower>(t.Me)} thorns:{t.PowerAmount<ThornsPower>(t.Me)} buffer:{t.PowerAmount<BufferPower>(t.Me)}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, freshCombat: true);

        plan.Combat("meixu_batch6_grimoire_relics", async t =>
        {
            await ClearHandToDrawAsync(t);
            var quill = t.Relic<SilverQuill>();
            t.Proof(quill.DisplayAmount == 2,
                $"silver quill initial counter expected=2 observed={quill.DisplayAmount}");

            int blk = t.Me.Block;
            await t.Play<RoseInscription>(t.Enemy);
            t.Proof(
                t.Me.Block - blk == 8
                && t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) == 3),
                $"rose wax seal first rose expected=blk:+8 poison:3 each observed=blk:+{t.Me.Block - blk} poisons:{string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))}");

            blk = t.Me.Block;
            await t.Play<RoseInscription>(t.Enemy);
            t.Proof(
                t.Me.Block == blk
                && t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) == 3),
                $"rose wax seal second rose expected=no repeat observed=blk:+{t.Me.Block - blk} poisons:{string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))}");

            await t.Play<ReciteVerse>();
            t.Proof(
                MeixuGrimoire.GetRunes(t.Player).SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Rose, MeixuRune.Gleam }),
                $"non-alternating setup expected=Rose-Rose-Gleam observed={string.Join("-", MeixuGrimoire.GetRunes(t.Player))}");

            int arcanaBefore = MeixuArcana.Get(t.Player);
            int drawn = t.Trail.Drawn.Count;
            await t.Play<ReciteVerse>();
            t.Proof(
                MeixuArcana.Get(t.Player) - arcanaBefore == 1
                && t.Trail.Drawn.Count - drawn == 2
                && quill.DisplayAmount == 1
                && t.PowerAmount<ThornsPower>(t.Me) == 0,
                $"silver quill #1 + non-alternating diadem expected=arcana:+1 draw:+2(1+1) quill:1 thorns:0 observed=arcana:+{MeixuArcana.Get(t.Player) - arcanaBefore} draw:+{t.Trail.Drawn.Count - drawn} quill:{quill.DisplayAmount} thorns:{t.PowerAmount<ThornsPower>(t.Me)}");

            await ClearHandToDrawAsync(t);
            await t.Do(p => MeixuArcana.SpendAllAsync(p), "zero arcana for quill #2");
            await t.Do(p => PlayerCmd.SetEnergy(1, p), "set energy 1 for alternating compile #2");
            drawn = t.Trail.Drawn.Count;
            await t.Play<PentagramSeal>();
            t.Proof(
                MeixuArcana.Get(t.Player) == 6
                && t.Trail.Drawn.Count - drawn == 1
                && quill.DisplayAmount == 0
                && t.Combat.Energy == 1
                && t.PowerAmount<ThornsPower>(t.Me) == 2,
                $"silver quill #2 + crimson diadem expected=arcana:6 draw:+1 quill:0 energy:1 thorns:2 observed=arcana:{MeixuArcana.Get(t.Player)} draw:+{t.Trail.Drawn.Count - drawn} quill:{quill.DisplayAmount} energy:{t.Combat.Energy} thorns:{t.PowerAmount<ThornsPower>(t.Me)}");

            await ClearHandToDrawAsync(t);
            await t.Do(p => MeixuArcana.SpendAllAsync(p), "zero arcana for quill #3 cap check");
            drawn = t.Trail.Drawn.Count;
            await t.Play<PentagramSeal>();
            t.Proof(
                MeixuArcana.Get(t.Player) == 5
                && t.Trail.Drawn.Count - drawn == 1
                && quill.DisplayAmount == 0
                && t.PowerAmount<ThornsPower>(t.Me) == 4,
                $"silver quill #3 cap + satchel#2 + crimson diadem #2 expected=arcana:5 draw:+1(0+1) quill:0 thorns:4 observed=arcana:{MeixuArcana.Get(t.Player)} draw:+{t.Trail.Drawn.Count - drawn} quill:{quill.DisplayAmount} thorns:{t.PowerAmount<ThornsPower>(t.Me)}");

            await t.EndTurn();
            t.Proof(t.Relic<SilverQuill>().DisplayAmount == 2,
                $"silver quill turn-2 reset expected=2 observed={t.Relic<SilverQuill>().DisplayAmount}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, beforeCombat: async t =>
        {
            await t.ObtainRelic<RoseWaxSeal>();
            await t.ObtainRelic<SilverQuill>();
            await t.ObtainRelic<CrimsonDiadem>();
        });

        plan.Combat("meixu_batch6_thorns_and_venom_relics", async t =>
        {
            await t.ObtainRelic<ThornBrooch>();
            await t.ObtainRelic<VenomVialPendant>();
            await WaitCardVfxIdleAsync();
            await t.Fight(ModelDb.Encounter<CorpseSlugsWeak>(), keepPlayerHp: true);
            await ClearHandToDrawAsync(t);
            t.Proof(
                t.PowerAmount<ThornsPower>(t.Me) == 4
                && t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) == 4 && t.PowerAmount<WeakPower>(e) == 0),
                $"batch6 combat start expected=thorns:4 poison:4 each weak:0 observed=thorns:{t.PowerAmount<ThornsPower>(t.Me)} poisons:{string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))}");

            await t.Do(async _ =>
            {
                foreach (var e in t.Enemies.ToList())
                {
                    await CreatureCmd.SetMaxHp(e, 200m);
                    await CreatureCmd.SetCurrentHp(e, 200m);
                }
            }, "inflate enemy hp for thorns/venom assertions");

            var target = t.Enemy;
            await t.Do(async p =>
                await PowerCmd.Apply<PoisonPower>(new MegaCrit.Sts2.Core.GameActions.Multiplayer.BlockingPlayerChoiceContext(), target, 5m, p.Creature, null),
                "poison to 9");
            t.Proof(
                t.PowerAmount<PoisonPower>(target) == 9 && t.PowerAmount<WeakPower>(target) == 0,
                $"venom vial below threshold expected=poison:9 weak:0 observed=poison:{t.PowerAmount<PoisonPower>(target)} weak:{t.PowerAmount<WeakPower>(target)}");

            await t.Do(async p =>
                await PowerCmd.Apply<PoisonPower>(new MegaCrit.Sts2.Core.GameActions.Multiplayer.BlockingPlayerChoiceContext(), target, 1m, p.Creature, null),
                "poison to 10");
            t.Proof(
                t.PowerAmount<PoisonPower>(target) == 10 && t.PowerAmount<WeakPower>(target) == 2,
                $"venom vial threshold expected=poison:10 weak:2 observed=poison:{t.PowerAmount<PoisonPower>(target)} weak:{t.PowerAmount<WeakPower>(target)}");

            await t.Do(async p =>
                await PowerCmd.Apply<PoisonPower>(new MegaCrit.Sts2.Core.GameActions.Multiplayer.BlockingPlayerChoiceContext(), target, 3m, p.Creature, null),
                "poison to 13");
            t.Proof(
                t.PowerAmount<PoisonPower>(target) == 13 && t.PowerAmount<WeakPower>(target) == 2,
                $"venom vial no repeat expected=poison:13 weak:2 observed=poison:{t.PowerAmount<PoisonPower>(target)} weak:{t.PowerAmount<WeakPower>(target)}");

            await t.EndTurn();
            t.Proof(
                t.PowerAmount<ThornsPower>(t.Me) == 4 && t.PowerAmount<PoisonPower>(target) == 12,
                $"turn-2 cadence expected=thorns:4 poison:12 observed=thorns:{t.PowerAmount<ThornsPower>(t.Me)} poison:{t.PowerAmount<PoisonPower>(target)}");

            int blk = t.Me.Block;
            await t.Play<ThornStarbolt>(target);
            t.Proof(t.Me.Block == blk,
                $"thorn brooch neutral card expected=blk:+0 observed=blk:+{t.Me.Block - blk}");

            blk = t.Me.Block;
            await t.Play<ThornLash>(target);
            t.Proof(t.Me.Block - blk == 4 && t.PowerAmount<ThornsPower>(t.Me) == 6,
                $"thorn brooch ThornLash expected=blk:+4 thorns:6 observed=blk:+{t.Me.Block - blk} thorns:{t.PowerAmount<ThornsPower>(t.Me)}");

            blk = t.Me.Block;
            await t.Play<BriarBurst>();
            t.Proof(t.Me.Block - blk == 4,
                $"thorn brooch BriarBurst expected=blk:+4 observed=blk:+{t.Me.Block - blk}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60);

        plan.Combat("meixu_batch6_prism_astrolabe_and_cat_bell", async t =>
        {
            await ClearHandToDrawAsync(t);
            await t.Do(async _ =>
            {
                foreach (var e in t.Enemies.ToList())
                {
                    await CreatureCmd.SetMaxHp(e, 200m);
                    await CreatureCmd.SetCurrentHp(e, 200m);
                }
            }, "inflate enemy hp for prism astrolabe math");

            t.Proof(MeixuArcana.GetMax(t.Player) == 8,
                $"prism astrolabe max arcana expected=8 observed={MeixuArcana.GetMax(t.Player)}");

            await t.Do(p => MeixuArcana.Gain(p, 5), "gain 5 arcana");
            int blk = t.Me.Block;
            int totalBefore = TotalEnemyHp(t);
            await ClearHandToDrawAsync(t);
            await t.Play<ArcanaBeam>(t.Enemy);
            t.Proof(
                MeixuArcana.Get(t.Player) == 3
                && t.Me.Block == blk
                && totalBefore - TotalEnemyHp(t) == 16,
                $"prism astrolabe below threshold expected=arcana:3 blk:+0 dmg:16 observed=arcana:{MeixuArcana.Get(t.Player)} blk:+{t.Me.Block - blk} dmg:{totalBefore - TotalEnemyHp(t)}");

            blk = t.Me.Block;
            totalBefore = TotalEnemyHp(t);
            int enemyCountForPrism = t.Enemies.Count;
            await t.Play<CrimsonStarfall>();
            t.Proof(
                MeixuArcana.Get(t.Player) == 1
                && t.Me.Block - blk == 6
                && totalBefore - TotalEnemyHp(t) == 22 * enemyCountForPrism + 12,
                $"prism astrolabe proc expected=arcana:1 blk:+6 totalDmg:{22 * enemyCountForPrism + 12}(22x{enemyCountForPrism}+12) observed=arcana:{MeixuArcana.Get(t.Player)} blk:+{t.Me.Block - blk} totalDmg:{totalBefore - TotalEnemyHp(t)}");

            var bell = t.Relic<WitchsCatBell>();
            t.Proof(bell.Progress == 0,
                $"witchs cat bell initial expected=0 observed={bell.Progress}");

            await t.Play<MeixuDefend>();
            t.Proof(bell.Progress == 0,
                $"witchs cat bell ignores 1-cost expected=0 observed={bell.Progress}");

            await t.Play<RoseNote>();
            await t.Play<RoseNote>();
            t.Proof(bell.Progress == 2 && bell.Status == MegaCrit.Sts2.Core.Entities.Relics.RelicStatus.Active,
                $"witchs cat bell at 2 expected=2(Active) observed={bell.Progress}({bell.Status})");

            blk = t.Me.Block;
            totalBefore = TotalEnemyHp(t);
            int enemyCount = t.Enemies.Count;
            await t.Play<RoseNote>();
            t.Proof(
                bell.Progress == 0
                && bell.Status == MegaCrit.Sts2.Core.Entities.Relics.RelicStatus.Normal
                && t.Me.Block - blk == 8
                && totalBefore - TotalEnemyHp(t) == 7 * enemyCount,
                $"witchs cat bell proc expected=progress:0(Normal) blk:+8(3+5) totalDmg:{7 * enemyCount} observed=progress:{bell.Progress}({bell.Status}) blk:+{t.Me.Block - blk} totalDmg:{totalBefore - TotalEnemyHp(t)}");

            await t.Play<RoseNote>();
            t.Proof(bell.Progress == 1,
                $"witchs cat bell progress=1 expected=1 observed={bell.Progress}");

            var saved = SavedProperties.From(bell);
            t.Proof(saved != null, "witchs cat bell SavedProperties.From expected=non-null observed=null");
            var clone = (WitchsCatBell)ModelDb.AllRelics.OfType<WitchsCatBell>().First().ToMutable();
            saved!.Fill(clone);
            t.Proof(clone.Progress == 1,
                $"witchs cat bell save round-trip expected=1 observed={clone.Progress}");

            await WaitCardVfxIdleAsync();
            await t.StartNewCombat();
            t.Proof(t.Relic<WitchsCatBell>().Progress == 1,
                $"witchs cat bell cross-combat carry-over expected=1 observed={t.Relic<WitchsCatBell>().Progress}");
        }, budgetSeconds: 90, beforeCombat: async t =>
        {
            await t.ObtainRelic<PrismAstrolabe>();
            await t.ObtainRelic<WitchsCatBell>();
        });

        plan.Combat("meixu_batch6_potions", async t =>
        {
            await ClearHandToDrawAsync(t);

            var venom = await t.Do(async owner =>
            {
                var procured = (VenomRoseElixir)ModelDb.AllPotions.OfType<VenomRoseElixir>().First().ToMutable();
                var result = await PotionCmd.TryToProcure(procured, owner);
                if (!result.success)
                    throw new InvalidOperationException($"could not procure {procured.Id.Entry}: {result.failureReason}");
                t.OwnedPotions.Add((owner, typeof(VenomRoseElixir)));
                return procured;
            }, "procure VenomRoseElixir");
            venom.EnqueueManualUse(null);
            await t.Sync("used VenomRoseElixir");
            t.Proof(
                venom.Usage == MegaCrit.Sts2.Core.Entities.Potions.PotionUsage.CombatOnly
                && venom.TargetType == TargetType.AllEnemies
                && (venom.HasBeenRemovedFromState || !t.Player.Potions.Contains(venom))
                && t.Enemies.All(e =>
                    t.PowerAmount<PoisonPower>(e) == 7
                    && t.PowerAmount<VulnerablePower>(e) == 2
                    && t.PowerAmount<WeakPower>(e) == 2)
                && t.PowerAmount<PoisonPower>(t.Me) == 0
                && t.PowerAmount<VulnerablePower>(t.Me) == 0
                && t.PowerAmount<WeakPower>(t.Me) == 0,
                $"venom rose elixir expected=consumed+poison7/vuln2/weak2 all enemies observed=removed:{venom.HasBeenRemovedFromState} poisons:{string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))}");

            await t.Do(p => MeixuArcana.SpendAllAsync(p), "zero arcana before grand arcana draught");
            await t.Do(p => PlayerCmd.SetEnergy(1, p), "set energy 1 before grand arcana draught");
            var draught = await t.UsePotion<GrandArcanaDraught>(t.Me);
            var freeSpell = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();
            t.Proof(
                draught.Usage == MegaCrit.Sts2.Core.Entities.Potions.PotionUsage.CombatOnly
                && draught.TargetType == TargetType.AnyPlayer
                && (draught.HasBeenRemovedFromState || !t.Player.Potions.Contains(draught))
                && MeixuArcana.Get(t.Player) == MeixuArcana.GetMax(t.Player)
                && t.Combat.Energy == 3
                && MeixuGrimoire.GetRunes(t.Player).Count == 0
                && freeSpell != null && freeSpell.ConfiguredDamage == 24 && freeSpell.ConfiguredBlock == 22,
                $"grand arcana draught expected=consumed+arcanaMax+energy3+woven(24/22) observed=removed:{draught.HasBeenRemovedFromState} arcana:{MeixuArcana.Get(t.Player)}/{MeixuArcana.GetMax(t.Player)} energy:{t.Combat.Energy} spell:{freeSpell?.ConfiguredDamage}/{freeSpell?.ConfiguredBlock}");

            await t.Do(p => MeixuArcana.SpendAllAsync(p), "zero arcana to verify free woven");
            await t.Do(p => PlayerCmd.SetEnergy(0, p), "zero energy to verify free woven");
            t.Proof(freeSpell!.CanPlay(),
                $"grand arcana draught free woven expected=playable at 0/0 observed=canPlay:{freeSpell.CanPlay()}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, freshCombat: true);

        plan.Combat("meixu_batch6_touch_of_orobas_and_starlight_satchel", async t =>
        {
            await t.Do(async p =>
            {
                var orobas = (TouchOfOrobas)ModelDb.AllRelics.OfType<TouchOfOrobas>().First().ToMutable();
                bool ok = orobas.SetupForPlayer(p);
                if (!ok)
                    throw new SelfTestProofFailed("TouchOfOrobas.SetupForPlayer returned false for Meixu");
                await RelicCmd.Obtain(orobas, p);
            }, "obtain TouchOfOrobas");

            t.Proof(
                t.RelicNames().Contains(nameof(StarlightSatchel))
                && !t.RelicNames().Contains(nameof(FamiliarSatchel)),
                $"touch of orobas replacement expected=StarlightSatchel observed={string.Join(",", t.RelicNames())}");

            await WaitCardVfxIdleAsync();
            await t.StartNewCombat();
            var upgradedNote = PileType.Hand.GetPile(t.Player).Cards.OfType<RoseNote>().LastOrDefault(c => c.IsUpgraded);
            t.Proof(
                t.Combat.Energy == 5
                && MeixuArcana.Get(t.Player) == 2
                && upgradedNote != null,
                $"starlight satchel turn-1 expected=energy:5 arcana:2 RoseNote+ observed=energy:{t.Combat.Energy} arcana:{MeixuArcana.Get(t.Player)} note+:{upgradedNote != null}");

            await t.Play(upgradedNote!);
            await t.Play<RoseDart>(t.Enemy);
            await t.Play<RoseDart>(t.Enemy);
            var starlight = t.Relic<StarlightSatchel>();
            t.Proof(
                starlight.ComboProcsThisTurn == 1
                && t.Combat.Energy == 6,
                $"starlight satchel combo expected=procs:1 energy:6 observed=procs:{starlight.ComboProcsThisTurn} energy:{t.Combat.Energy}");

            await t.EndTurn();
            t.Proof(t.Combat.Energy == 3,
                $"starlight satchel turn-2 cadence expected=energy:3 observed={t.Combat.Energy}");

            await t.Do(async p =>
            {
                var starlight = p.Relics.OfType<StarlightSatchel>().FirstOrDefault();
                if (starlight != null)
                    await RelicCmd.Remove(starlight);
                var orobas = p.Relics.OfType<TouchOfOrobas>().FirstOrDefault();
                if (orobas != null)
                    await RelicCmd.Remove(orobas);
                var starter = ModelDb.AllRelics.OfType<FamiliarSatchel>().First().ToMutable();
                await RelicCmd.Obtain(starter, p);
            }, "restore FamiliarSatchel after Orobas test");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 90, freshCombat: true);

        plan.Combat("meixu_lightning_pack", async t =>
        {
            await ClearHandToDrawAsync(t);
            await t.Do(p => PlayerCmd.SetEnergy(6, p), "set energy for lightning pack");
            await t.Do(p => { MeixuGrimoire.Clear(p); return Task.CompletedTask; }, "clear grimoire");
            await t.Do(p => MeixuArcana.SpendAllAsync(p), "zero arcana");

            var conduit = await t.Play<StormConduit>();
            t.Proof(t.PowerAmount<StormConduitPower>(t.Me) == 4,
                $"storm conduit expected=4 observed={t.PowerAmount<StormConduitPower>(t.Me)}");

            await t.Play<ChainArc>(t.Enemy);
            t.Proof(MeixuGrimoire.GetRunes(t.Player).Contains(MeixuRune.Aether),
                $"chain arc expected Aether rune inscribed observed={MeixuGrimoire.FormatRunes(t.Player)}");

            await t.Do(p => MeixuArcana.Gain(p, 3), "grant 3 arcana for AstralThunderbolt");
            await t.Play<AstralThunderbolt>(t.Enemy);
            t.Proof(MeixuArcana.Get(t.Player) == 0,
                $"astral thunderbolt expected=arcana:0 observed={MeixuArcana.Get(t.Player)}");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, freshCombat: true);

        plan.Combat("meixu_hextech_runes", async t =>
        {
            if (!MeixuHextechBridge.IsActive)
            {
                SelfTestKit.Log("meixu_hextech_runes: HextechRunes not loaded; soft-dependency cleanly inactive.");
                t.Proof(
                    !ModelDb.AllRelics.OfType<MeixuHextechRuneBase>().Any(),
                    "hextech soft-dep inactive should not register hextech runes into ModelDb");
                return;
            }

            t.Proof(
                ModelDb.AllRelics.OfType<MeixuHextechRuneBase>().Count() == 6,
                $"hextech runes in ModelDb expected=6 observed={ModelDb.AllRelics.OfType<MeixuHextechRuneBase>().Count()}");

            await t.Do(async p =>
            {
                foreach (var proto in ModelDb.AllRelics.OfType<MeixuHextechRuneBase>().ToList())
                    await RelicCmd.Obtain(proto.ToMutable(), p);
            }, "obtain all 6 Meixu Hextech runes");

            await WaitCardVfxIdleAsync();
            await t.Fight(ModelDb.Encounter<CorpseSlugsWeak>(), keepPlayerHp: true);
            await t.Do(async _ =>
            {
                foreach (var e in t.Enemies.ToList())
                {
                    await CreatureCmd.SetMaxHp(e, 300m);
                    await CreatureCmd.SetCurrentHp(e, 300m);
                }
            }, "inflate enemy hp for hextech rune assertions");

            // 1. Turn-1 start effects:
            //    - Bookmark inscribed [Rose, Gleam] (+2 Arcana)
            //    - SovereignGrimoire gave +2 Arcana (total >= 4)
            //    - StormPrism raised max Arcana to 9 (6 + 3)
            //    - FamiliarEncore added RoseNote and RoseBlade to hand
            //    - BriarVenomHalo granted >= 6 Thorns and applied >= 6 Poison to enemy
            var runesStart = MeixuGrimoire.GetRunes(t.Player);
            var handCards = PileType.Hand.GetPile(t.Player).Cards;
            var startNote = handCards.OfType<RoseNote>().FirstOrDefault();
            var startBlade = handCards.OfType<RoseBlade>().FirstOrDefault();
            t.Proof(
                runesStart.Count == 2
                && runesStart[0] == MeixuRune.Rose
                && runesStart[1] == MeixuRune.Gleam
                && MeixuArcana.GetMax(t.Player) >= 9
                && MeixuArcana.Get(t.Player) >= 4
                && startNote != null
                && startBlade != null
                && t.PowerAmount<ThornsPower>(t.Me) >= 6
                && t.Enemies.All(e => t.PowerAmount<PoisonPower>(e) >= 6),
                $"hextech turn-1 start expected=[Rose,Gleam]+maxArcana>=9+arcana>=4+Note+Blade+Thorns>=6+Poison>=6 each observed=runes:[{string.Join(",", runesStart)}] max:{MeixuArcana.GetMax(t.Player)} arc:{MeixuArcana.Get(t.Player)} note:{startNote != null} blade:{startBlade != null} thorns:{t.PowerAmount<ThornsPower>(t.Me)} poisons:[{string.Join(",", t.Enemies.Select(e => t.PowerAmount<PoisonPower>(e)))}]");

            // 2. Play 0-cost RoseBlade (triggers FamiliarEncore +3 Block, BriarVenomHalo +1 Thorns & +2 Poison)
            int blockBeforeBlade = t.Me.Block;
            int thornsBeforeBlade = t.PowerAmount<ThornsPower>(t.Me);
            int poisonBeforeBlade = t.PowerAmount<PoisonPower>(t.Enemy);
            await t.Play(startBlade!, t.Enemy);
            t.Proof(
                t.Me.Block >= blockBeforeBlade + 3
                && t.PowerAmount<ThornsPower>(t.Me) >= thornsBeforeBlade + 1
                && t.PowerAmount<PoisonPower>(t.Enemy) >= poisonBeforeBlade + 2,
                $"hextech 0-cost blade expected=block+3 thorns+1 poison+2 observed=blk:{blockBeforeBlade}->{t.Me.Block} thorns:{thornsBeforeBlade}->{t.PowerAmount<ThornsPower>(t.Me)} poison:{poisonBeforeBlade}->{t.PowerAmount<PoisonPower>(t.Enemy)}");

            // 3. Play 0-cost RoseNote (inscribes Aether -> [Rose, Gleam, Aether] Alternating Rhythm!)
            await t.Play(startNote!);
            t.Proof(
                MeixuGrimoire.IsFull(t.Player)
                && MeixuGrimoire.IsAlternatingRhythm(MeixuGrimoire.GetRunes(t.Player)),
                $"hextech pre-compile expected=full alternating observed={MeixuGrimoire.FormatRunes(t.Player)}");

            // 4. Recite with ReciteVerse -> AlternatingSonata makes WovenSpell 0 Arcana + +1 Energy + draw 1;
            //    SovereignGrimoire upgrades WovenSpell, deals 12 AOE, +4 Poison, +8 Block, draw 1!
            int enemyHpBeforeCompile = TotalEnemyHp(t);
            int poisonBeforeCompile = t.PowerAmount<PoisonPower>(t.Enemy);
            await t.Do(p => PlayerCmd.SetEnergy(4, p), "set energy before hextech compile");
            await t.Play<ReciteVerse>();
            var woven = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();
            t.Proof(
                woven != null
                && woven.IsUpgraded
                && TotalEnemyHp(t) < enemyHpBeforeCompile
                && t.PowerAmount<PoisonPower>(t.Enemy) >= poisonBeforeCompile + 4,
                $"hextech compile expected=upgraded WovenSpell + AOE dmg + poison+4 observed=woven:{woven != null} upg:{woven?.IsUpgraded} hp:{enemyHpBeforeCompile}->{TotalEnemyHp(t)} poison:{poisonBeforeCompile}->{t.PowerAmount<PoisonPower>(t.Enemy)}");

            // 5. Prove AlternatingSonata made WovenSpell cost 0 Arcana (playable at 0 Arcana!)
            await t.Do(p => MeixuArcana.SpendAllAsync(p), "zero arcana to test free WovenSpell");
            int arcBeforeFreeWoven = MeixuArcana.Get(t.Player);
            await t.Play(woven!, t.Enemy);
            t.Proof(
                arcBeforeFreeWoven == 0 && MeixuArcana.Get(t.Player) == 0,
                $"alternating sonata free woven expected=0->0 observed={arcBeforeFreeWoven}->{MeixuArcana.Get(t.Player)}");

            // 6. Prove StormPrism fires chain lightning on Arcana spend (AstralSurge spends 2 Arcana -> >=8 dmg)
            await t.Do(p => MeixuArcana.Gain(p, 2), "grant 2 arcana for StormPrism test");
            int hpBeforeSpend = TotalEnemyHp(t);
            await t.Play<AstralSurge>();
            t.Proof(
                TotalEnemyHp(t) <= hpBeforeSpend - 8,
                $"storm prism expected=enemyHp<={hpBeforeSpend - 8} observed={TotalEnemyHp(t)}");

            // Clean up all 6 Hextech runes so subsequent scenarios start clean
            await t.Do(async p =>
            {
                foreach (var r in p.Relics.OfType<MeixuHextechRuneBase>().ToList())
                    await RelicCmd.Remove(r);
            }, "remove Meixu Hextech runes after test");
            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 90, freshCombat: true);

        plan.Event<BlossomVow>("meixu_event_blossom_vow", async t =>
        {
            var portrait = NEventRoom.Instance?.Layout?.GetNodeOrNull<TextureRect>("%Portrait")?.Texture;
            var optKeys = string.Join(",", t.EventOptions().Select(o => o.TextKey));
            t.Proof(
                portrait != null
                && portrait.ResourcePath == BlossomVow.ModPortraitPath
                && portrait.GetWidth() == 3440 && portrait.GetHeight() == 1613
                && t.EventOptions().Count == 2,
                $"blossom_vow setup expected=3440x1613+2opts observed={portrait?.ResourcePath}({portrait?.GetWidth()}x{portrait?.GetHeight()}) opts=[{optKeys}]");

            int hpBefore = t.Me.CurrentHp;
            int countBefore = t.Player.Deck.Cards.OfType<PetalVow>().Count();
            await t.ChooseEventOption("EMBRACE_VOW");
            await t.WaitUntil(() => t.Event.IsFinished, "BlossomVow did not finish after EMBRACE_VOW");
            int countAfter = t.Player.Deck.Cards.OfType<PetalVow>().Count();
            t.Proof(
                hpBefore - t.Me.CurrentHp == 6 && countAfter - countBefore == 1,
                $"blossom_vow EMBRACE_VOW expected=hp-6+PetalVow observed=hp:{hpBefore}->{t.Me.CurrentHp} cards:{countBefore}->{countAfter}");
            await t.ChooseEventOption("proceed");
        }, budgetSeconds: 45);

        plan.Event<HeartflutterMoment>("meixu_event_heartflutter_moment", async t =>
        {
            var portrait = NEventRoom.Instance?.Layout?.GetNodeOrNull<TextureRect>("%Portrait")?.Texture;
            var optKeys = string.Join(",", t.EventOptions().Select(o => o.TextKey));
            t.Proof(
                portrait != null
                && portrait.ResourcePath == HeartflutterMoment.ModPortraitPath
                && portrait.GetWidth() == 3440 && portrait.GetHeight() == 1613
                && t.EventOptions().Count == 2,
                $"heartflutter_moment setup expected=3440x1613+2opts observed={portrait?.ResourcePath}({portrait?.GetWidth()}x{portrait?.GetHeight()}) opts=[{optKeys}]");

            int goldBefore = t.Player.Gold;
            int countBefore = t.Player.Deck.Cards.OfType<HeartflutterEmbrace>().Count();
            await t.ChooseEventOption("ACCEPT_EMBRACE");
            await t.WaitUntil(() => t.Event.IsFinished, "HeartflutterMoment did not finish after ACCEPT_EMBRACE");
            int countAfter = t.Player.Deck.Cards.OfType<HeartflutterEmbrace>().Count();
            t.Proof(
                goldBefore - t.Player.Gold == 50 && countAfter - countBefore == 1,
                $"heartflutter_moment ACCEPT_EMBRACE expected=gold-50+HeartflutterEmbrace observed=gold:{goldBefore}->{t.Player.Gold} cards:{countBefore}->{countAfter}");
            await t.ChooseEventOption("proceed");
        }, budgetSeconds: 45);

        plan.Event<BunnyEarPrank>("meixu_event_bunny_ear_prank", async t =>
        {
            var portrait = NEventRoom.Instance?.Layout?.GetNodeOrNull<TextureRect>("%Portrait")?.Texture;
            var optKeys = string.Join(",", t.EventOptions().Select(o => o.TextKey));
            t.Proof(
                portrait != null
                && portrait.ResourcePath == BunnyEarPrank.ModPortraitPath
                && portrait.GetWidth() == 3440 && portrait.GetHeight() == 1613
                && t.EventOptions().Count == 2,
                $"bunny_ear_prank setup expected=3440x1613+2opts observed={portrait?.ResourcePath}({portrait?.GetWidth()}x{portrait?.GetHeight()}) opts=[{optKeys}]");

            int hpBefore = t.Me.CurrentHp;
            int countBefore = t.Player.Deck.Cards.OfType<BunnyEarMischief>().Count();
            await t.ChooseEventOption("SNAP_BACK");
            await t.WaitUntil(() => t.Event.IsFinished, "BunnyEarPrank did not finish after SNAP_BACK");
            int countAfter = t.Player.Deck.Cards.OfType<BunnyEarMischief>().Count();
            t.Proof(
                hpBefore - t.Me.CurrentHp == 5 && countAfter - countBefore == 1,
                $"bunny_ear_prank SNAP_BACK expected=hp-5+BunnyEarMischief observed=hp:{hpBefore}->{t.Me.CurrentHp} cards:{countBefore}->{countAfter}");
            await t.ChooseEventOption("proceed");
        }, budgetSeconds: 45);

        plan.Event<CheekPinchTease>("meixu_event_cheek_pinch_tease", async t =>
        {
            var portrait = NEventRoom.Instance?.Layout?.GetNodeOrNull<TextureRect>("%Portrait")?.Texture;
            var optKeys = string.Join(",", t.EventOptions().Select(o => o.TextKey));
            t.Proof(
                portrait != null
                && portrait.ResourcePath == CheekPinchTease.ModPortraitPath
                && portrait.GetWidth() == 3440 && portrait.GetHeight() == 1613
                && t.EventOptions().Count == 2,
                $"cheek_pinch_tease setup expected=3440x1613+2opts observed={portrait?.ResourcePath}({portrait?.GetWidth()}x{portrait?.GetHeight()}) opts=[{optKeys}]");

            await t.Do(p => PlayerCmd.GainGold(50m, p), "ensure gold for cheek_pinch_tease");
            int goldBefore = t.Player.Gold;
            int countBefore = t.Player.Deck.Cards.OfType<CheekPinchSmile>().Count();
            await t.ChooseEventOption("POKE_CHEEKS");
            await t.WaitUntil(() => t.Event.IsFinished, "CheekPinchTease did not finish after POKE_CHEEKS");
            int countAfter = t.Player.Deck.Cards.OfType<CheekPinchSmile>().Count();
            t.Proof(
                goldBefore - t.Player.Gold == 40 && countAfter - countBefore == 1,
                $"cheek_pinch_tease POKE_CHEEKS expected=gold-40+CheekPinchSmile observed=gold:{goldBefore}->{t.Player.Gold} cards:{countBefore}->{countAfter}");
            await t.ChooseEventOption("proceed");
        }, budgetSeconds: 45);

        plan.Combat("meixu_event_cards_combat", async t =>
        {
            await ClearHandToDrawAsync(t);
            await t.Do(async p =>
            {
                await PlayerCmd.SetEnergy(4, p);
                await CreatureCmd.SetMaxHp(t.Enemy, 200m);
                await CreatureCmd.SetCurrentHp(t.Enemy, 200m);
            }, "prep event cards combat");

            // 1. PetalVow (0 cost Retain Exhaust Skill)
            int energyBefore = t.Combat.Energy;
            int drawnBefore = t.Trail.Drawn.Count;
            var vow = await t.AddToHand<PetalVow>();
            await t.Play(vow);
            var runesAfterVow = MeixuGrimoire.GetRunes(t.Player);
            t.Proof(
                vow.Pile?.Type == PileType.Exhaust
                && MeixuArcana.Get(t.Player) == 5
                && runesAfterVow.SequenceEqual(new[] { MeixuRune.Rose, MeixuRune.Gleam })
                && t.Combat.Energy == energyBefore + 1
                && t.Trail.Drawn.Count - drawnBefore == 2,
                $"petal_vow expected=exhaust arc:5 [Rose,Gleam] energy:+1 draw:+2 observed=pile:{vow.Pile?.Type} arc:{MeixuArcana.Get(t.Player)} runes:[{string.Join(",", runesAfterVow)}] energy:{energyBefore}->{t.Combat.Energy} draw:+{t.Trail.Drawn.Count - drawnBefore}");

            // 2. HeartflutterEmbrace (1 cost Event Power)
            await t.Play<HeartflutterEmbrace>();
            t.Proof(
                t.PowerAmount<HeartflutterEmbracePower>(t.Me) == 3,
                $"heartflutter_embrace expected=power:3 observed={t.PowerAmount<HeartflutterEmbracePower>(t.Me)}");

            // 3. BunnyEarMischief (1 cost Event Attack: 7x2 + 2 Weak + 2 Vuln + RoseBlade + RoseNote)
            int hpBeforeMischief = t.Enemy.CurrentHp;
            await t.Play<BunnyEarMischief>(t.Enemy);
            var handAfterMischief = PileType.Hand.GetPile(t.Player).Cards;
            var genBlade = handAfterMischief.OfType<RoseBlade>().LastOrDefault();
            var genNote = handAfterMischief.OfType<RoseNote>().LastOrDefault();
            t.Proof(
                hpBeforeMischief - t.Enemy.CurrentHp == 14
                && t.PowerAmount<WeakPower>(t.Enemy) == 2
                && t.PowerAmount<VulnerablePower>(t.Enemy) == 2
                && genBlade != null
                && genNote != null,
                $"bunny_ear_mischief expected=dmg:14 weak:2 vuln:2 blade+note observed=dmg:{hpBeforeMischief - t.Enemy.CurrentHp} weak:{t.PowerAmount<WeakPower>(t.Enemy)} vuln:{t.PowerAmount<VulnerablePower>(t.Enemy)} blade:{genBlade != null} note:{genNote != null}");

            // 4. Play 0-cost RoseBlade to trigger HeartflutterEmbracePower (+3 Block, +1 Arcana)
            int blkBeforeProc = t.Me.Block;
            int arcBeforeProc = MeixuArcana.Get(t.Player);
            await t.Play(genBlade!, t.Enemy);
            t.Proof(
                t.Me.Block >= blkBeforeProc + 3 && MeixuArcana.Get(t.Player) == arcBeforeProc + 1,
                $"heartflutter_proc expected=blk:+3 arc:+1 observed=blk:{blkBeforeProc}->{t.Me.Block} arc:{arcBeforeProc}->{MeixuArcana.Get(t.Player)}");

            // 5. CheekPinchSmile (1 cost Event Skill): Grimoire has [Rose, Gleam] -> inscribes Aether (3/3) -> compiles Upgraded 0-Arcana WovenSpell!
            int blkBeforeSmile = t.Me.Block;
            await t.Play<CheekPinchSmile>();
            var smileWoven = PileType.Hand.GetPile(t.Player).Cards.OfType<WovenSpell>().LastOrDefault();
            await t.Do(p => MeixuArcana.SpendAllAsync(p), "zero arcana to prove CheekPinchSmile WovenSpell is free");
            bool smileFreeOk = smileWoven != null && smileWoven.IsUpgraded && smileWoven.CanPlay();
            t.Proof(
                t.Me.Block >= blkBeforeSmile + 11 && smileFreeOk,
                $"cheek_pinch_smile expected=blk+11+upgraded free WovenSpell observed=blk:{blkBeforeSmile}->{t.Me.Block} woven:{smileWoven != null} upg:{smileWoven?.IsUpgraded} canPlayAt0:{smileWoven?.CanPlay()}");

            // 6. Verify in-wheel dual-page takeover (Plan A: Meixu 4-wedge page <-> Vanilla 8-wedge page)
            var wheel = NGame.Instance?.ReactionWheel;
            bool isAttached = wheel != null && MeixuReactionWheel.IsAttached;
            bool defaultMeixu = MeixuReactionWheel.IsMeixuPage;
            bool attachedOk = isAttached && defaultMeixu;
            string[] allWedgeNames = ["RightWedge", "DownRightWedge", "DownWedge", "DownLeftWedge", "LeftWedge", "UpLeftWedge", "UpWedge", "UpRightWedge"];
            bool meixuPageLayoutOk = wheel != null;
            if (wheel != null)
            {
                for (int w = 0; w < 8; w++)
                {
                    var wedge = wheel.GetNodeOrNull<Control>(allWedgeNames[w]);
                    var vIcon = wedge?.GetNodeOrNull<TextureRect>("TextureRect");
                    var mIcon = wedge?.GetNodeOrNull<TextureRect>("MeixuEmoteIcon");
                    bool cardinal = (w & 1) == 0;
                    if (wedge == null || wedge.Visible != cardinal || vIcon == null || vIcon.Visible != false)
                        meixuPageLayoutOk = false;
                    if (cardinal && (mIcon == null || !mIcon.Visible))
                        meixuPageLayoutOk = false;
                }
            }

            // Flip to Vanilla page and verify all 8 vanilla wedges & icons are restored untouched
            MeixuReactionWheel.TogglePage();
            bool vanillaPageLayoutOk = wheel != null && !MeixuReactionWheel.IsMeixuPage;
            if (wheel != null)
            {
                for (int w = 0; w < 8; w++)
                {
                    var wedge = wheel.GetNodeOrNull<Control>(allWedgeNames[w]);
                    var vIcon = wedge?.GetNodeOrNull<TextureRect>("TextureRect");
                    var mIcon = wedge?.GetNodeOrNull<TextureRect>("MeixuEmoteIcon");
                    if (wedge == null || !wedge.Visible || vIcon == null || !vIcon.Visible
                        || !(vIcon.Texture?.ResourcePath?.StartsWith("res://images/ui/emote/") ?? false))
                    {
                        vanillaPageLayoutOk = false;
                    }
                    if (mIcon != null && mIcon.Visible)
                        vanillaPageLayoutOk = false;
                }
            }

            // Flip back to Meixu page
            MeixuReactionWheel.TogglePage();
            t.Proof(
                attachedOk && meixuPageLayoutOk && vanillaPageLayoutOk && MeixuReactionWheel.IsMeixuPage,
                $"in_wheel_emotes expected=attached+defaultMeixu+meixu4+vanilla8+flipBack observed=attached:{isAttached} defMeixu:{defaultMeixu} meixu4:{meixuPageLayoutOk} vanilla8:{vanillaPageLayoutOk} backMeixu:{MeixuReactionWheel.IsMeixuPage}");

            // 7. Smoke-test spawning all 4 Meixu multiplayer chibi emotes on NReactionContainer (assert exact 96x96!)
            int spawnedEmotes = 0;
            if (NGame.Instance?.ReactionContainer is { } reactionContainer)
            {
                for (int i = 0; i < MeixuReactionWheel.EmotePaths.Length; i++)
                {
                    var node = MeixuReactionWheel.SpawnEmote(reactionContainer, i, new Vector2(540f + i * 130f, 380f));
                    if (node != null
                        && node.Texture?.ResourcePath == MeixuReactionWheel.EmotePaths[i]
                        && MathF.Abs(node.Size.X - 96f) < 1f
                        && MathF.Abs(node.Size.Y - 96f) < 1f)
                    {
                        spawnedEmotes++;
                    }
                }
            }
            t.Proof(spawnedEmotes == 4, $"meixu_emotes spawn expected=4(96x96) observed={spawnedEmotes}");

            await WaitCardVfxIdleAsync();
        }, budgetSeconds: 60, freshCombat: true);

        plan.RestSite("meixu_rest_site_anim_and_heal", async t =>
        {
            NRestSiteCharacter? meixuNode = null;
            await t.WaitUntil(() =>
            {
                meixuNode = NRestSiteRoom.Instance?.Characters.FirstOrDefault(c => c.Player?.Character is MeixuCharacter);
                var sparks = meixuNode?.GetNodeOrNull<Node2D>("ControlRoot/RigRoot/GrimoireSparks");
                return meixuNode != null && sparks != null && sparks.GetChildCount() == 7;
            }, "Meixu Rest Site animated rig did not finish attaching", 10);

            var bodySprite = meixuNode!.GetNodeOrNull<Sprite2D>("ControlRoot/RigRoot/BodyPivot/BodySprite");
            var famSprite = meixuNode.GetNodeOrNull<Sprite2D>("ControlRoot/RigRoot/FamiliarPivot/FamiliarSprite");
            var logShadow = meixuNode.GetNodeOrNull<Sprite2D>("ControlRoot/RigRoot/LogShadow");
            var sparkHolder = meixuNode.GetNodeOrNull<Node2D>("ControlRoot/RigRoot/GrimoireSparks");
            t.Proof(
                bodySprite?.Material is ShaderMaterial
                && famSprite?.Material is ShaderMaterial
                && logShadow != null
                && sparkHolder?.GetChildCount() == 7,
                $"rest site rig expected=bodyMat+famMat+shadow+7sparks observed=bodyMat:{bodySprite?.Material is ShaderMaterial} famMat:{famSprite?.Material is ShaderMaterial} shadow:{logShadow != null} sparks:{sparkHolder?.GetChildCount()}");

            var heal = t.RestSiteOptions().FirstOrDefault(o =>
                o.IsEnabled
                && (o.OptionId.Contains("HEAL", StringComparison.OrdinalIgnoreCase)
                    || o.OptionId.Contains("REST", StringComparison.OrdinalIgnoreCase)));
            t.Proof(heal != null,
                $"rest site heal option expected=enabled observed={string.Join(",", t.RestSiteOptions().Select(o => $"{o.OptionId}({o.IsEnabled})"))}");

            int hpBefore = t.Me.CurrentHp;
            await t.ChooseRestSiteOption(heal!.OptionId);
            t.Proof(t.Me.CurrentHp > hpBefore,
                $"rest site heal expected=hp>{hpBefore} observed={t.Me.CurrentHp}");
        }, budgetSeconds: 45, beforeEnter: t =>
            t.Do(p => CreatureCmd.SetCurrentHp(p.Creature, Math.Max(1m, p.Creature.MaxHp - 20m)), "wound for rest site"));

        bool prevSpinePref = false;
        plan.Combat("meixu_spine_and_rose_death", async t =>
        {
            if (Engine.GetMainLoop() is not SceneTree tree)
                throw new InvalidOperationException("No SceneTree available");

            try
            {
                // 1. Verify Spine skeleton rig is active in combat
                var meixuNode = NCombatRoom.Instance?.GetCreatureNode(t.Me);
                bool hasSpine = meixuNode is { HasSpineAnimation: true } && meixuNode.Visuals?.SpineBody is not null;
                bool lifecycleBound = meixuNode?.GetNodeOrNull("MeixuCreatureLifecycleVfx")?.HasMeta("meixu_creature_bound") == true;
                t.Proof(hasSpine && lifecycleBound,
                    $"spine combat rig expected=HasSpineAnimation+SpineBody+LifecycleBound observed=hasSpine:{hasSpine} lifecycleBound:{lifecycleBound} pref:{MeixuBgSwitcher.UseSpineCombatModel}");

                for (int i = 0; i < 25; i++)
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

                // 2. Trigger CastUltimate (levitation animation)
                MeixuSpineVisuals.TryTriggerSpecialAnim(t.Player, MeixuSpineVisuals.CastUltimateTrigger);
                await tree.ToSignal(tree.CreateTimer(0.55), SceneTreeTimer.SignalName.Timeout);
                await tree.ToSignal(tree.CreateTimer(1.25), SceneTreeTimer.SignalName.Timeout);

                // 3. Trigger Rose Petal Dissolution Death VFX + Dead animation
                meixuNode!.SetAnimationTrigger("Dead");
                MeixuDeathRoseVfx.Play(meixuNode, instantSettled: false);
                await tree.ToSignal(tree.CreateTimer(0.55), SceneTreeTimer.SignalName.Timeout);
                bool activeMid = MeixuDeathRoseVfx.IsActiveOn(meixuNode);

                // Wait for body to dissolve completely and petals to settle onto the battlefield floor
                await tree.ToSignal(tree.CreateTimer(1.95), SceneTreeTimer.SignalName.Timeout);
                bool bodyHidden = meixuNode.Visuals?.Body is { Visible: false };
                int landed = MeixuDeathRoseVfx.CountLandedPetals(meixuNode);
                t.Proof(activeMid && bodyHidden && landed >= 80,
                    $"death rose vfx expected=activeMid+bodyHidden+landed>=80 observed=activeMid:{activeMid} bodyHidden:{bodyHidden} landed:{landed}");

                // 4. Verify multiplayer Revive smoothly reverses the rose-petal dissolve and restores Meixu
                MeixuDeathRoseVfx.ReverseForRevive(meixuNode);
                meixuNode.SetAnimationTrigger("Revive");
                await tree.ToSignal(tree.CreateTimer(0.75), SceneTreeTimer.SignalName.Timeout);
                bool bodyRestored = meixuNode.Visuals?.Body is { Visible: true } && !MeixuDeathRoseVfx.IsActiveOn(meixuNode);
                t.Proof(bodyRestored,
                    $"revive reversal expected=bodyVisible+vfxCleared observed=bodyVisible:{meixuNode.Visuals?.Body?.Visible} vfxActive:{MeixuDeathRoseVfx.IsActiveOn(meixuNode)}");

                // 5. Verify BGM settings toggle logic & RitsuLib ModSettings page registration
                bool origCombatBgm = MeixuAudio.PlayCombatBgm;
                bool origBossMute = MeixuAudio.MuteDuringBossCombat;
                bool origNonCombatBgm = MeixuAudio.PlayNonCombatRunBgm;
                try
                {
                    bool pageRegistered = STS2RitsuLib.Settings.ModSettingsRegistry.TryGetPage(
                        MainFile.ModId, "meixu_audio_settings", out _);
                    MeixuAudio.SetPlayCombatBgm(false);
                    MeixuAudio.SetPlayNonCombatRunBgm(true);
                    bool combatOffOk = !MeixuAudio.ShouldPlayDuringRun(inCombat: true, isBossCombat: false)
                        && !MeixuAudio.ShouldPlayDuringRun(inCombat: true, isBossCombat: true)
                        && MeixuAudio.ShouldPlayDuringRun(inCombat: false, isBossCombat: false);

                    MeixuAudio.SetPlayCombatBgm(true);
                    MeixuAudio.SetMuteDuringBossCombat(true);
                    bool bossMuteOk = MeixuAudio.ShouldPlayDuringRun(inCombat: true, isBossCombat: false)
                        && !MeixuAudio.ShouldPlayDuringRun(inCombat: true, isBossCombat: true);

                    t.Proof(pageRegistered && combatOffOk && bossMuteOk,
                        $"bgm settings expected=page+combatOff+bossMute observed=page:{pageRegistered} combatOff:{combatOffOk} bossMute:{bossMuteOk}");
                }
                finally
                {
                    MeixuAudio.SetPlayCombatBgm(origCombatBgm);
                    MeixuAudio.SetMuteDuringBossCombat(origBossMute);
                    MeixuAudio.SetPlayNonCombatRunBgm(origNonCombatBgm);
                }

                await WaitCardVfxIdleAsync();
            }
            finally
            {
                MeixuBgSwitcher.SetCombatModelPreference(prevSpinePref);
            }
        }, budgetSeconds: 60, freshCombat: true, beforeCombat: _ =>
        {
            prevSpinePref = MeixuBgSwitcher.UseSpineCombatModel;
            MeixuBgSwitcher.SetCombatModelPreference(true);
            return Task.CompletedTask;
        });
    }

    private static bool IsSpineTestRequested()
    {
        foreach (string arg in System.Environment.GetCommandLineArgs())
        {
            if (arg.Contains("meixu_spine_and_rose_death", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static void RegisterMainMenuNavGuard()
    {
        if (_navGuardRegistered || CommandLineHelper.HasArg("t2coop"))
            return;
        _navGuardRegistered = true;

        ModNodeAttachmentRegistry.For(MainFile.ModId)
            .RegisterReadyChild<NSingleplayerSubmenu, Node>(
                "meixu_selftest_sp_bridge",
                _ => new Node(),
                BindSingleplayerBridge,
                new NodeAttachmentOptions
                {
                    Name = "MeixuSelfTestSingleplayerBridge",
                    Order = 90,
                    DuplicatePolicy = NodeAttachmentDuplicatePolicy.ReuseExistingByName,
                    SetupTiming = NodeAttachmentSetupTiming.AfterAdd,
                });
    }

    private static void BindSingleplayerBridge(NSingleplayerSubmenu submenu, Node hook)
    {
        if (hook.HasMeta("meixu_sp_bridge_bound"))
            return;
        hook.SetMeta("meixu_sp_bridge_bound", true);

        _ = ClickStandardWhenReadyAsync(submenu);
    }

    private static async Task ClickStandardWhenReadyAsync(NSingleplayerSubmenu submenu)
    {
        try
        {
            for (int i = 0; i < 40; i++)
            {
                if (!GodotObject.IsInstanceValid(submenu) || !submenu.IsInsideTree() || RunManager.Instance.IsInProgress)
                    return;
                if (submenu.GetParent()?.GetNodeOrNull<Control>("CharacterSelectScreen") is { Visible: true })
                    return;

                var standard = submenu.GetNodeOrNull<NButton>("ButtonContainer/StandardButton");
                if (submenu.Visible && standard is { Visible: true, IsEnabled: true })
                {
                    SelfTestKit.Log("nav-bridge(0.115): clicking SingleplayerSubmenu/ButtonContainer/StandardButton");
                    await UiHelper.Click(standard);
                    return;
                }

                await submenu.ToSignal(submenu.GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
            }
        }
        catch (Exception ex)
        {
            SelfTestKit.Log($"nav-bridge(0.115) note: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static bool HasPendingCardVfx(Node? root)
    {
        if (root is null || !GodotObject.IsInstanceValid(root))
            return false;

        foreach (Node child in root.GetChildren())
        {
            if (!GodotObject.IsInstanceValid(child) || child.IsQueuedForDeletion())
                continue;

            if (child is NCardExhaustVfx or NCardExhaustQuickVfx or NCardFlyVfx or NCardFlyPowerVfx)
                return true;

            if (HasPendingCardVfx(child))
                return true;
        }

        return false;
    }

    private static async Task WaitCardVfxIdleAsync(double maxSeconds = 5.0)
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
            return;

        for (int i = 0; i < 2; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        ulong deadline = Time.GetTicksMsec() + (ulong)(maxSeconds * 1000.0);
        while (NCombatRoom.Instance is { } room
            && GodotObject.IsInstanceValid(room)
            && HasPendingCardVfx(room)
            && Time.GetTicksMsec() < deadline)
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }

        for (int i = 0; i < 3; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }

    private static void RemoveHolderAndFreeOwnedCard(
        MegaCrit.Sts2.Core.Nodes.Combat.NPlayerHand handUi,
        MegaCrit.Sts2.Core.Nodes.Cards.Holders.NCardHolder holder)
    {
        var cardNode = holder.CardNode;
        bool ownsCardNode = cardNode is not null
            && GodotObject.IsInstanceValid(cardNode)
            && cardNode.GetParent() == holder;
        handUi.RemoveCardHolder(holder);
        if (ownsCardNode)
            cardNode!.QueueFreeSafely();
    }

    private static Task ClearHandToDrawAsync(SelfTestRun t) =>
        t.Do(async owner =>
        {
            var handUi = NCombatRoom.Instance?.Ui?.Hand;
            foreach (var card in PileType.Hand.GetPile(owner).Cards.ToList())
            {
                await CardPileCmd.Add(card, PileType.Draw, skipVisuals: true);
                if (handUi?.GetCardHolder(card) is { } holder)
                    RemoveHolderAndFreeOwnedCard(handUi, holder);
            }
            if (handUi is not null && GodotObject.IsInstanceValid(handUi))
            {
                foreach (var card in PileType.Draw.GetPile(owner).Cards
                    .Concat(PileType.Discard.GetPile(owner).Cards)
                    .Concat(PileType.Exhaust.GetPile(owner).Cards).ToList())
                {
                    if (handUi.GetCardHolder(card) is { } stale)
                        RemoveHolderAndFreeOwnedCard(handUi, stale);
                }
            }
        }, "clear hand to draw");

    private static int TotalEnemyHp(SelfTestRun t) =>
        t.Enemies.Sum(e => e.CurrentHp);
}
