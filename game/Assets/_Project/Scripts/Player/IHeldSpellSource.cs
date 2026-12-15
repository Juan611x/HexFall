using System;
using HexFall.Player.Spells;

namespace HexFall.Player
{
    // Tells when the spell a player holds changes. Lets plain-C# consumers (tutorial translators) follow
    // the held spell without depending on the PlayerCombat MonoBehaviour.
    public interface IHeldSpellSource
    {
        // Raised with the new spell each time the held spell changes to a different one.
        event Action<SpellDefinition> SpellChanged;
    }
}
