using System.Collections.Generic;
using System.Threading.Tasks;
using Meixu.Powers;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Cards;

/// <summary>
/// Event Card #2: Heartflutter Embrace (心动拥怀), obtained from HeartflutterMoment.
/// 1(->0)-cost Event Power: whenever you play a 0-cost card, gain 3(4) Block and 1 Arcana (up to 3x/turn).
/// </summary>
public sealed class HeartflutterEmbrace : ModCardTemplate
{
    public override CardAssetProfile AssetProfile => new()
    {
        PortraitPath = "res://Meixu/images/card_portraits/heartflutter_embrace.png",
    };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new PowerVar<HeartflutterEmbracePower>(3m),
        };

    public HeartflutterEmbrace()
        : base(1, CardType.Power, CardRarity.Event, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MeixuVfx.PlayHeartflutterEmbraceCast(base.Owner);
        await PowerCmd.Apply<HeartflutterEmbracePower>(
            choiceContext,
            base.Owner.Creature,
            base.DynamicVars["HeartflutterEmbracePower"].BaseValue,
            base.Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        base.EnergyCost.UpgradeBy(-1);
        base.DynamicVars["HeartflutterEmbracePower"].UpgradeValueBy(1m);
    }
}
