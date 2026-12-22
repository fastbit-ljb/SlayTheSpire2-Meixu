using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Meixu.Mechanics;
using Meixu.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace Meixu.Hextech;

/// <summary>
/// Silver Meixu Hextech Rune: Prologue Bookmark (序章书签).
/// At the start of each combat, inscribe 1 Rose Rune and 1 Gleam Rune into your Grimoire.
/// </summary>
public sealed class MeixuHexBookmark : MeixuHextechRuneBase
{
    protected override string IconSlug => "hextech_prologue_bookmark";

    public override async Task AfterSideTurnStart(
        CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (Owner.PlayerCombatState is not { } combat
            || !participants.Contains(Owner.Creature)
            || combat.TurnNumber > 1)
        {
            return;
        }

        Flash();
        MeixuVfx.PlayRelicPulse(Owner, MeixuVfx.MagicElement.Rose);
        await MeixuGrimoire.TryInscribeAsync(Owner, MeixuRune.Rose, this);
        await MeixuGrimoire.TryInscribeAsync(Owner, MeixuRune.Gleam, this);
    }
}
