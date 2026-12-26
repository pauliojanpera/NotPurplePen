using System;
using System.Linq;

namespace PurplePen.MapModel
{
    // The paper under rows of samples that a device inks with a colorant: its spread model tells which cells of the paper the colorant covers. The
    // paper keeps the ink of the last rows, as the rows near each other need the same ones.
    public sealed class CoveredPaper
    {
        private readonly SpreadModel model;
        private readonly Func<int, byte[]> getBits;
        private readonly KeptRow[] keptRows;            // By the remainder of the number of the row.
        private readonly InkOfRow[] rows;               // Those around the covered row.
        private readonly ulong[] covered;
        private int? coveredRow;
        private bool hasInk;

        private sealed class KeptRow
        {
            public int? Number;
            public bool HasInk;
            public InkOfRow Ink;
        }

        // Make the paper.
        // model: the spread model of the colorant.
        // width: the number of the samples of a row. The model takes those beside them as blank.
        // getBits: gives the bits of a row by its number, one to a sample, the first sample in the high bit of the first byte, or null for a row
        // without ink.
        public CoveredPaper(SpreadModel model, int width, Func<int, byte[]> getBits)
        {
            this.model = model;
            this.getBits = getBits;
            rows = new InkOfRow[2 * model.RowsAround + 1];
            keptRows = Enumerable.Range(0, rows.Length).Select(i => new KeptRow { Ink = new InkOfRow(width) }).ToArray();
            covered = new ulong[width];
        }

        // Find the cells that the colorant covers in a row. Returns null for a row without ink near it.
        //
        // A word has the cells of a sample, one strip after another from the top, and the first cell of a strip in the lowest of its bits. The words
        // are those of the row until the next call.
        // row: the number of the row.
        public ulong[] Cover(int row)
        {
            if (coveredRow != row) {
                coveredRow = row;
                hasInk = false;
                for (int i = 0; i < rows.Length; ++i) {
                    rows[i] = GetInk(row - model.RowsAround + i);
                    hasInk |= rows[i] != null;
                }
                if (hasInk)
                    model.Cover(rows, covered);
            }
            return hasInk ? covered : null;
        }

        // Get the ink of a row, or null for a row without ink.
        private InkOfRow GetInk(int number)
        {
            KeptRow row = keptRows[(number % keptRows.Length + keptRows.Length) % keptRows.Length];
            if (row.Number != number) {
                row.Number = number;
                byte[] bits = getBits(number);
                if (bits != null)
                    row.Ink.Read(bits);
                row.HasInk = bits != null && !row.Ink.IsBlank;
            }
            return row.HasInk ? row.Ink : null;
        }
    }
}
