using System.Collections.Generic;
using UnityEngine;

namespace Starfall.Questions
{
    /// <summary>
    /// Random question selection: a device holds a pool of questions on its topic and asks a few of them,
    /// so every playthrough gets a different set.
    /// </summary>
    public static class QuestionPool
    {
        /// <summary>
        /// Returns <paramref name="count"/> different questions from the pool in random order
        /// (all of them, shuffled, when count is 0 or larger than the pool). Empty slots are ignored.
        /// </summary>
        public static List<QuestionData> Pick(IReadOnlyList<QuestionData> pool, int count)
        {
            var picked = new List<QuestionData>();
            if (pool == null) return picked;
            foreach (var question in pool)
            {
                if (question != null && !picked.Contains(question)) picked.Add(question);
            }

            Shuffle(picked);
            if (count > 0 && count < picked.Count) picked.RemoveRange(count, picked.Count - count);
            return picked;
        }

        /// <summary>Fisher–Yates shuffle with UnityEngine.Random.</summary>
        public static void Shuffle<T>(IList<T> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }
    }
}
