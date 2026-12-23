// MapPresentationDialogViewModelTests.cs
//
// Tests of the dialog End Product, which the commands of the submenu End Product open.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;

namespace PurplePenViewModels.Tests
{
    /// <summary>
    /// Opens the dialog on an event as the user does, and reads what the map view shows and what the user settings keep.
    /// </summary>
    [TestFixture, NonParallelizable, SetCulture("en-US"), SetUICulture("en-US")]
    public class MapPresentationDialogViewModelTests
    {
        private OpenEvent openEvent = null!;
        private Queue<MessageBoxButton> answers = null!;
        private Task closed = null!;

        /// <summary>Opens the event.</summary>
        [SetUp]
        public async Task OpenTheEvent()
        {
            openEvent = await OpenEvent.OpenAsync();
            answers = new Queue<MessageBoxButton>();
            openEvent.Answer = dialog => {
                ((MessageBoxDialogViewModel)dialog).ChosenButton = answers.Dequeue();
                return Task.FromResult(true);
            };
        }

        /// <summary>Closes the event.</summary>
        [TearDown]
        public void CloseTheEvent()
        {
            openEvent.Dispose();
        }

        /// <summary>
        /// A choice takes away those that do not go with it: a display has only RGB, and NotPurplePen makes the dots of the process
        /// colorants only. The map view shows each choice at once.
        /// </summary>
        [Test]
        public void OnlyCombinationsThatAreThereCanBeSelected()
        {
            MapPresentationDialogViewModel dialog = Edit(MapPresentation.ScreenedLaserPrinting);
            Assert.That((dialog.IsPaper, dialog.IsCmyk, dialog.IsRasterizedByNotPurplePen), Is.EqualTo((true, true, true)));
            Assert.That(Shown.Drawing.ScreenedView, Is.Not.Null);

            dialog.IsSpotColors = true;
            AssertShown(dialog, PresentationMedium.Paper, PresentationColorants.SpotColors, PresentationRasterizer.Device);
            Assert.That(Shown.Drawing.ScreenedView, Is.Null);
            dialog.IsCmyk = true;
            dialog.IsRasterizedByNotPurplePen = true;
            AssertShown(dialog, PresentationMedium.Paper, PresentationColorants.Cmyk, PresentationRasterizer.NotPurplePen);
            dialog.IsDisplay = true;
            AssertShown(dialog, PresentationMedium.Display, PresentationColorants.Rgb, PresentationRasterizer.Device);

            // The view does not offer these while they do not go with the choices above them.
            dialog.IsRasterizedByNotPurplePen = true;
            dialog.IsSpotColors = true;
            AssertShown(dialog, PresentationMedium.Display, PresentationColorants.Rgb, PresentationRasterizer.Device);

            // A radio button that another one unchecks selects nothing.
            dialog.IsPaper = true;
            dialog.IsDisplay = false;
            dialog.IsRgb = false;
            AssertShown(dialog, PresentationMedium.Paper, PresentationColorants.Rgb, PresentationRasterizer.Device);
        }

        /// <summary>
        /// The dialog of the depth reduction methods opens with the methods of the end product when NotPurplePen makes the dots. OK gives
        /// the methods to the end product, which the map view shows at once, and Cancel changes nothing. An end product whose dots the
        /// device makes has no methods.
        /// </summary>
        [Test]
        public async Task EndProductHasTheMethodsOfTheDotsThatNotPurplePenMakes()
        {
            MapPresentation screened = MapPresentation.ScreenedLaserPrinting;
            MapPresentation withFineLines = screened with {
                DepthReductionMethods = new DepthReductionMethods(new Dictionary<InkUse, DepthReductionMethod> { { InkUse.Lines, ThresholdMethod.AmScreen("Fine", 150, 45, SpotFunction.Euclidean) } }, null,
                    new Dictionary<IofColorUse, DepthReductionMethod> { { new IofColorUse(IofColor.FromName("Brown 100%"), InkUse.Lines), ThresholdMethod.AmScreen("Finer", 200, 45, SpotFunction.Euclidean) } })
            };
            MapPresentationDialogViewModel dialog = Edit(screened);

            await EditMethodsAsync(isAccepted: false);
            Assert.That(dialog.IsChanged, Is.False);
            await EditMethodsAsync(isAccepted: true);
            Assert.That(dialog.Presentation, Is.EqualTo(withFineLines));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(withFineLines));
            dialog.SaveCommand.Execute(null);
            Assert.That(SavedPresentations.Selected, Is.EqualTo(withFineLines));

