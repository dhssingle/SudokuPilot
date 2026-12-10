using System.Numerics;

namespace SudokuPilot.Solver;

internal enum SolveStatus
{
    Invalid,
    Unsolvable,
    Unique,
    Multiple
}

internal sealed record FillSuggestion(int Row, int Column, int Digit);

internal sealed record SolveResult(
    SolveStatus Status,
    int[]? Solution,
    IReadOnlyList<FillSuggestion> Suggestions,
    string? Reason = null);

internal static class SudokuSolver
{
    public static SolveResult Solve(SudokuBoard board, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var search = new Search(board.Regions, cancellationToken);
        for (int index = 0; index < SudokuBoard.CellCount; index++)
        {
            if (board[index] is not int digit || digit == 0) continue;
            if (!search.AddGiven(index, digit))
            {
                return new(SolveStatus.Invalid, null, [],
                    $"Duplicate digit {digit} at row {index / 9 + 1}, column {index % 9 + 1}.");
            }
        }

        var sample = new List<int[]>(2);
        search.Find(sample, limit: 2);
        if (sample.Count == 0)
            return new(SolveStatus.Unsolvable, null, [], "The known digits admit no solution.");

        int[] first = sample[0];
        bool unique = sample.Count == 1;
        var suggestions = new List<FillSuggestion>();
        for (int index = 0; index < SudokuBoard.CellCount; index++)
        {
            if (board[index] != 0) continue;

            if (!unique)
            {
                if (sample[1][index] != first[index]) continue;

                // Any completion with a different digit disproves the suggestion.
                var alternative = new List<int[]>(1);
                search.Find(alternative, limit: 1, forbiddenIndex: index, forbiddenDigit: first[index]);
                if (alternative.Count != 0) continue;
            }

            suggestions.Add(new(index / 9 + 1, index % 9 + 1, first[index]));
        }

        return new(unique ? SolveStatus.Unique : SolveStatus.Multiple, unique ? first : null, suggestions);
    }

    private sealed class Search(RegionMap regions, CancellationToken cancellationToken)
    {
        private const int AllDigits = (1 << 9) - 1;

        private readonly int[] cells = new int[SudokuBoard.CellCount];
        private readonly int[] rows = new int[9];
        private readonly int[] columns = new int[9];
        private readonly int[] areas = new int[9];

        public bool AddGiven(int index, int digit)
        {
            int bit = 1 << (digit - 1);
            if ((Available(index) & bit) == 0)
                return false;

            cells[index] = digit;
            Toggle(index, bit);
            return true;
        }

        public void Find(List<int[]> solutions, int limit, int forbiddenIndex = -1, int forbiddenDigit = 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int bestIndex = -1;
            int bestMask = 0;
            int minimum = 10;
            int excluded = forbiddenDigit == 0 ? 0 : 1 << (forbiddenDigit - 1);
            for (int index = 0; index < cells.Length; index++)
            {
                if (cells[index] != 0) continue;

                int mask = Available(index);
                if (index == forbiddenIndex) mask &= ~excluded;
                int choices = BitOperations.PopCount((uint)mask);
                if (choices == 0) return;
                if (choices >= minimum) continue;

                bestIndex = index;
                bestMask = mask;
                minimum = choices;
            }

            if (bestIndex < 0)
            {
                solutions.Add((int[])cells.Clone());
                return;
            }

            while (bestMask != 0 && solutions.Count < limit)
            {
                int bit = bestMask & -bestMask;
                bestMask ^= bit;
                cells[bestIndex] = BitOperations.TrailingZeroCount((uint)bit) + 1;
                Toggle(bestIndex, bit);
                Find(solutions, limit, forbiddenIndex, forbiddenDigit);
                Toggle(bestIndex, bit);
                cells[bestIndex] = 0;
            }
        }

        private int Available(int index) => AllDigits & ~(rows[index / 9] | columns[index % 9] | areas[regions[index]]);

        private void Toggle(int index, int bit)
        {
            rows[index / 9] ^= bit;
            columns[index % 9] ^= bit;
            areas[regions[index]] ^= bit;
        }
    }
}
