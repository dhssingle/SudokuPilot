using SudokuPilot.Recognition;
using SudokuPilot.Solver;

namespace SudokuPilot.Gameplay;

internal sealed record IcePlan(FillSuggestion? Next, int PlannedMoves, string? Reason);

internal static class IcePlanner
{
    public static IcePlan Plan(ObservedBoard board, SolveResult solved, IceProgress? progress, CancellationToken cancellationToken)
    {
        if (progress is null) return new(null, 0, "The ice goal and remaining moves could not be confirmed.");
        if (progress.Cleared == progress.Goal) return new(null, 0, "The ice goal has been reached.");
        if (progress.MovesRemaining <= 0) return new(null, 0, "The challenge has no moves remaining.");

        int[] frozen = Enumerable.Range(0, board.Cells.Length).Where(index => board.Cells[index].HasIce).ToArray();
        if (frozen.Any(index => board.Cells[index].IceHits is null or < 1 or > 3))
            return new(null, 0, "At least one ice tile has an uncertain damage state.");

        int target = progress.Goal - progress.Cleared;
        if (target <= 0 || target > frozen.Length)
            return new(null, 0, "The visible ice tiles do not agree with the challenge goal.");

        byte[] strengths = frozen.Select(index => (byte)board.Cells[index].IceHits!.Value).ToArray();
        FillSuggestion[] legal = GameInteraction.Plan(board, solved, null);
        var candidates = new List<Candidate>();
        foreach (FillSuggestion fill in legal)
            AddCandidate(fill, -1);

        // Future steps may use an unlocked tile. Only the first proven, currently writable move is emitted.
        if (solved.Solution is not null)
        {
            for (int tile = 0; tile < frozen.Length; tile++)
            {
                int index = frozen[tile];
                AddCandidate(new(index / 9 + 1, index % 9 + 1, solved.Solution[index]), tile);
            }
        }

        var path = new List<int>();
        var visited = new HashSet<SearchKey>();
        int explored = 0;
        bool planned = Search(progress.MovesRemaining, target, 0, 0);
        return planned ? new(candidates[path[0]].Move, path.Count, null)
            : new(null, 0, "No reliable sequence was found within the remaining move budget.");

        void AddCandidate(FillSuggestion move, int unlock)
        {
            int index = (move.Row - 1) * 9 + move.Column - 1;
            int[] hits = Enumerable.Range(0, frozen.Length).Where(tile => tile != unlock
                && (index / 9 == frozen[tile] / 9 || index % 9 == frozen[tile] % 9)).ToArray();
            if (hits.Length != 0) candidates.Add(new(move, unlock, hits));
        }

        bool Search(int budget, int toClear, ulong usedLow, ulong usedHigh)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (toClear <= 0) return true;
            if (budget == 0 || ++explored > 80_000) return false;
            if (!visited.Add(new(Convert.ToHexString(strengths), usedLow, usedHigh))) return false;

            var choices = new List<(int Index, int Clears, int Damage)>();
            for (int index = 0; index < candidates.Count; index++)
            {
                Candidate candidate = candidates[index];
                if (index < 64 ? (usedLow & (1ul << index)) != 0 : (usedHigh & (1ul << (index - 64))) != 0) continue;
                if (candidate.Unlock >= 0 && strengths[candidate.Unlock] != 0) continue;

                int clears = 0;
                int damage = 0;
                foreach (int tile in candidate.Hits)
                {
                    if (strengths[tile] > 0) damage++;
                    if (strengths[tile] == 1) clears++;
                }
                if (damage != 0) choices.Add((index, clears, damage));
            }

            foreach (var choice in choices.OrderByDescending(choice => choice.Clears).ThenByDescending(choice => choice.Damage))
            {
                int index = choice.Index;
                int[] affected = candidates[index].Hits.Where(tile => strengths[tile] > 0).ToArray();
                foreach (int tile in affected) strengths[tile]--;
                path.Add(index);
                ulong nextLow = index < 64 ? usedLow | (1ul << index) : usedLow;
                ulong nextHigh = index < 64 ? usedHigh : usedHigh | (1ul << (index - 64));
                if (Search(budget - 1, toClear - choice.Clears, nextLow, nextHigh)) return true;
                path.RemoveAt(path.Count - 1);
                foreach (int tile in affected) strengths[tile]++;
            }
            return false;
        }
    }

    public static bool MatchesReadback(ObservedBoard before, ObservedBoard after, FillSuggestion entry,
        IceProgress? previous, IceProgress? current)
    {
        if (previous is null || current is null || previous.Goal != current.Goal
            || previous.MovesRemaining - 1 != current.MovesRemaining) return false;

        int cleared = 0;
        for (int index = 0; index < before.Cells.Length; index++)
        {
            int? expected = before.Cells[index].IceHits;
            if (expected is null) return false;

            if (expected > 0 && (index / 9 + 1 == entry.Row || index % 9 + 1 == entry.Column))
            {
                expected--;
                if (expected == 0) cleared++;
            }

            if (after.Cells[index].IceHits != expected) return false;
        }
        return current.Cleared == previous.Cleared + cleared && current.Cleared < current.Goal;
    }

    private sealed record Candidate(FillSuggestion Move, int Unlock, int[] Hits);
    private readonly record struct SearchKey(string Strengths, ulong UsedLow, ulong UsedHigh);
}