            dialog.IsRasterizedByDevice = true;
            Assert.That(dialog.EditDepthReductionMethodsCommand.CanExecute(null), Is.False);
            dialog.IsRasterizedByNotPurplePen = true;
            Assert.That(dialog.EditDepthReductionMethodsCommand.CanExecute(null), Is.True);
            Assert.That(dialog.Presentation, Is.EqualTo(screened));

            // Gives the lines a method, and those in brown 100 % one of their own, in the dialog of the methods.
            // isAccepted: whether the user accepts the dialog.
            async Task EditMethodsAsync(bool isAccepted)
            {
                openEvent.Answer = methodsDialog => {
                    DepthReductionMethodsDialogViewModel methods = (DepthReductionMethodsDialogViewModel)methodsDialog;
                    Assert.That(methods.Methods, Is.EqualTo(dialog.Presentation.DepthReductionMethods));
                    DepthReductionMethodRow lines = methods.Rows[1];
                    lines.IsAmScreen = true;
                    (lines.Frequency, lines.Angle, lines.MethodName) = (150, 45, "Fine");
                    methods.SelectedRow = lines;
                    methods.AddIofColorCommand.Execute(null);
                    IofColorMethodRow brownLines = methods.SelectedIofColor!;
                    brownLines.Color.SelectedOption = brownLines.Color.Options.Single(option => option.Answer?.IofColor?.Name == "Brown 100%");
                    (brownLines.Frequency, brownLines.MethodName) = (200, "Finer");
                    return Task.FromResult(isAccepted);
                };
                await dialog.EditDepthReductionMethodsCommand.ExecuteAsync(null);
            }
        }

        /// <summary>
        /// IOF colors have a shade table, which is PMS when the printing inks of the IOF print them, as spot colors. The map view shows each
        /// choice at once, and Save keeps it. The shade tables tell the view which ones the end product can have, and which one it has.
        /// </summary>
        [Test]
        public void IofColorsHaveAShadeTable()
        {
            MapPresentationDialogViewModel dialog = Edit(MapPresentation.PlatePrinting);
            Assert.That((dialog.HasNumbersOfMap, dialog.HasIofColors), Is.EqualTo((true, false)));
            Assert.That(dialog.ShadeTables.Select(shadeTable => shadeTable.Name.Key), Is.EqualTo(new[] { "ShadeTable_pms", "ShadeTable_iof-2024" }));

            dialog.HasIofColors = true;
            AssertShown(dialog, PresentationMedium.Paper, PresentationColorants.SpotColors, PresentationRasterizer.Device);
            Assert.That((dialog.HasNumbersOfMap, dialog.HasIofColors), Is.EqualTo((false, true)));
            AssertShadeTables((true, true), (false, false));
            dialog.ShadeTables[1].IsSelected = true;        // The view does not offer it.
            AssertShadeTables((true, true), (false, false));

            List<string> changed = new List<string>();
            foreach (ShadeTableOption shadeTable in dialog.ShadeTables)
                shadeTable.PropertyChanged += (sender, e) => changed.Add(shadeTable.Id);
            dialog.IsCmyk = true;
            Assert.That(changed.Distinct(), Is.EquivalentTo(new[] { "pms", "iof-2024" }));
            AssertShadeTables((true, true), (false, true));
            changed.Clear();
            dialog.ShadeTables[1].IsSelected = true;
            dialog.ShadeTables[0].IsSelected = false;       // The radio button that the other one unchecks.
            Assert.That(changed.Distinct(), Is.EquivalentTo(new[] { "pms", "iof-2024" }));
            AssertShadeTables((false, true), (true, true));

            MapPresentation presentation = MapPresentation.PlatePrinting with { MapColors = PresentationMapColors.IofColors, ShadeTableId = "iof-2024", Colorants = PresentationColorants.Cmyk };
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(presentation));
            dialog.SaveCommand.Execute(null);
            Assert.That(SavedPresentations.All[1], Is.EqualTo(presentation));

