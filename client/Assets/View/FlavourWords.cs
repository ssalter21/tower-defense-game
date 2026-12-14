using System.Collections.Generic;
using Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace View
{
    public static class FlavourWords
    {
        public const int MostCharacters = 52;

        private static readonly Dictionary<int, string> Lines = new Dictionary<int, string>
        {
            { 3, "Steady bowman with a decent reach" },
            { 14, "An archer who reaches further" },
            { 31, "Covers half the island, one heavy shot at a time" },
            { 4, "Slow, costly caster whose blasts catch groups" },
            { 26, "A mage who casts faster" },
            { 27, "Blasts that strip the armour from all they catch" },
            { 11, "Cheap, quick blade for the roadside" },
            { 15, "A soldier who strikes faster" },
            { 16, "Holds the road and slows all who pass" },
            { 17, "Slow, heavy swings up close" },
            { 18, "A barbarian who hits far harder" },
            { 19, "Heavy swings that strike everything around" },
            { 20, "Holy blade up close, magic where steel fails" },
            { 21, "A paladin who smites harder" },
            { 22, "Spurs the towers beside it to strike faster" },
            { 23, "Holy bolts from a safe distance" },
            { 24, "A cleric who reaches further" },
            { 25, "Hallowed ground that softens armour" },
            { 28, "Unhurried nature magic with a good reach" },
            { 29, "A druid who reaches further" },
            { 30, "Roots that slow every enemy on the island" },
            { 32, "A flurry of light knives at short range" },
            { 33, "A rogue who throws faster" },
            { 34, "Knives for three enemies at once" },
            { 35, "Slow, heavy bolts from far back" },
            { 36, "An engineer who reaches further" },
            { 37, "Shells that burst among groups" },
            { 1, "Cheap, plain foot soldier" },
            { 2, "Cheap and quick" },
            { 46, "Frail but very fast" },
            { 47, "Plods along until struck, then turns" },
            { 44, "Fragile caster that toughens those around it" },
            { 12, "Sturdy walker in light armour" },
            { 48, "Fast and fairly tough" },
            { 7, "Caster that hurries its allies along" },
            { 38, "Shields its allies and raises the dead as it walks" },
            { 43, "Fast, with a shield to break first" },
            { 49, "Slow and shielded, pays well when stopped" },
            { 45, "Mid-sized brute with a thick hide" },
            { 13, "Slow and well armoured" },
            { 41, "Slow giant that chills nearby towers" },
            { 40, "The heaviest armour on the road" },
            { 42, "Enormous and slow, no armour at all" },
            { 39, "Huge, slow and plated" },
        };

        public static string Of(UnitType type) =>
            type is null ? string.Empty : Of(type.Id);

        public static string Of(int id) =>
            Lines.TryGetValue(id, out string line) ? line : string.Empty;

        public static Label Line(string words)
        {
            Label line = ChromeTheme.Label(words, TextRole.Small, "Flavour");
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.color = ChromeTheme.Palette.TextMuted;
            line.style.unityFontStyleAndWeight = FontStyle.Normal;
            line.style.marginTop = ChromeTheme.Space.S;
            return line;
        }
    }
}
