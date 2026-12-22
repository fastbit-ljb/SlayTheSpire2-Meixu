using System.Threading.Tasks;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class MoonlitCadencePower : ModPowerTemplate
{
    private int _drawsThisTurn;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/moonlit_cadence.png",
        BigIconPath: "res://Meixu/images/powers/big/moonlit_cadence.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner.Player)
            _drawsThisTurn = 0;
        return Task.CompletedTask;
    }

    internal async Task TriggerOnCompileAsync(PlayerChoiceContext? choiceContext)
    {
        if (Amount <= 0 || Owner.Player is not { } player)
            return;

        Flash();
        MeixuVfx.PlayMoonlitCadenceProc(player);
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        if (_drawsThisTurn < 2)
        {
            _drawsThisTurn++;
            await CardPileCmd.Draw(choiceContext ?? new BlockingPlayerChoiceContext(), 1m, player);
        }
    }
}