            dialog.IsSpotColors = true;
            AssertShadeTables((true, true), (false, false));
            MapPresentation withPrintingInks = MapPresentation.PlatePrinting with { MapColors = PresentationMapColors.IofColors };
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(withPrintingInks));
            dialog.SaveCommand.Execute(null);
            openEvent.RestartUserSettings();
            Assert.That(SavedPresentations.All[1], Is.EqualTo(withPrintingInks));

            // Checks which shade table is selected, and which ones the view offers.
            void AssertShadeTables(params (bool IsSelected, bool IsAvailable)[] expected)
            {
                Assert.That(dialog.ShadeTables.Select(shadeTable => (shadeTable.IsSelected, shadeTable.IsAvailable)), Is.EqualTo(expected));
            }
        }

        /// <summary>
        /// The dialog tells how the palette colors of the map are identified, also after the user has identified them from the dialog, and which
        /// shades the CMYK values do not reach: with PMS the purple of the course and of the map, and an own shade.
        /// </summary>
        [Test]
        public async Task DialogTellsTheIdentificationOfTheMapColors()
        {
            MapPresentationDialogViewModel dialog = Edit(MapPresentation.PublishedPdf);
            int count = openEvent.Controller.GetMapColorsToIdentify().Count;
            Assert.That(dialog.MapColorCounts, Is.EqualTo(new TextReference("MapPresentationDialog_mapColorCounts", 0, 0, count)));

            string ownColor = "";
            openEvent.Answer = view => {
                MapColorIdentificationDialogViewModel identification = (MapColorIdentificationDialogViewModel)view;
                identification.ConfirmSuggestionsCommand.Execute(null);
                MapColorRow own = identification.Rows.First(), notIdentified = identification.Rows.Last();
                own.SelectedOption = own.Options.Single(option => option.Input == MapColorAnswerInput.OwnShade);
                (own.Red, own.Green, own.Blue) = (0, 255, 0);
                ownColor = own.Name;
                notIdentified.IsConfirmed = false;
                return Task.FromResult(true);
            };
            Assert.That(dialog.IdentifyMapColorsCommand!.CanExecute(null), Is.True);
            await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)dialog.IdentifyMapColorsCommand).ExecuteAsync(null);
            openEvent.ViewModel.UpdateStateOnIdle();
            int confirmed = openEvent.Controller.GetMapColorIdentification().Answers.Count;
            Assert.That(dialog.MapColorCounts, Is.EqualTo(new TextReference("MapPresentationDialog_mapColorCounts", confirmed - 1, 1, count - confirmed)));
            Assert.That(dialog.ColorsOutsideCmykOpacity, Is.Zero, "the own numbers of the map have no shades");

            dialog.HasIofColors = true;
            TextReference purple = MapColorAnswerOption.NameOf(IofColor.Purple);
            Assert.That(dialog.ColorsOutsideCmykOpacity, Is.EqualTo(1));
            Assert.That(((TextReference)dialog.ColorsOutsideCmyk.Arguments[0]).Arguments, Is.EqualTo(new object[] { purple, TextReference.Literal(ownColor) }));
            dialog.ShadeTables[1].IsSelected = true;
            Assert.That(((TextReference)dialog.ColorsOutsideCmyk.Arguments[0]).Arguments, Is.EqualTo(new object[] { TextReference.Literal(ownColor) }));
            dialog.IsRgb = true;
            Assert.That(dialog.ColorsOutsideCmykOpacity, Is.Zero, "RGB shows the shades");
            dialog.IsSpotColors = true;
            Assert.That(((TextReference)dialog.ColorsOutsideCmyk.Arguments[0]).Arguments, Is.EqualTo(new object[] { TextReference.Literal(ownColor) }), "the printing inks have the shades of the IOF colors");
        }

        /// <summary>The map view shows the content that the end product has, as the user selects it.</summary>
        [Test]
        public void MapViewShowsTheContentOfTheEndProduct()
        {
            MapPresentationDialogViewModel dialog = Edit(MapPresentation.PlatePrinting);
            dialog.HasBaseMap = dialog.HasControlDescriptions = false;
            dialog.HasMapExchangesOnOneMap = true;
            dialog.CropsLargePrintArea = false;
            dialog.TurnsWidePage = true;

            MapPresentation presentation = MapPresentation.PlatePrinting with { HasBaseMap = false, HasControlDescriptions = false, HasMapExchangesOnOneMap = true, CropsLargePrintArea = false, TurnsWidePage = true };
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(presentation));
            Assert.That(dialog.Presentation, Is.EqualTo(presentation));
        }

        /// <summary>
        /// Save keeps the changes of an end product of the application in the user settings, and Restore makes it again as the
        /// application has it.
        /// </summary>
        [Test]
        public async Task ChangedEndProductOfTheApplicationIsSavedAndRestored()
        {
            MapPresentation changed = MapPresentation.PlatePrinting with { HasControlDescriptions = false };
            MapPresentationDialogViewModel dialog = Edit(MapPresentation.PlatePrinting);
            Assert.That((dialog.IsOfTheUser, dialog.SaveCommand.CanExecute(null), dialog.DeleteCommand.CanExecute(null)), Is.EqualTo((false, false, false)));
            Assert.That(dialog.Title.Key, Is.EqualTo("MapPresentationDialog_Text"));
            Assert.That(dialog.Title.Arguments, Is.EqualTo(new object[] { new TextReference("EndProduct_plate-printing") }));

            dialog.HasControlDescriptions = false;
            Assert.That((dialog.IsChanged, dialog.SaveCommand.CanExecute(null), dialog.DeleteCommand.CanExecute(null)), Is.EqualTo((true, true, true)));
            Assert.That(SavedPresentations.All, Does.Not.Contain(changed));

            dialog.SaveCommand.Execute(null);
            Assert.That((dialog.IsChanged, dialog.SaveCommand.CanExecute(null), dialog.DeleteCommand.CanExecute(null)), Is.EqualTo((false, false, true)));
            Assert.That(SavedPresentations.All[1], Is.EqualTo(changed));
            Assert.That(MenuItems[1], Is.EqualTo(changed));

            answers.Enqueue(MessageBoxButton.Yes);
            await dialog.DeleteCommand.ExecuteAsync(null);
            Assert.That(openEvent.Messages, Is.EqualTo(new[] { MiscText.RestoreEndProductQuestion }));
            Assert.That(SavedPresentations.All[1], Is.EqualTo(MapPresentation.PlatePrinting));
            Assert.That(dialog.Presentation, Is.EqualTo(MapPresentation.PlatePrinting));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.PlatePrinting));
            Assert.That(closed.IsCompleted, Is.False);
        }

        /// <summary>
        /// A new end product starts as a copy of the selected one, with a name that no other has. The user names it, saves it, and
        /// deletes it, which closes the dialog and shows the display.
        /// </summary>
        [Test]
        public async Task EndProductOfTheUserIsMadeRenamedAndDeleted()
        {
            openEvent.ViewModel.SelectEndProductCommand.Execute(MapPresentation.PublishedImage);
            MapPresentationDialogViewModel dialog = Open(openEvent.ViewModel.NewEndProductCommand.ExecuteAsync(null));
            Assert.That(dialog.Presentation, Is.EqualTo(MapPresentation.PublishedImage with { Id = null, Name = MiscText.NewEndProductName }));
            Assert.That((dialog.IsOfTheUser, dialog.SaveCommand.CanExecute(null), dialog.DeleteCommand.CanExecute(null)), Is.EqualTo((true, true, false)));

            dialog.Name = " ";
            Assert.That(dialog.SaveCommand.CanExecute(null), Is.False);
            dialog.Name = " Evening map ";
            dialog.IsCmyk = true;
            dialog.SaveCommand.Execute(null);
            MapPresentation eveningMap = MapPresentation.PublishedImage with { Id = null, Name = "Evening map", Colorants = PresentationColorants.Cmyk };
            Assert.That(dialog.Presentation, Is.EqualTo(eveningMap));
            Assert.That(SavedPresentations.Selected, Is.EqualTo(eveningMap));
            Assert.That(MenuItems.Last(), Is.EqualTo(eveningMap));

            Assert.That(openEvent.ViewModel.NewEndProductCommand.CanExecute(null), Is.True, "the dialog is open");
            await openEvent.ViewModel.NewEndProductCommand.ExecuteAsync(null);
            Assert.That(dialog.Name, Is.EqualTo(MiscText.NewEndProductName));
            dialog.Name = "evening map";
            Assert.That((dialog.UsedNameOpacity, dialog.SaveCommand.CanExecute(null)), Is.EqualTo((1.0, false)));
            dialog.Name = "Night map";
            Assert.That((dialog.UsedNameOpacity, dialog.SaveCommand.CanExecute(null)), Is.EqualTo((0.0, true)));
            dialog.SaveCommand.Execute(null);

            dialog.Name = "Dark map";
            dialog.SaveCommand.Execute(null);
            Assert.That(MenuItems.Skip(5).Select(presentation => presentation.Name), Is.EqualTo(new[] { "Evening map", "Dark map" }));

            answers.Enqueue(MessageBoxButton.No);
            await dialog.DeleteCommand.ExecuteAsync(null);
            Assert.That(MenuItems, Has.Count.EqualTo(7));
            answers.Enqueue(MessageBoxButton.Yes);
            await dialog.DeleteCommand.ExecuteAsync(null);
            Assert.That(openEvent.Messages, Is.EqualTo(Enumerable.Repeat(string.Format(MiscText.DeleteEndProductQuestion, "Dark map"), 2)));
            Assert.That(MenuItems.Skip(5), Is.EqualTo(new[] { eveningMap }));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.Display));
            Assert.That(closed.IsCompleted, Is.True);
        }

        /// <summary>
        /// An end product that presets of the print and export dialog use is not deleted, and the dialog names the presets. The presets follow a
        /// new name of the end product.
        /// </summary>
        [Test]
        public async Task EndProductOfAPresetStaysAndCanBeRenamed()
        {
            MapPresentationDialogViewModel dialog = Open(openEvent.ViewModel.NewEndProductCommand.ExecuteAsync(null));
            dialog.Name = "Evening map";
            dialog.SaveCommand.Execute(null);
            PrintAndExportPresets presets = OpenEvent.Presets;
            foreach (string name in new[] { "Race day", "Web" })
                presets.Save(new PrintAndExportPreset { Name = name, Outputs = new[] { RouteUse.Of(openEvent.CreateRequest("svg-file", dialog.Presentation)), RouteUse.Of(openEvent.CreateRequest("svg-file", MapPresentation.Display)) } });
            presets.WriteTo(UserSettings.Current);

            answers.Enqueue(MessageBoxButton.Ok);
            await dialog.DeleteCommand.ExecuteAsync(null);
            Assert.That(openEvent.Messages, Is.EqualTo(new[] { string.Format(MiscText.EndProductIsInPresets, "Evening map", "Race day, Web") }));
            Assert.That(MenuItems.Last(), Is.EqualTo(dialog.Presentation));
            Assert.That(closed.IsCompleted, Is.False);

            dialog.Name = "Night map";
            dialog.SaveCommand.Execute(null);
            Assert.That(OpenEvent.Presets.All.Where(preset => preset.Id == null).Select(preset => string.Join(", ", preset.Outputs.Select(output => output.Presentation))), Is.EqualTo(Enumerable.Repeat("user:Night map, application:display", 2)));
            openEvent.RestartUserSettings();
            Assert.That(OpenEvent.Presets.All.Last().Outputs[0].CreateRequest(null, OpenEvent.Presentations).Presentation, Is.EqualTo(dialog.Presentation));
        }

        /// <summary>The dialog takes no changes while the print and export dialog is open, which makes the end product that the map view shows.</summary>
        [Test]
        public async Task DialogWaitsForThePrintAndExportDialog()
        {
            MapPresentationDialogViewModel dialog = Edit(MapPresentation.PlatePrinting);
            dialog.HasBaseMap = false;
            openEvent.Answer = printAndExport => {
                Assert.That(dialog.IsBlocked, Is.True);
                Assert.That(((PrintAndExportDialogViewModel)printAndExport).Output.Presentation, Is.EqualTo(MapPresentation.PlatePrinting with { HasBaseMap = false }));
                return Task.FromResult(false);
            };
            await openEvent.ViewModel.PrintAndExportCommand.ExecuteAsync(PrintAndExportStart.CourseImages);
            Assert.That(dialog.IsBlocked, Is.False);
        }

        /// <summary>
        /// The dialog asks about the changes that the user has not saved when it closes, and when the user selects another end product in
        /// the submenu. Changes that the user does not save go from the map view too.
        /// </summary>
        /// <param name="answer">The answer of the user.</param>
        /// <param name="closes">Whether the dialog closes, or selects the other end product.</param>
        [Test]
        public async Task DialogAsksAboutTheChanges([Values(MessageBoxButton.Yes, MessageBoxButton.No, MessageBoxButton.Cancel)] MessageBoxButton answer, [Values] bool closes)
        {
            MapPresentation changed = MapPresentation.PlatePrinting with { TurnsWidePage = true };
            MapPresentationDialogViewModel dialog = Edit(MapPresentation.PlatePrinting);
            Assert.That(await dialog.DecideOnChangesAsync(), Is.True, "there are no changes");
            dialog.TurnsWidePage = true;

            answers.Enqueue(answer);
            if (closes)
                Assert.That(await dialog.DecideOnChangesAsync(), Is.EqualTo(answer != MessageBoxButton.Cancel));
            else
                await openEvent.ViewModel.SelectEndProductCommand.ExecuteAsync(MapPresentation.PublishedPdf);

            Assert.That(openEvent.Messages, Is.EqualTo(new[] { MiscText.SaveEndProductQuestion }));
            Assert.That(SavedPresentations.All[1], Is.EqualTo((answer == MessageBoxButton.Yes) ? changed : MapPresentation.PlatePrinting));
            MapPresentation goesOnWith = (answer == MessageBoxButton.Cancel) ? changed : closes ? SavedPresentations.All[1] : MapPresentation.PublishedPdf;
            Assert.That(dialog.Presentation, Is.EqualTo(goesOnWith));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(goesOnWith));
        }

        /// <summary>
        /// The submenu has the former name of an end product that the user has renamed and not saved. When the user selects it there and
        /// saves the changes, the dialog and the map view go on with it.
        /// </summary>
        [Test]
        public async Task RenamedEndProductStaysSelected()
        {
            MapPresentationDialogViewModel dialog = Open(openEvent.ViewModel.NewEndProductCommand.ExecuteAsync(null));
            dialog.SaveCommand.Execute(null);
            MapPresentation former = MenuItems.Last();
            dialog.Name = "Evening map";

            answers.Enqueue(MessageBoxButton.Yes);
            await openEvent.ViewModel.SelectEndProductCommand.ExecuteAsync(former);
            Assert.That(dialog.Presentation, Is.EqualTo(former with { Name = "Evening map" }));
            Assert.That(SavedPresentations.Selected, Is.EqualTo(dialog.Presentation));
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(dialog.Presentation));
        }

        /// <summary>A name does not show in the map, so the map view does not draw the map again while the user writes one. A choice draws it once.</summary>
        [Test]
        public void MapViewDrawsAgainForAChoiceAndNotForAName()
        {
            MapPresentationDialogViewModel dialog = Open(openEvent.ViewModel.NewEndProductCommand.ExecuteAsync(null));
            int drawings = 0;
            Shown.Changed += () => ++drawings;

            dialog.Name = "Evening map";
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(dialog.Presentation));
            Assert.That(drawings, Is.Zero);
            dialog.IsPaper = true;
            Assert.That(drawings, Is.EqualTo(1));
        }

        /// <summary>The dialog stays open with its changes when the user opens another event, whose map shows them.</summary>
        [Test]
        public async Task MapOfAnotherEventShowsTheChanges()
        {
            MapPresentationDialogViewModel dialog = Edit(MapPresentation.PlatePrinting);
            dialog.IsRgb = true;
            string copy = Path.Combine(openEvent.Folder, "copy.ppen");
            File.Copy(Path.Combine(openEvent.Folder, "GRC.ppen"), copy);
            Assert.That(await openEvent.Controller.LoadNewFile(copy), Is.True);
            openEvent.ViewModel.UpdateStateOnIdle();
            Assert.That(Shown.Drawing.Presentation, Is.EqualTo(MapPresentation.PlatePrinting with { Colorants = PresentationColorants.Rgb }));
        }

        // What the map view shows.
        private MapDisplay Shown => openEvent.ViewModel.MapDisplay!;

        // The end products that the user settings have.
        private static MapPresentations SavedPresentations => MapPresentations.ReadFrom(UserSettings.Current);

        // The end products in the submenu, after an update.
        private IReadOnlyList<MapPresentation> MenuItems {
            get {
                openEvent.ViewModel.UpdateStateOnIdle();
                return openEvent.ViewModel.EndProducts.Select(item => item.Presentation).ToList();
            }
        }

        // Selects an end product, and opens the dialog that changes it.
        private MapPresentationDialogViewModel Edit(MapPresentation presentation)
        {
            openEvent.ViewModel.SelectEndProductCommand.Execute(presentation);
            Assert.That(openEvent.ViewModel.EditEndProductCommand.CanExecute(null), Is.True);
            MapPresentationDialogViewModel dialog = Open(openEvent.ViewModel.EditEndProductCommand.ExecuteAsync(null));
            Assert.That(openEvent.ViewModel.EditEndProductCommand.CanExecute(null), Is.False, "the dialog is open");
            Assert.That(dialog.Presentation, Is.EqualTo(presentation));
            return dialog;
        }

        // The dialog that a command has opened.
        // command: the run of the command, which ends when the dialog is closed.
        private MapPresentationDialogViewModel Open(Task command)
        {
            closed = command;
            Assert.That(closed.IsCompleted, Is.False);
            return (MapPresentationDialogViewModel)openEvent.OwnedDialogs.Last();
        }

        // Check the choices in the dialog and in the map view.
        private void AssertShown(MapPresentationDialogViewModel dialog, PresentationMedium medium, PresentationColorants colorants, PresentationRasterizer rasterizer)
        {
            foreach (MapPresentation presentation in new[] { dialog.Presentation, Shown.Drawing.Presentation })
                Assert.That((presentation.Medium, presentation.Colorants, presentation.Rasterizer), Is.EqualTo((medium, colorants, rasterizer)));
        }
    }
}
