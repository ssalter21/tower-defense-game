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
            { 14, "Slower, harder shots from much further back" },
            { 31, "Covers half the island, one heavy shot at a time" },
            { 4, "Slow, costly caster for crowded roads" },
            { 26, "A mage who casts faster" },
            { 27, "Spellwork that picks armour apart" },
            { 11, "Cheap, quick blade for the roadside" },
            { 15, "A soldier who strikes faster" },
            { 16, "A wall of shields planted on the road" },
            { 17, "Slow, heavy swings up close" },
            { 18, "A barbarian who hits far harder" },
            { 19, "Heavy swings in a wide arc" },
            { 20, "A modest blade that belongs among other towers" },
            { 21, "A paladin with a stronger presence" },
            { 22, "The heart of a tight cluster of towers" },
            { 23, "Holy bolts from a safe distance" },
            { 24, "A cleric who reaches further" },
            { 25, "A patient caster on hallowed ground" },
            { 28, "Unhurried thorns with a good reach" },
            { 29, "A druid who reaches further" },
            { 30, "Roots spread under the whole island" },
            { 32, "A flurry of light knives at short range" },
            { 33, "A rogue who throws faster" },
            { 34, "A cutthroat with a hand full of blades" },
            { 35, "Slow, heavy bolts from far back" },
            { 36, "An engineer who reaches further" },
            { 37, "Lobbed shells from far back" },
            { 50, "Thorns that tangle a whole pack" },
            { 51, "Three arrows that leave a mark" },
            { 52, "A flare that spurs the towers where it lands" },
            { 1, "Cheap, plain foot soldier" },
            { 2, "Cheap and quick" },
            { 46, "Frail, very fast and hard to pin down" },
            { 47, "Plods along until struck, then turns" },
            { 44, "Fragile caster in the middle of the pack" },
            { 12, "Sturdy walker in light armour" },
            { 48, "Fast and fairly tough" },
            { 7, "Caster that keeps the pack moving" },
            { 38, "Frail caster that never walks alone" },
            { 43, "Fast, with a shield to break first" },
            { 49, "Slow and shielded, pays well when stopped" },
            { 45, "Mid-sized brute that will not be held back" },
            { 13, "Slow and well armoured" },
            { 41, "Slow giant wrapped in cold" },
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
