using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using PurplePen.MapModel;

namespace PurplePen
{
    // How well a part of the simulation of a print is known, from the best to the worst.
    public enum Certainty
    {
        Known,          // NotPurplePen makes it.
        Measured,       // It was measured from the prints of the device.
        Inferred,       // It follows from what is known of the device.
        Guessed         // It is usual for a laser printer.
    }

    // The screens by which a device makes the dots of the tones itself: the frequency and the angle for each process colorant, and how well it is known
    // that a print has them. They do not change after they are made.
    public sealed class DeviceScreens
    {
        // The screens of the PostScript interpreter of the MFC-L9550CDW, which its firmware has and its prints show. A page that comes to the printer
        // in another language can have others.
        public static readonly DeviceScreens OfBrotherMfcL9550Cdw = new DeviceScreens(Certainty.Inferred, new ColorantScreen(145.5F, 76), new ColorantScreen(145.5F, 14), new ColorantScreen(189.7F, 71.6F), new ColorantScreen(106.1F, 45));

        // The usual screens of a color laser printer with 600 device pixels to an inch.
        public static readonly DeviceScreens Typical = new DeviceScreens(Certainty.Guessed, new ColorantScreen(145.5F, 76), new ColorantScreen(145.5F, 14), new ColorantScreen(150, 0), new ColorantScreen(141.4F, 45));

        private readonly ColorantScreen[] screens;      // In the order of the process colorants.

        private DeviceScreens(Certainty certainty, params ColorantScreen[] screens)
        {
            Certainty = certainty;
            this.screens = screens;
        }

        public Certainty Certainty { get; }

        // The lowest and the highest frequency of the screens, in lines to an inch.
        public float LowestFrequency
        {
            get { return screens.Min(screen => screen.Frequency); }
        }

        public float HighestFrequency
        {
            get { return screens.Max(screen => screen.Frequency); }
        }

        // The screen of a process colorant.
        // colorant: the process colorant.
        public ColorantScreen GetScreen(Colorant colorant)
        {
            return screens[Colorant.ProcessColorants.IndexOf(colorant)];
        }

        // Create the depth reduction method that makes the dots of a process colorant as the device does. The device is adjusted to its own dots, so a
        // tone has its color on the paper although the colorant spreads: a share asks for the part of the paper that gives its color
        // (PaperColorConverter.GetCoverages), and the dot of a cell has the size with which the spread colorant covers this part.
        // colorant: the process colorant.
        // spreadModel: the spread of the colorant on the grid of the dots.
        // samplesPerInchAcross, samplesPerInchDown: the grid.
        internal ThresholdMethod CreateMethod(Colorant colorant, SpreadModel spreadModel, int samplesPerInchAcross, int samplesPerInchDown)
        {
            ColorantScreen screen = GetScreen(colorant);
            ThresholdMethod dots = ThresholdMethod.AmScreen(ThresholdMethod.NameOfAmScreen(screen.Frequency, screen.Angle), screen.Frequency, screen.Angle, SpotFunction.Euclidean,
                                                            samplesPerInchAcross, samplesPerInchDown);

            // The dots grow by the thresholds. Each size of them begins at the share that asks for the middle between what it covers and what the size
            // before it covers.
            byte[] thresholds = dots.GetThresholds(), shareOfThreshold = new byte[byte.MaxValue + 1];
            double[] askedCoverages = PaperColorConverter.Instance.GetCoverages(colorant).ToArray();
            double formerCoverage = 0;
            foreach (byte threshold in thresholds.Distinct().Order()) {
                double coverage = FindCoverage(dots, threshold, spreadModel);
                int share = Array.FindIndex(askedCoverages, asked => asked >= (formerCoverage + coverage) / 2);
                shareOfThreshold[threshold] = (byte)((share < 0) ? byte.MaxValue : Math.Max(share, 1));
                formerCoverage = coverage;
            }
            return new ThresholdMethod(dots.Name, dots.TileWidth, dots.TileHeight, Array.ConvertAll(thresholds, threshold => shareOfThreshold[threshold]));
        }

        // Find the part of the paper that a colorant covers in a wide area of one share.
        // dots: the threshold method that makes the dots of the area.
        // share: the share.
        // spreadModel: the spread of the colorant on the grid of the dots.
        internal static double FindCoverage(ThresholdMethod dots, byte share, SpreadModel spreadModel)
        {
            // The dots are the same in each tile, so one tile tells the part. It has the neighbours that change it.
            int margin = (spreadModel.ReachAcross + dots.TileWidth - 1) / dots.TileWidth * dots.TileWidth, width = dots.TileWidth + 2 * margin;
            byte[] shares = Enumerable.Repeat(share, width).ToArray();
            CoveredPaper paper = new CoveredPaper(spreadModel, width, row => {
                byte[] bits = new byte[(width + 7) / 8];
                dots.ReduceRow(row, shares, width, bits);
                return bits;
            });
            long coveredCells = Enumerable.Range(0, dots.TileHeight).Sum(row => paper.Cover(row)?.Skip(margin).Take(dots.TileWidth).Sum(cells => (long)BitOperations.PopCount(cells)) ?? 0);
            return (double)coveredCells / (dots.TileWidth * dots.TileHeight * spreadModel.CellsOfSample * spreadModel.StripsOfRow);
        }
    }
}
