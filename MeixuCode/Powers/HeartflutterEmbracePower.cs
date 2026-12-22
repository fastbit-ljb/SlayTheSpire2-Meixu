using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

/// <summary>
/// Event Power granted by Heartflutter Embrace (心动拥怀).
/// Whenever you play a 0-cost card, gain Block equal to stack amount and 1 Arcana (up to 3 times per turn).
/// </summary>
public sealed class HeartflutterEmbracePower : ModPowerTemplate
{
    public const int MaxProcsPerTurn = 3;

    private int _procsThisTurn;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/heartflutter_embrace.png",
        BigIconPath: "res://Meixu/images/powers/big/heartflutter_embrace.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _procsThisTurn = 0;
    }

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner.Player)
            _procsThisTurn = 0;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Amount <= 0
            || cardPlay.Player != Owner.Player
            || cardPlay.Resources.EnergyValue != 0
            || _procsThisTurn >= MaxProcsPerTurn)
        {
            return;
        }

        _procsThisTurn++;
        Flash();
        MeixuVfx.PlayHeartflutterEmbraceProc(cardPlay.Player);
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        await MeixuArcana.Gain(cardPlay.Player, 1, this);
    }
}
