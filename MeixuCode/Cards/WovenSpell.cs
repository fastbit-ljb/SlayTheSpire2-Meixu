using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Combat.SecondaryResources;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

public sealed class WovenSpell : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/woven_spell.png",
    };

    public const string ArcanaUseId = "meixu.woven_spell.arcana";
    public const int ArcanaCost = 2;

    private MeixuRune[] _snapshotRunes = [];
    private bool _freeArcana;

    public IReadOnlyList<MeixuRune> SnapshotRunes => _snapshotRunes;
    public int ConfiguredDamage => base.DynamicVars.Damage.IntValue;
    public int ConfiguredBlock => base.DynamicVars.Block.IntValue;

    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new DamageVar(8m, ValueProp.Move),
            new BlockVar(6m, ValueProp.Move),
        };

    public WovenSpell()
        : base(0, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy)
    {
        EnsureArcanaCost();
    }

    public void SetFreeArcana()
    {
        _freeArcana = true;
        this.SecondaryResourceUses().Clear(ArcanaUseId);
    }

    public void Configure(MeixuRune[] snapshot, bool doubleStats = false)
    {
        _snapshotRunes = (MeixuRune[])snapshot.Clone();
        var (damage, block) = MeixuGrimoire.ComputeSpellStats(_snapshotRunes);
        if (doubleStats)
        {
            damage *= 2;
            block *= 2;
        }
        base.DynamicVars.Damage.BaseValue = damage;
        base.DynamicVars.Block.BaseValue = block;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _snapshotRunes = (MeixuRune[])_snapshotRunes.Clone();
        EnsureArcanaCost();
    }

    private void EnsureArcanaCost()
    {
        if (_freeArcana)
            this.SecondaryResourceUses().Clear(ArcanaUseId);
        else
            this.SecondaryResourceUses().Require(ArcanaUseId, MeixuArcana.Id, ArcanaCost);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, nameof(cardPlay.Target));
        MeixuVfx.PlayWovenSpellRelease(base.Owner, cardPlay.Target, _snapshotRunes);

        if (base.DynamicVars.Damage.BaseValue > 0m)
        {
            await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_starry_impact")
                .Execute(choiceContext);
        }

        if (base.DynamicVars.Block.BaseValue > 0m)
        {
            await CreatureCmd.GainBlock(base.Owner.Creature, base.DynamicVars.Block, cardPlay);
        }

        MainFile.Logger.Info(
            $"[T2MOD-SELFTEST] WovenSpell played: dmg={base.DynamicVars.Damage.BaseValue} blk={base.DynamicVars.Block.BaseValue} runes={string.Join("-", _snapshotRunes)}");
    }

    protected override void OnUpgrade()
    {
        base.DynamicVars.Damage.UpgradeValueBy(4m);
        base.DynamicVars.Block.UpgradeValueBy(4m);
    }
}
