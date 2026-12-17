using System;
using System.Collections.Generic;

namespace PurplePen.MapModel
{
    // The composite depth reduction function of the four-color route: it reduces each result pixel once, with the methods
    // of the pixel, from the matrix of its subsamples: the shares of the process colorants and the depth reduction
    // context. The methods of a pixel are those of the ink of the topmost palette color of its subsamples, the palette
    // color with the highest number in the context layer, or for a pixel without a palette color those of its colorants
    // (DepthReductionMethod.SelectMethods). A threshold method compares the mean share of each colorant in the subsamples
    // of the pixel with its threshold at the place of the pixel. The traversal state is the row of the page that the
    // function reduces next, so the bands of a page come to it in order.
    public sealed class CompositeDepthReduction
    {
        private readonly int width, subsamplesAcross, subsamplesDown;
        private readonly Func<SymColor, DepthReductionMethod[]> methodsOfPaletteColor;
        private readonly ThresholdMethod[] methodsWithoutPaletteColor;
        private readonly Dictionary<SymColor, ThresholdMethod[]> methodsByPaletteColor = new Dictionary<SymColor, ThresholdMethod[]>();
        private int nextRow;

        // Make the function for a page.
        // width: the result pixels across the page.
        // subsamplesAcross, subsamplesDown: the subsamples of a result pixel across and down.
        // methodsOfPaletteColor: the methods of the process colorants for a pixel whose topmost palette color is a palette
        //   color, in the order of the process colorants (Colorant.ProcessColorants).
        // methodsWithoutPaletteColor: the methods of the process colorants for a pixel without a palette color.
        public CompositeDepthReduction(int width, int subsamplesAcross, int subsamplesDown, Func<SymColor, DepthReductionMethod[]> methodsOfPaletteColor,
                                       DepthReductionMethod[] methodsWithoutPaletteColor)
        {
            if (width <= 0 || subsamplesAcross <= 0 || subsamplesDown <= 0)
                throw new ArgumentException("A page has result pixels, and a result pixel has subsamples.");
            if (methodsOfPaletteColor == null)
                throw new ArgumentNullException(nameof(methodsOfPaletteColor));

            this.width = width;
            this.subsamplesAcross = subsamplesAcross;
            this.subsamplesDown = subsamplesDown;
            this.methodsOfPaletteColor = methodsOfPaletteColor;
            this.methodsWithoutPaletteColor = ThresholdMethods(methodsWithoutPaletteColor);
        }

        // The row of the page that the function reduces next.
        public int NextRow
        {
            get { return nextRow; }
        }

        // Reduce the result rows of a band, from the next row of the page: the first rows of result pixels whose
        // subsamples the colorant separations hold. A process colorant without a colorant separation has the share 0.
        // For each row, writeRow gets the bits of each process colorant, in the order of the process colorants: one bit
        // to a result pixel, the first in the high bit of the first byte. A bit of 1 inks its sample.
        // separations: the colorant separations of the band, with its context layer, or null for a band without any.
        // rows: the result rows of the band.
        // writeRow: gets the bits of each row.
        public void ReduceRows(ColorantSeparations separations, int rows, Action<byte[][]> writeRow)
        {
            int planeWidth = (separations != null) ? separations.Width : width * subsamplesAcross;
            if (separations != null && (separations.Width < width * subsamplesAcross || separations.Height < rows * subsamplesDown))
                throw new ArgumentException("The colorant separations of a band hold the subsamples of its result pixels.", nameof(separations));

            int colorants = Colorant.ProcessColorants.Count;
            byte[][] planes = new byte[colorants][];
            for (int k = 0; k < colorants; ++k)
                planes[k] = (separations != null) ? separations.GetPlane(Colorant.ProcessColorants[k]) : null;
            ushort[] context = (separations != null) ? separations.Context : null;

            ThresholdMethod[][] methodsOfNumber = new ThresholdMethod[1 + ((separations != null) ? separations.PaletteColors.Count : 0)][];
            methodsOfNumber[0] = methodsWithoutPaletteColor;
            for (int number = 1; number < methodsOfNumber.Length; ++number)
                methodsOfNumber[number] = MethodsOf(separations.PaletteColors[number - 1]);

            byte[][] bits = new byte[colorants][];
            for (int k = 0; k < colorants; ++k)
                bits[k] = new byte[(width + 7) / 8];
            int[] sums = new int[colorants];
            int subsamples = subsamplesAcross * subsamplesDown;

            for (int row = 0; row < rows; ++row, ++nextRow) {
                foreach (byte[] colorantBits in bits)
                    Array.Clear(colorantBits, 0, colorantBits.Length);

                for (int x = 0; x < width; ++x) {
                    int topmost = 0;
                    Array.Clear(sums, 0, colorants);
                    for (int j = 0; j < subsamplesDown; ++j) {
                        int start = (row * subsamplesDown + j) * planeWidth + x * subsamplesAcross;
                        for (int at = start; at < start + subsamplesAcross; ++at) {
                            if (context != null && context[at] > topmost)
                                topmost = context[at];
                            for (int k = 0; k < colorants; ++k) {
                                if (planes[k] != null)
                                    sums[k] += planes[k][at];
                            }
                        }
                    }

                    ThresholdMethod[] methods = methodsOfNumber[topmost];
                    for (int k = 0; k < colorants; ++k) {
                        int mean = (sums[k] + subsamples / 2) / subsamples;
                        if (mean >= methods[k].ThresholdAt(x, nextRow))
                            bits[k][x >> 3] |= (byte)(0x80 >> (x & 7));
                    }
                }

                writeRow(bits);
            }
        }

        // The threshold methods of the process colorants for a palette color, which the function asks once.
        // color: the palette color.
        private ThresholdMethod[] MethodsOf(SymColor color)
        {
            ThresholdMethod[] methods;
            if (!methodsByPaletteColor.TryGetValue(color, out methods)) {
                methods = ThresholdMethods(methodsOfPaletteColor(color));
                methodsByPaletteColor.Add(color, methods);
            }
            return methods;
        }

        // The methods of the process colorants as threshold methods, which the function can apply.
        // methods: the methods, one for each process colorant.
        private static ThresholdMethod[] ThresholdMethods(DepthReductionMethod[] methods)
        {
            if (methods == null || methods.Length != Colorant.ProcessColorants.Count)
                throw new ArgumentException("A pixel has a method for each process colorant.", nameof(methods));
            ThresholdMethod[] thresholdMethods = new ThresholdMethod[methods.Length];
            for (int k = 0; k < methods.Length; ++k) {
                thresholdMethods[k] = methods[k] as ThresholdMethod;
                if (thresholdMethods[k] == null)
                    throw new NotSupportedException("The composite depth reduction function applies threshold methods only, not " + ((methods[k] != null) ? methods[k].GetType().Name : "null") + ".");
            }
            return thresholdMethods;
        }
    }
}
