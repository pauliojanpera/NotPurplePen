using System;
using System.Collections.Generic;
using System.Linq;

namespace PurplePen.PrintingConditionProfile
{
    // Fits a table of values at equal steps of the four process colorants to measured patches. The table is the least squares
    // solution of two kinds of equations: at each patch, the table, interpolated linearly in each colorant as CmykProfile does,
    // has the measured value; and along each colorant, the third difference of four adjacent values is 0, which makes the table
    // smooth where nothing was measured.
    internal sealed class TableFit
    {
        private const int ColorantCount = 4;

        // The weights of the third differences along cyan, magenta, yellow and black. They are small, so the measured values decide
        // the table where there are any. The charts have fewer steps of black with the other colorants than of the others, so
        // the values beside each other tell more there than those along black.
        private static readonly double[] weightsOfDifferences = { 0.03, 0.03, 0.03, 0.01 };

        private static readonly double[] thirdDifference = { -1, 3, -3, 1 };

        // An equation: a sum of values of the table by their weights.
        private sealed record Equation(int[] Indices, double[] Weights);

        private readonly int steps;
        private readonly int patchCount;
        private readonly Equation[] equations;      // First those of the patches.

        // steps: the steps of the table along each colorant.
        // patches: the patches.
        public TableFit(int steps, IReadOnlyCollection<Patch> patches)
        {
            this.steps = steps;
            patchCount = patches.Count;
            equations = patches.Select(MakeEquation).Concat(Enumerable.Range(0, ColorantCount).SelectMany(MakeDifferences)).ToArray();
        }

        // The number of the values of the table.
        private int Size => steps * steps * steps * steps;

        // The distance in the table of two values that are a step of a colorant apart.
        private int GetStride(int colorant) => (int)Math.Pow(steps, ColorantCount - 1 - colorant);

        // The equation of a patch: the values at the corners of the cell of the table that it is in, by its closeness to them.
        private Equation MakeEquation(Patch patch)
        {
            int[] indices = new int[1 << ColorantCount];
            double[] weights = new double[indices.Length];
            Array.Fill(weights, 1);
            for (int colorant = 0; colorant < ColorantCount; ++colorant) {
                double place = patch.Shares[colorant] * (steps - 1);
                int lowerStep = Math.Min((int)place, steps - 2);
                for (int corner = 0; corner < indices.Length; ++corner) {
                    bool isUpper = (corner >> colorant & 1) != 0;
                    indices[corner] += GetStride(colorant) * (isUpper ? lowerStep + 1 : lowerStep);
                    weights[corner] *= isUpper ? place - lowerStep : lowerStep + 1 - place;
                }
            }
            return new Equation(indices, weights);
        }

        // The equations of the third differences along a colorant.
        private IEnumerable<Equation> MakeDifferences(int colorant)
        {
            int stride = GetStride(colorant);
            double[] weights = Array.ConvertAll(thirdDifference, coefficient => coefficient * weightsOfDifferences[colorant]);
            return Enumerable.Range(0, Size).Where(index => index / stride % steps <= steps - thirdDifference.Length)
                .Select(index => new Equation(Enumerable.Range(0, thirdDifference.Length).Select(i => index + i * stride).ToArray(), weights));
        }

        // Solve the table with the method of conjugate gradients.
        // measuredValues: the values of the patches.
        public double[] Solve(double[] measuredValues)
        {
            double[] table = new double[Size];
            double[] residuals = new double[equations.Length];
            Array.Copy(measuredValues, residuals, patchCount);
            double[] gradient = Spread(residuals);
            double[] direction = (double[])gradient.Clone();
            double square = Dot(gradient, gradient), end = 1E-20 * square;
            while (square > end) {
                double[] change = Array.ConvertAll(equations, equation => Evaluate(equation, direction));
                double length = square / Dot(change, change);
                Add(table, direction, length);
                Add(residuals, change, -length);
                gradient = Spread(residuals);
                double nextSquare = Dot(gradient, gradient);
                direction = gradient.Zip(direction, (g, d) => g + nextSquare / square * d).ToArray();
                square = nextSquare;
            }
            return table;
        }

        private static double Evaluate(Equation equation, double[] values)
        {
            double sum = 0;
            for (int i = 0; i < equation.Indices.Length; ++i)
                sum += equation.Weights[i] * values[equation.Indices[i]];
            return sum;
        }

        // Spread the residuals of the equations to the values of the table by their weights.
        private double[] Spread(double[] residuals)
        {
            double[] values = new double[Size];
            for (int row = 0; row < equations.Length; ++row) {
                for (int i = 0; i < equations[row].Indices.Length; ++i)
                    values[equations[row].Indices[i]] += equations[row].Weights[i] * residuals[row];
            }
            return values;
        }

        private static void Add(double[] values, double[] others, double factor)
        {
            for (int i = 0; i < values.Length; ++i)
                values[i] += factor * others[i];
        }

        private static double Dot(double[] values, double[] others)
        {
            return values.Zip(others, (value, other) => value * other).Sum();
        }
    }
}
