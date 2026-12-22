using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Cards;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class GrandGrimoirePower : ModPowerTemplate
{
    private int _copiesThisTurn;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/grand_grimoire.png",
        BigIconPath: "res://Meixu/images/powers/big/grand_grimoire.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromCard<WovenSpell>()];

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner.Player)
            _copiesThisTurn = 0;
        return Task.CompletedTask;
    }

    internal async Task TryDuplicateWovenAsync(WovenSpell original)
    {
        if (Amount <= 0 || _copiesThisTurn >= Amount
            || Owner.Player is not { } player
            || Owner.CombatState is not { } combat)
        {
            return;
        }

        _copiesThisTurn++;
        Flash();
        MeixuVfx.PlayGrandGrimoireProc(player);
        bool doubleStats = Owner.GetPower<AstralGrimoirePower>() is { Amount: > 0 };
        var echo = combat.CreateCard<WovenSpell>(player);
        echo.Configure(original.SnapshotRunes.ToArray(), doubleStats);
        echo.SetToFreeThisTurn();
        echo.SetFreeArcana();
        await CardPileCmd.AddGeneratedCardToCombat(
            echo, PileType.Hand, player, CardPilePosition.Bottom);
    }
}
