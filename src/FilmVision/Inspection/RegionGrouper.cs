using System;
using System.Collections.Generic;
using System.Linq;
using FilmVision.Models;

namespace FilmVision.Inspection;

/// <summary>
/// Step 2, second half, and step 3 of the regions: how alike every pair of regions is through their pieces, and the
/// regions grouped by it. No kind is named; G1, G2... only say which regions look alike, biggest group first.
///
/// Two regions A and B: each piece p of A takes its best match in B, only among the pieces of B whose longer side is
/// at most twice apart from p's (others count 0); the mean over A's pieces, weighted by their ink, is A -> B; the
/// similarity is the LOWER of A -> B and B -> A, so a region that only CONTAINS what the other is (a trace with dots
/// on it, against a lone dot) is not alike.
///
/// Then one of three clusterings on that table, none of which needs the number of groups:
///   Linkage   average linkage cut so that a group's regions are on average at least Similarity alike
///   Hdbscan   HDBSCAN, MinGroup the smallest group: the groups that hold together longest; a region in none
///             is a group of its own
///   Affinity  Affinity Propagation: every region picks an exemplar; Preference is how readily a region is its own
/// </summary>
public static class RegionGrouper
{
    /// <summary>Two pieces compare only when the longer side of one is at most this times the other's.</summary>
    public const double SizeRatio = 2.0;

    public sealed class Result
    {
        /// <summary>Region indices by group, biggest group first; every region is in one.</summary>
        public List<List<int>> Groups { get; init; } = new();

        /// <summary>How alike every pair of regions is, 0..1.</summary>
        public double[,] Similarity { get; init; } = new double[0, 0];

        public int Pieces { get; init; }
        public bool Converged { get; init; } = true;
    }

    public static Result Group(IReadOnlyList<SplitRegion> regions, GroupSettings settings)
    {
        int n = regions.Count;
        List<Piece> pieces = PieceDescriber.Describe(regions, settings.Model, settings.Model == PieceModel.Fourier ? 1 : settings.Turns);
        double[,] sim = PieceSetSimilarity(pieces, n, settings.Model);

        bool converged = true;
        List<List<int>> groups = settings.Method switch
        {
            GroupMethod.Hdbscan => Hdbscan(Distance(sim), settings.MinGroup),
            GroupMethod.Affinity => AffinityPropagation(sim, settings.Preference, out converged),
            _ => Cut(n, Linkage(Distance(sim)), 1.0 - settings.Similarity),
        };
        return new Result { Groups = groups, Similarity = sim, Pieces = pieces.Count, Converged = converged };
    }

    // ------------------------------------------------------------------ the regions alike through their pieces

    public static double[,] PieceSetSimilarity(List<Piece> pieces, int n, PieceModel model)
    {
        int count = pieces.Count;
        double[,] best = new double[count, n];                               // each piece's best match in each region
        for (int p = 0; p < count; p++)
        {
            for (int q = 0; q < count; q++)
            {
                double big = Math.Max(pieces[p].Size, pieces[q].Size), small = Math.Max(1, Math.Min(pieces[p].Size, pieces[q].Size));
                if (big / small > SizeRatio) continue;
                double s = PieceDescriber.Similarity(pieces[p], pieces[q], model);
                int r = pieces[q].Region;
                if (s > best[p, r]) best[p, r] = s;
            }
        }

        double[,] oneWay = new double[n, n];
        double[] weight = new double[n];
        foreach (Piece p in pieces) weight[p.Region] += p.InkPx;
        for (int p = 0; p < count; p++)
        {
            int a = pieces[p].Region;
            for (int b = 0; b < n; b++) oneWay[a, b] += pieces[p].InkPx * best[p, b];
        }
        double[,] sim = new double[n, n];
        for (int a = 0; a < n; a++)
            for (int b = 0; b < n; b++)
            {
                double ab = weight[a] > 0 ? oneWay[a, b] / weight[a] : 0;
                double ba = weight[b] > 0 ? oneWay[b, a] / weight[b] : 0;
                sim[a, b] = Math.Clamp(Math.Min(ab, ba), 0, 1);
            }
        return sim;
    }

