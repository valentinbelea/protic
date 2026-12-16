using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace DocumentPortal.Services.Classes
{
    /// <summary>Class suffixes: A … Z, then AA, AB … AZ, BA … (spreadsheet columns).</summary>
    public static class ClassSuffixes
    {
        public static string At(int index)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            var sb = new StringBuilder();
            var n = index + 1;
            while (n > 0)
            {
                n--;
                sb.Insert(0, (char)('A' + n % 26));
                n /= 26;
            }
            return sb.ToString();
        }

        /// <summary>Position of a suffix in the sequence, or null when it is not a sequence suffix (e.g. "1", "A1").</summary>
        public static int? IndexOf(string? suffix)
        {
            if (string.IsNullOrEmpty(suffix) || suffix.Length > 3 || suffix.Any(c => c is < 'A' or > 'Z')) return null;
            var n = 0;
            foreach (var c in suffix) n = n * 26 + (c - 'A' + 1);
            return n - 1;
        }

        /// <summary>Normalized suffix (trimmed, upper case).</summary>
        public static string Normalize(string? suffix) => (suffix ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture);

        /// <summary>
        /// The suffixes to add so that the level reaches <paramref name="desiredTotal"/> classes: the gaps of the sequence
        /// first (IX A and IX C exist, 4 wanted → B, D), never one already used. Empty when the level already has enough.
        /// </summary>
        public static IReadOnlyList<string> Missing(IEnumerable<string> existing, int desiredTotal)
        {
            var used = new HashSet<string>(existing.Select(Normalize), StringComparer.Ordinal);
            var result = new List<string>();
            var toAdd = desiredTotal - used.Count;
            for (var i = 0; result.Count < toAdd; i++)
            {
                var s = At(i);
                if (!used.Contains(s)) result.Add(s);
            }
            return result;
        }

        /// <summary>Order of the classes of a level: sequence suffixes first, in sequence order, then the others.</summary>
        public static (int, string) SortKey(string suffix) => (IndexOf(suffix) ?? int.MaxValue, suffix);
    }

    /// <summary>Balanced division of a class into groups (numbers only).</summary>
    public static class GroupMath
    {
        /// <summary>
        /// <paramref name="total"/> students in <paramref name="count"/> groups as equal as possible, the larger groups first
        /// (29 / 2 → 15 + 14; 31 / 3 → 11 + 10 + 10).
        /// </summary>
        public static IReadOnlyList<int> Split(int total, int count)
        {
            if (count <= 0) return Array.Empty<int>();
            total = Math.Max(0, total);
            var size = total / count;
            var rest = total % count;
            return Enumerable.Range(0, count).Select(i => size + (i < rest ? 1 : 0)).ToList();
        }

        /// <summary>Smallest number of groups so that none exceeds <paramref name="maxSize"/> (30, max 12 → 3).</summary>
        public static int CountByCapacity(int total, int maxSize)
        {
            if (maxSize <= 0) return 0;
            return Math.Max(1, (Math.Max(0, total) + maxSize - 1) / maxSize);
        }

        /// <summary>
        /// Brings the counts of a set to a new total proportionally (largest remainder); with no students yet the split
        /// is balanced. The order and the number of groups stay the same.
        /// </summary>
        public static IReadOnlyList<int> Rebalance(IReadOnlyList<int> counts, int total)
        {
            if (counts.Count == 0) return Array.Empty<int>();
            total = Math.Max(0, total);
            var sum = counts.Sum();
            if (sum <= 0) return Split(total, counts.Count);
            var exact = counts.Select(c => (double)c * total / sum).ToList();
            var result = exact.Select(e => (int)Math.Floor(e)).ToList();
            var left = total - result.Sum();
            foreach (var i in Enumerable.Range(0, counts.Count).OrderByDescending(i => exact[i] - result[i]).ThenBy(i => i).Take(left))
                result[i]++;
            return result;
        }
    }

    /// <summary>What a study regime means for the class (detected from its code or name, which are editable).</summary>
    public enum RegimeKind { Normal, Intensive, Bilingual }

    public static class StudyRegimes
    {
        public static RegimeKind Kind(string? code, string? name)
        {
            static bool Has(string? text, params string[] words) =>
                text != null && words.Any(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
            if (Has(code, "INTENS") || Has(name, "intensiv")) return RegimeKind.Intensive;
            if (Has(code, "BILING") || Has(name, "biling")) return RegimeKind.Bilingual;
            return RegimeKind.Normal;
        }
    }
}
