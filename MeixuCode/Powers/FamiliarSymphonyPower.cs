using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2RitsuLib.Scaffolding.Content;

namespace Meixu.Powers;

public sealed class FamiliarSymphonyPower : ModPowerTemplate
{
    private static readonly MeixuRune[] AllRunes = [MeixuRune.Rose, MeixuRune.Gleam, MeixuRune.Aether];
    private int _zeroCostCount;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: "res://Meixu/images/powers/familiar_symphony.png",
        BigIconPath: "res://Meixu/images/powers/big/familiar_symphony.png");

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Amount <= 0 || cardPlay.Player != Owner.Player || cardPlay.Resources.EnergyValue != 0)
            return;

        _zeroCostCount++;
        if (_zeroCostCount < 3)
            return;

        _zeroCostCount = 0;
        Flash();
        MeixuVfx.PlayFamiliarSymphonyProc(cardPlay.Player);
        await PlayerCmd.GainEnergy(Amount, cardPlay.Player);
        await CardPileCmd.Draw(choiceContext, 1m, cardPlay.Player);

        if (!MeixuGrimoire.IsFull(cardPlay.Player))
        {
            var present = MeixuGrimoire.GetRunes(cardPlay.Player);
            List<MeixuRune> missing = AllRunes.Where(r => !present.Contains(r)).ToList();
            IReadOnlyList<MeixuRune> candidates = missing.Count > 0 ? missing : AllRunes;
            int idx = cardPlay.Player.RunState.Rng.CombatCardSelection.NextInt(candidates.Count);
            await MeixuGrimoire.TryInscribeAsync(cardPlay.Player, candidates[idx], this, choiceContext);
        }
    }
}
