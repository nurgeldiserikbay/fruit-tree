using System;
using System.Globalization;
using UnityEngine;

namespace FruitTree
{
    public enum MomentKind { Rainbow, Hedgehog, FallingStar, Owl }

    /// <summary>
    /// The observation diary: which rare moments the player has met, when first
    /// and how often. Nothing expires and nothing is asked of the player; an
    /// unseen page only hints at when to look.
    /// </summary>
    public static class MomentDiary
    {
        public static readonly MomentKind[] All =
            { MomentKind.Rainbow, MomentKind.Hedgehog, MomentKind.FallingStar, MomentKind.Owl };

        private const string Prefix = "FruitTree.Diary.";

        public static string Title(MomentKind kind)
        {
            switch (kind)
            {
                case MomentKind.Rainbow: return "Rainbow";
                case MomentKind.Hedgehog: return "Hedgehog";
                case MomentKind.FallingStar: return "Falling star";
                default: return "Owl";
            }
        }

        public static string Story(MomentKind kind)
        {
            switch (kind)
            {
                case MomentKind.Rainbow: return "Colours over the orchard as the rain stopped.";
                case MomentKind.Hedgehog: return "A hedgehog shuffled past the trunk.";
                case MomentKind.FallingStar: return "A star fell across the night sky.";
                default: return "An owl called somewhere in the dark.";
            }
        }

        /// <summary>When to look, shown on a page not filled yet.</summary>
        public static string Hint(MomentKind kind)
        {
            switch (kind)
            {
                case MomentKind.Rainbow: return "after rain, while the sun is out";
                case MomentKind.Hedgehog: return "at dusk, at night or at first light";
                case MomentKind.FallingStar: return "on a clear night";
                default: return "on a quiet night, listen";
            }
        }

        public static int Count(MomentKind kind) => PlayerPrefs.GetInt(Prefix + kind + ".Count", 0);

        /// <summary>The day it was first seen, or null.</summary>
        public static DateTime? FirstSeen(MomentKind kind)
        {
            string saved = PlayerPrefs.GetString(Prefix + kind + ".First", "");
            return DateTime.TryParseExact(saved, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime day) ? day : (DateTime?)null;
        }

        /// <summary>Writes one sighting down; true when it is the first.</summary>
        public static bool Record(MomentKind kind, DateTime when)
        {
            int count = Count(kind);
            PlayerPrefs.SetInt(Prefix + kind + ".Count", count + 1);
            bool first = FirstSeen(kind) == null;
            if (first)
                PlayerPrefs.SetString(Prefix + kind + ".First",
                    when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
            return first;
        }

        /// <summary>"First seen 26 Dec 2026  -  3 times".</summary>
        public static string SeenLine(DateTime first, int count)
        {
            string day = first.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
            string times = count == 1 ? "once" : count == 2 ? "twice" : count + " times";
            return "First seen " + day + "  -  " + times;
        }

        /// <summary>Clears a page; used by tests only.</summary>
        public static void Forget(MomentKind kind)
        {
            PlayerPrefs.DeleteKey(Prefix + kind + ".Count");
            PlayerPrefs.DeleteKey(Prefix + kind + ".First");
        }
    }
}