    private static double[,] Distance(double[,] sim)
    {
        int n = sim.GetLength(0);
        double[,] d = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++) d[i, j] = 1.0 - sim[i, j];
        return d;
    }

    // ------------------------------------------------------------------ average linkage

    /// <summary>
    /// Every merge of average linkage, closest first: (distance, members of one side, of the other). When a and b
    /// merge, the distance from any group k is (na d(k,a) + nb d(k,b)) / (na + nb) (Lance-Williams), so one matrix is
    /// updated in place instead of averaging member pairs again at every step.
    /// </summary>
    public static List<(double Distance, List<int> A, List<int> B)> Linkage(double[,] distance)
    {
        int n = distance.GetLength(0);
        double[,] d = (double[,])distance.Clone();
        for (int i = 0; i < n; i++) d[i, i] = double.PositiveInfinity;
        var members = new Dictionary<int, List<int>>();
        for (int i = 0; i < n; i++) members[i] = new List<int> { i };
        var history = new List<(double, List<int>, List<int>)>();

        for (int step = 0; step < n - 1; step++)
        {
            int a = -1, b = -1;
            double least = double.PositiveInfinity;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (d[i, j] < least) { least = d[i, j]; a = i; b = j; }
            if (a < 0) break;
            if (a > b) (a, b) = (b, a);                                        // a keeps the merged group
            int na = members[a].Count, nb = members[b].Count;
            history.Add((least, new List<int>(members[a]), new List<int>(members[b])));
            for (int k = 0; k < n; k++)
            {
                double row = (na * d[a, k] + nb * d[b, k]) / (na + nb);
                d[a, k] = row;
                d[k, a] = row;
            }
            d[a, a] = double.PositiveInfinity;
            for (int k = 0; k < n; k++) { d[b, k] = double.PositiveInfinity; d[k, b] = double.PositiveInfinity; }
            members[a].AddRange(members[b]);
            members.Remove(b);
        }
        return history;
    }

    /// <summary>Replay the merges at or below a distance; the groups biggest first.</summary>
    public static List<List<int>> Cut(int n, List<(double Distance, List<int> A, List<int> B)> history, double distance)
    {
        int[] owner = Enumerable.Range(0, n).ToArray();
        var groups = new Dictionary<int, List<int>>();
        for (int i = 0; i < n; i++) groups[i] = new List<int> { i };
        foreach (var (dist, a, b) in history)
        {
            if (dist > distance) break;
            int ga = owner[a[0]], gb = owner[b[0]];
            groups[ga].AddRange(groups[gb]);
            groups.Remove(gb);
            foreach (int i in groups[ga]) owner[i] = ga;
        }
        return Sorted(groups.Values);
    }

    // ------------------------------------------------------------------ HDBSCAN

    /// <summary>
    /// HDBSCAN (Campello, Moulavi and Sander 2013) on a distance matrix, minSize the smallest group and the neighbour
    /// count for the core distance (scikit-learn's default): core distance, mutual reachability, its minimum spanning
    /// tree, the condensed tree read at lambda = 1 / distance, stability, groups chosen from the bottom by excess of
    /// mass; the whole set is never one group. Every point in none (noise) is a group of one.
    /// </summary>
    public static List<List<int>> Hdbscan(double[,] distance, int minSize)
    {
        int n = distance.GetLength(0);
        minSize = Math.Max(2, minSize);
        if (n < 2 * minSize) return Enumerable.Range(0, n).Select(i => new List<int> { i }).ToList();

        double[] core = new double[n];
        for (int i = 0; i < n; i++)
        {
            double[] row = new double[n];
            for (int j = 0; j < n; j++) row[j] = i == j ? 0 : Math.Max(0, distance[i, j]);
            Array.Sort(row);
            core[i] = row[minSize - 1];
        }
        double Reach(int i, int j) => Math.Max(Math.Max(core[i], core[j]), i == j ? 0 : Math.Max(0, distance[i, j]));

        // Prim: the minimum spanning tree of the reachability
        bool[] done = new bool[n];
        double[] best = new double[n];
        int[] src = new int[n];
        done[0] = true;
        for (int j = 0; j < n; j++) best[j] = Reach(0, j);
        var edges = new List<(double Dist, int A, int B)>();
        for (int step = 0; step < n - 1; step++)
        {
            int next = -1;
            for (int j = 0; j < n; j++) if (!done[j] && (next < 0 || best[j] < best[next])) next = j;
            edges.Add((best[next], src[next], next));
            done[next] = true;
            for (int j = 0; j < n; j++)
            {
                if (done[j]) continue;
                double r = Reach(next, j);
                if (r < best[j]) { best[j] = r; src[j] = next; }
            }
        }
        edges.Sort();

        // single linkage: node n + i joins two nodes at edges[i]
        int[] up = Enumerable.Range(0, n).ToArray();
        int[] nodeOf = Enumerable.Range(0, n).ToArray();
        int Find(int x)
        {
            while (up[x] != x) { up[x] = up[up[x]]; x = up[x]; }
            return x;
        }
        var kids = new Dictionary<int, (int A, int B)>();
        var size = Enumerable.Repeat(1, n).ToList();
        var height = Enumerable.Repeat(0.0, n).ToList();
        for (int i = 0; i < edges.Count; i++)
        {
            int ra = Find(edges[i].A), rb = Find(edges[i].B);
            int na = nodeOf[ra], nb = nodeOf[rb], node = n + i;
            kids[node] = (na, nb);
            size.Add(size[na] + size[nb]);
            height.Add(edges[i].Dist);
            up[rb] = ra;
            nodeOf[ra] = node;
        }
        List<int> Leaves(int node)
        {
            var output = new List<int>();
            var stack = new Stack<int>();
            stack.Push(node);
            while (stack.Count > 0)
            {
                int x = stack.Pop();
                if (x < n) output.Add(x);
                else { stack.Push(kids[x].A); stack.Push(kids[x].B); }
            }
            return output;
        }

        // condensed tree: groups numbered as they are born, parents before children
        static double Lambda(double dist) => 1.0 / Math.Max(dist, 1e-3);
        var birth = new List<double> { 0.0 };
        var parentOf = new List<int> { -1 };
        var gone = new List<List<(int Point, double Lambda)>> { new() };
        var work = new Stack<(int Node, int Group)>();
        work.Push((2 * n - 2, 0));
        while (work.Count > 0)
        {
            var (node, g) = work.Pop();
            var (a, b) = kids[node];
            double level = Lambda(height[node]);
            if (size[a] >= minSize && size[b] >= minSize)                      // a true split: two new groups
            {
                foreach (int c in new[] { a, b })
                {
                    birth.Add(level);
                    parentOf.Add(g);
                    gone.Add(new List<(int, double)>());
                    work.Push((c, birth.Count - 1));
                }
                continue;
            }
            foreach (int c in new[] { a, b })
            {
                if (size[c] >= minSize) work.Push((c, g));                      // the group goes on, smaller
                else gone[g].AddRange(Leaves(c).Select(x => (x, level)));      // these fall out here
            }
        }
        int groupsBorn = birth.Count;
        var children = Enumerable.Range(0, groupsBorn).Select(_ => new List<int>()).ToList();
        for (int c = 1; c < groupsBorn; c++) children[parentOf[c]].Add(c);
        List<int> Members(int g)
        {
            var output = new List<int>();
            var stack = new Stack<int>();
            stack.Push(g);
            while (stack.Count > 0)
            {
                int x = stack.Pop();
                output.AddRange(gone[x].Select(p => p.Point));
                foreach (int c in children[x]) stack.Push(c);
            }
            return output;
        }

        // stability: the points that fall out, and those that leave in a child group at the child's birth
        double[] stability = new double[groupsBorn];
        for (int g = 0; g < groupsBorn; g++)
            stability[g] = gone[g].Sum(p => p.Lambda - birth[g])
                           + children[g].Sum(c => (birth[c] - birth[g]) * Members(c).Count);

        bool[] keep = new bool[groupsBorn];
        for (int g = groupsBorn - 1; g >= 0; g--)                              // children have higher numbers
        {
            double below = children[g].Sum(c => stability[c]);
            if (g == 0 || (children[g].Count > 0 && below > stability[g]))
            {
                keep[g] = false;
                stability[g] = Math.Max(below, stability[g]);
            }
            else
            {
                keep[g] = true;
                var stack = new Stack<int>(children[g]);
                while (stack.Count > 0)
                {
                    int c = stack.Pop();
                    keep[c] = false;
                    foreach (int cc in children[c]) stack.Push(cc);
                }
            }
        }
        var result = new List<List<int>>();
        var taken = new HashSet<int>();
        for (int g = 0; g < groupsBorn; g++)
        {
            if (!keep[g]) continue;
            List<int> members = Members(g);
            members.Sort();
            result.Add(members);
            taken.UnionWith(members);
        }
        for (int i = 0; i < n; i++) if (!taken.Contains(i)) result.Add(new List<int> { i });
        return Sorted(result);
    }

    // ------------------------------------------------------------------ Affinity Propagation

    /// <summary>
    /// Affinity Propagation (Frey and Dueck 2007) on the similarity table: responsibility and availability passed
    /// until the exemplars stay the same 50 rounds running (at most 1000), damping 0.9; the preference on the
    /// diagonal is how readily a region is its own exemplar. Every region joins the exemplar it is most alike to.
    /// </summary>
    public static List<List<int>> AffinityPropagation(double[,] similarity, double preference, out bool converged,
                                                      double damping = 0.9, int maxIter = 1000, int stable = 50)
    {
        int n = similarity.GetLength(0);
        converged = true;
        if (n < 2) return Enumerable.Range(0, n).Select(i => new List<int> { i }).ToList();

        double[,] s = (double[,])similarity.Clone();
        for (int i = 0; i < n; i++)
            for (int k = 0; k < n; k++)
                s[i, k] = (i == k ? preference : s[i, k]) + 1e-9 * (((i * 31 + k * 17) % 97) - 48) / 48.0;  // equal pairs must not swap for ever
        double[,] r = new double[n, n], a = new double[n, n];
        bool[]? last = null;
        int same = 0;
        converged = false;
        for (int iter = 0; iter < maxIter; iter++)
        {
            for (int i = 0; i < n; i++)
            {
                double first = double.NegativeInfinity, second = double.NegativeInfinity;
                int at = -1;
                for (int k = 0; k < n; k++)
                {
                    double v = a[i, k] + s[i, k];
                    if (v > first) { second = first; first = v; at = k; }
                    else if (v > second) second = v;
                }
                for (int k = 0; k < n; k++)
                {
                    double fresh = s[i, k] - (k == at ? second : first);
                    r[i, k] = damping * r[i, k] + (1 - damping) * fresh;
                }
            }
            for (int k = 0; k < n; k++)
            {
                double positive = 0;
                for (int i = 0; i < n; i++) if (i != k) positive += Math.Max(0, r[i, k]);
                for (int i = 0; i < n; i++)
                {
                    double fresh = i == k ? positive : Math.Min(0, r[k, k] + positive - Math.Max(0, r[i, k]));
                    a[i, k] = damping * a[i, k] + (1 - damping) * fresh;
                }
            }
            bool[] exemplar = new bool[n];
            for (int k = 0; k < n; k++) exemplar[k] = a[k, k] + r[k, k] > 0;
            same = last != null && exemplar.SequenceEqual(last) ? same + 1 : 0;
            last = exemplar;
            if (same >= stable && exemplar.Any(e => e)) { converged = true; break; }
        }

        List<int> exemplars = Enumerable.Range(0, n).Where(k => last![k]).ToList();
        if (exemplars.Count == 0) return Enumerable.Range(0, n).Select(i => new List<int> { i }).ToList();
        var groups = exemplars.ToDictionary(e => e, e => new List<int>());
        for (int i = 0; i < n; i++)
        {
            int to = exemplars.Contains(i) ? i : exemplars.OrderByDescending(e => s[i, e]).First();
            groups[to].Add(i);
        }
        return Sorted(groups.Values);
    }

    private static List<List<int>> Sorted(IEnumerable<List<int>> groups) =>
        groups.Select(g => g.OrderBy(i => i).ToList()).OrderByDescending(g => g.Count).ThenBy(g => g[0]).ToList();
}
