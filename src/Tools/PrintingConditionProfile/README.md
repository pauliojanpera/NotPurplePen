# PrintingConditionProfile

The tool makes the ICC profile of a printing condition from its characterization data, which are the measured colors of the patches of a printed test chart. The profile has one table, A2B0: the CIELAB value of each CMYK value, relative to the white of the paper, at seven steps of cyan, magenta, yellow and black. NotPurplePen has the profile of FOGRA51 in `src/PurplePenCore/Resources/FOGRA51.icc`. `PaperColorConverter` converts CMYK values with it, and the SVG files in CMYK embed it.

## To make the profile of FOGRA51

1. Get the characterization data from the registry of the ICC: <https://registry.color.org/cmyk-registry/chardata/FOGRA51.txt>. The page <https://registry.color.org/cmyk-registry/fogra51> describes them. Fogra published the data without terms of use. They are not in the repository.
2. Run the tool in `src`:

   ```sh
   dotnet run --project Tools/PrintingConditionProfile -- <path of FOGRA51.txt> PurplePenCore/Resources/FOGRA51.icc
   ```

The tool prints the measured color of each patch, the color that the profile gives it, and their difference in ΔE2000. The last line has the mean and the largest difference. The tool ends with an error when the largest difference is more than 1. For FOGRA51, the mean difference is 0.05 and the largest 0.45.

## How the table is made

The table is the least squares solution of the equations of `TableFit.cs`. At each patch, the table has the measured color when it is interpolated linearly between its steps, as `CmykProfile` interpolates it. The third differences of adjacent values are 0, with a small weight, so the table is smooth between the patches.
