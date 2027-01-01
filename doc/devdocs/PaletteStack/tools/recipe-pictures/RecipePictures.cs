// RecipePictures.cs
//
// The pictures of the recipe panel in the descriptions, each with the recipe, the step and the choices that it shows.

using System.Drawing;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvPurplePen.Views;
using PurplePen;
using PurplePen.MapModel;
using PurplePen.ViewModels;
using SkiaSharp;

/// <summary>
/// Makes the choices of each picture in the main window, and cuts the picture from the window. The pictures of the menu and of the panel have two
/// pixels to a unit of the window, and those of the whole window have one.
/// </summary>
internal sealed class RecipePictures
{
    private const int WindowWidth = 1198, WindowHeight = 780, ToolBarTop = 22, PixelsPerUnit = 2, Gap = 40;

    private readonly MainWindow window;
    private readonly bool isFinnish;
    private readonly string folder;

    // window: the main window, with an event whose map has real world coordinates.
    // isFinnish: whether the names of the recipes and of the files are in Finnish.
    // folder: the folder of the pictures.
    public RecipePictures(MainWindow window, bool isFinnish, string folder)
    {
        this.window = window;
        this.isFinnish = isFinnish;
        this.folder = folder;
    }

    // The pictures by their names.
    private IReadOnlyDictionary<string, Func<Task>> All => new Dictionary<string, Func<Task>> {
        { "menu", DrawMenuAsync }, { "content", DrawContentAsync }, { "control-descriptions", DrawControlDescriptionsAsync }, { "format", DrawFormatAsync }, { "destination", DrawDestinationAsync },
        { "folder", DrawFolderAsync }, { "file-numbers", DrawFileNumbersAsync }, { "command", DrawCommandAsync }, { "course-data", DrawCourseDataAsync }, { "steps", DrawStepsAsync }, { "limits", DrawLimitsAsync }, { "flags", DrawFlagsAsync },
        { "questions", DrawQuestionsAsync }, { "panel", DrawPanelAsync }, { "target-device", DrawTargetDeviceAsync }, { "page", DrawPageAsync }, { "proof-devices", DrawProofDevicesAsync },
    };

    // Draws pictures.
    // names: their names, or none for all of them.
    public async Task DrawAsync(string[] names)
    {
        await ResizeAsync(WindowHeight);
        foreach ((string name, Func<Task> drawAsync) in All.Where(picture => names.Length == 0 || names.Contains(picture.Key))) {
            Window.IsPageShown = false;
            Panel.HideCommand.Execute(null);
            await ResizeAsync(WindowHeight);
            await drawAsync();
        }
    }

    // ===== The pictures of the menu and of the panel =====

    // The open menu of the recipes, with the end of the toolbar. The recipe of the user has a change.
    private async Task DrawMenuAsync()
    {
        const int Margin = 12;
        EditRelayMaps();
        Select(Formats, PrintFormat.Svg);
        Panel.HideCommand.Execute(null);
        Window.UpdateStateOnIdle();
        MenuItem menu = Find<MenuItem>("recipeMenuItem");
        menu.IsSubMenuOpen = true;
        Save("menu", await CutAsync(() => {
            SKRectI entries = SKRectI.Union(PlaceOf(menu.ContainerFromIndex(0)!), PlaceOf(menu.ContainerFromIndex(menu.ItemCount - 1)!));
            return new SKRectI(entries.Left - Margin * PixelsPerUnit, ToolBarTop * PixelsPerUnit, WindowWidth * PixelsPerUnit, entries.Bottom + Margin * PixelsPerUnit);
        }));
        menu.IsSubMenuOpen = false;
    }

    private async Task DrawContentAsync()
    {
        EditPreset(Recipe.ProcessTonesId, RecipeStep.Content);
        SKBitmap maps = await CutPanelAsync();
        Select(Panel.ContentStep.Contents, PrintContent.CourseData);
        Save("content", maps, await CutPanelAsync());
        Select(Panel.ContentStep.Contents, PrintContent.CourseMaps);
    }

    private async Task DrawControlDescriptionsAsync()
    {
        await ResizeAsync(847);
        EditOwn("Tulosta rastinmääritteet", "Print Control Descriptions", RecipeStep.Content, new Recipe {
            Content = PrintContent.Descriptions, Connection = DeviceConnection.Direct, Format = PrintFormat.Raster, AskedQuestions = new[] { RecipeQuestion.Courses, RecipeQuestion.DescriptionCopies },
        });
        SKBitmap content = await CutPanelAsync();
        Open(RecipeStep.Page);
        Save("control-descriptions", new[] { (content, 0), (await CutAsync(() => PlaceOfChoices(380)), PlaceOfChoices(0).Top - PlaceOfPanel().Top) });
    }

    private async Task DrawFormatAsync()
    {
        await ResizeAsync(806);
        EditPreset(Recipe.ProcessTonesId, RecipeStep.Format);
        Select(Formats, PrintFormat.Jpeg);
        SKBitmap jpeg = await CutPanelAsync();
        Select(Formats, PrintFormat.Pdf);
        EditPreset(Recipe.ScreenedLaserPrintingId, RecipeStep.Format);
        Save("format", jpeg, await CutPanelAsync());
    }

    private async Task DrawDestinationAsync()
    {
        EditOwn("Tulosta iltarastit", "Print the Evening Event", RecipeStep.Destination, new Recipe {
            Look = MapPresentation.ProcessTones, Connection = DeviceConnection.Direct, Format = PrintFormat.Raster, AskedQuestions = new[] { RecipeQuestion.Courses, RecipeQuestion.Copies },
        });
        SKBitmap direct = await CutPanelAsync();
        EditPreset(Recipe.PlatePrintingId, RecipeStep.Destination);
        SKBitmap file = await CutPanelAsync();
        EditOwn("Vie radat tulospalveluun", "Export for the Results", RecipeStep.Destination, new Recipe {
            Content = PrintContent.CourseData, PresentationDevice = PresentationDevice.None, Connection = DeviceConnection.File, Format = PrintFormat.IofXml, AskedQuestions = new[] { RecipeQuestion.Folder },
        });
        Save("destination", direct, file, await CutPanelAsync());
    }

    // The folder below the connection File: from the folder of the event, and another one. And the question of the folder at a run.
    private async Task DrawFolderAsync()
    {
        const int Height = 296;
        await ResizeAsync(WindowHeight + 40);
        EditOwn("Vie painotaloon", "Export for the Print Shop", RecipeStep.Destination, MakePdf() with { RouteSettings = new RouteSettings { OutputFolder = new OutputFolder(BaseFolder.EventFile, "../" + Name("Painotalo", "Print Shop")) } });
        SKBitmap fromEvent = await CutAsync(() => PlaceOfConnection(Height));
        EditOwn("Vie kuvat verkkosivulle", "Export to the Web Site", RecipeStep.Destination, MakeImagesForDisplay(RecipeQuestion.Folder) with { RouteSettings = new RouteSettings { OutputFolder = new OutputFolder(BaseFolder.Other, "/home/user/Web Site/Results/2024/Lord Hill") } });
        SKBitmap absolute = await CutAsync(() => PlaceOfConnection(Height));
        await RunAsync();
        Save("folder", fromEvent, absolute, await CutAsync(() => PlaceOfPanel() with { Bottom = PlaceOfPanel().Top + Height * PixelsPerUnit }));
    }

    // The open list of the numbers of the files, two of which PNG does not allow.
    private async Task DrawFileNumbersAsync()
    {
        EditOwn("Vie kuvat verkkosivulle", "Export to the Web Site", RecipeStep.Destination, MakeImagesForDisplay());
        await SettleAsync();
        Find<ComboBox>("fileDivisionComboBox").IsDropDownOpen = true;
        await SettleAsync();
        Save("file-numbers", await CutAsync(() => PlaceOfConnection(282) with { Left = PlaceOfPanel().Left }));
        Find<ComboBox>("fileDivisionComboBox").IsDropDownOpen = false;
    }

    private async Task DrawCommandAsync()
    {
        Window.PrintAndExportCommand.Execute(PrintAndExportStart.CourseSvg);
        await SettleAsync();
        Open(RecipeStep.Format);
        Save("command", await CutPanelAsync());
    }

    private async Task DrawCourseDataAsync()
    {
        EditOwn("Vie rastit GPS-laitteeseen", "Export Waypoints", RecipeStep.Format, new Recipe {
            Content = PrintContent.CourseData, PresentationDevice = PresentationDevice.None, Connection = DeviceConnection.File, Format = PrintFormat.Gpx, AskedQuestions = new[] { RecipeQuestion.Courses },
        });
        Save("course-data", await CutPanelAsync());
    }

    // The choices of each step, in two rows.
    private async Task DrawStepsAsync()
    {
        const int Height = 520;
        await ResizeAsync(960);
        RecipeQuestion[] asked = new[] { RecipeQuestion.Courses, RecipeQuestion.TargetDevice, RecipeQuestion.Folder, RecipeQuestion.FileNames }.Concat(QuestionsOf(RecipeStep.Page)).ToArray();
        EditOwn("Vie rasteripisteinä", "Export the Screen Dots", RecipeStep.Content, MakePdf(asked) with { Look = MapPresentation.ScreenedLaserPrinting with { MapColors = PresentationMapColors.IofColors }, Format = PrintFormat.SeparatedTiff });
        List<(SKBitmap, int)> steps = new List<(SKBitmap, int)>();
        foreach (RecipeStep step in RecipeSteps.All) {
            Open(step);
            steps.Add((await CutAsync(() => PlaceOfChoices(Height)), 0));
        }
        Save("steps", steps.Chunk((steps.Count + 1) / 2).ToArray());
    }

    // Colorants that need two other answers, a recipe whose decided format has the whole event, and that format with the courses that the user selects.
    private async Task DrawLimitsAsync()
    {
        const int Height = 420;
        EditOwn("Vie kuvat verkkosivulle", "Export to the Web Site", RecipeStep.Colorants, MakeImagesForDisplay());
        SKBitmap needsTwoAnswers = await CutAsync(() => PlaceOfChoices(Height));
        EditOwn("Vie tulospalveluun", "Export for the Results", RecipeStep.Content, new Recipe {
            Content = PrintContent.CourseData, PresentationDevice = PresentationDevice.None, Connection = DeviceConnection.File, Format = PrintFormat.IofXml, AskedQuestions = new[] { RecipeQuestion.Folder },
        });
        SKBitmap hasWholeEvent = await CutAsync(() => PlaceOfChoices(Height));
        Panel.FormatTab.FormatQuestion.IsAsked = true;
        Panel.ContentStep.HasSelectedCourses = true;
        Open(RecipeStep.Format);
        Save("limits", needsTwoAnswers, hasWholeEvent, await CutAsync(() => PlaceOfChoices(Height)));
    }

    private async Task DrawFlagsAsync()
    {
        EditRelayMaps();
        SKBitmap allCourses = await CutPanelAsync();
        Panel.ContentStep.HasSelectedCourses = true;
        await SettleAsync();
        Control flag = window.GetVisualDescendants().OfType<RecipeQuestionView>().Single(view => view.Question == Panel.ContentStep.CoursesQuestion).GetVisualDescendants().OfType<Control>().Single(control => control.Name == "PART_Flag");
        window.MouseMove(flag.TranslatePoint(new Avalonia.Point(flag.Bounds.Width / 2, flag.Bounds.Height / 2), window)!.Value);
        await SettleAsync(2500);
        Save("flags", allCourses, await CutPanelAsync());
        window.MouseMove(default);
        Panel.ContentStep.HasAllCourses = true;
    }

    // The questions of a run, with the end of the toolbar, which has the button that runs the recipe.
    private async Task DrawQuestionsAsync()
    {
        await ResizeAsync(600);
        EditRelayMaps();
        await RunAsync();
        SKRectI PlaceOfRun() => PlaceOfPanel() with { Top = ToolBarTop * PixelsPerUnit, Bottom = (int)window.ClientSize.Height * PixelsPerUnit };
        SKBitmap withColumn = await CutAsync(PlaceOfRun);
        Panel.ToggleStepColumnCommand.Execute(null);
        Panel.NextCommand.Execute(null);
        SKBitmap withoutColumn = await CutAsync(PlaceOfRun);
        Panel.SelectedStep = Panel.ConfirmationStep;
        Save("questions", withColumn, withoutColumn, await CutAsync(PlaceOfRun));
        Panel.ToggleStepColumnCommand.Execute(null);
    }

    // ===== The pictures of the whole window =====

    private async Task DrawPanelAsync()
    {
        IEnumerable<MapColorToIdentify> suggested = Panel.Controller!.GetMapColorsToIdentify().Where(color => color.Suggestion != null);
        Panel.Controller.SetMapColorIdentification(new MapColorIdentification(suggested.Select(color => KeyValuePair.Create(color.Key, color.Suggestion!.Answer))));
        Window.UpdateStateOnIdle();
        RecipeQuestion[] asked = QuestionsOf(RecipeStep.Content, RecipeStep.Destination, RecipeStep.Format, RecipeStep.Page);
        EditOwn("Vie viestikartat", "Export Relay Maps", RecipeStep.MapColors, MakePdf(asked) with { Look = MapPresentation.ProcessTones with { MapColors = PresentationMapColors.IofColors } });
        await ShowControlAsync("106", 2.84F, new SizeF(6, -2));
        await SaveWindowAsync("panel");
    }

    private async Task DrawTargetDeviceAsync()
    {
        string device = DeviceProfiles.Write(new DeviceProfile(Name("Seuran tulostin", "Club printer"), 600, 600, Colorant.ProcessColorants));
        EditPreset(Recipe.ScreenedLaserPrintingId, RecipeStep.Destination);
        SelectDevice(device);
        await ShowControlAsync("106", 6.5F, new SizeF(1, 0));
        await SaveWindowAsync("target-device");
    }

    private async Task DrawPageAsync()
    {
        EditPreset(Recipe.ScreenedLaserPrintingId, RecipeStep.Page);
        SelectDevice(DeviceProfiles.BrotherMfcL9550CdwId);
        Panel.PageTab.TurnsWidePage = true;
        await ShowControlAsync("106", 1, SizeF.Empty);
        Window.IsPageShown = true;
        await SettleAsync(1000);
        Find<Button>("fitPageButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await SaveWindowAsync("page");
    }

    // The same place of the proofs of one recipe for each presentation device.
    private async Task DrawProofDevicesAsync()
    {
        const float SideInHundredths = 45, Dpi = 1200;
        EditOwn("Vie kartat", "Export the Maps", RecipeStep.Destination, MakePdf());
        Window.SelectedTabIndex = 1;
        Window.UpdateStateOnIdle();
        EventDB eventDB = Panel.Controller!.GetEventDB();
        PointF control = eventDB.AllControlPointIds.Select(id => eventDB.GetControl(id)).First(candidate => candidate.code == "106").location;
        Window.IsPageShown = true;
        List<SKBitmap> proofs = new List<SKBitmap>();
        foreach (PresentationDevice device in new[] { PresentationDevice.Printer, PresentationDevice.PrintingPress, PresentationDevice.Display }) {
            Select(Panel.DestinationTab.Devices, device);
            Window.UpdateStateOnIdle();
            await SettleAsync(1000);
            PreviewPage page = Window.Page.Pages[0];
            PointF middle = page.PlaceOfMap.FindOnPage(control);
            SKBitmap proof = new SKBitmap((int)(SideInHundredths * Dpi / 100), (int)(SideInHundredths * Dpi / 100));
            using SKCanvas canvas = new SKCanvas(proof);
            canvas.Clear(SKColors.White);
            canvas.Scale(Dpi / 100);
            RectangleF area = new RectangleF(middle.X - SideInHundredths / 2, middle.Y - SideInHundredths / 2, SideInHundredths, SideInHundredths);
            canvas.Translate(-area.Left, -area.Top);
            using Skia_GraphicsTarget target = new Skia_GraphicsTarget(canvas, ownCanvas: false, Window.Page.ColorConverter);
            page.Draw(target, area, 100 / Dpi, CancellationToken.None);
            proofs.Add(proof);
        }
        if (!isFinnish)
            Save("proof-devices", proofs.ToArray());
        Window.IsPageShown = false;
    }

    // ===== What the user does =====

    private MainWindowViewModel Window => (MainWindowViewModel)window.DataContext!;

    private RecipePanelViewModel Panel => Window.RecipePanel;

    private IEnumerable<PrintAndExportOption> Formats => Panel.FormatTab.Groups.SelectMany(group => group.Options);

    private string Name(string finnish, string english)
    {
        return isFinnish ? finnish : english;
    }

    private void Open(RecipeStep step)
    {
        Panel.SelectedStep = Panel.Steps.Single(candidate => candidate.Step == step);
    }

    // Selects the option whose name is that of a value.
    private static void Select(IEnumerable<PrintAndExportOption> options, object value)
    {
        options.Single(option => option.Name.Key!.EndsWith("_" + value)).IsSelected = true;
    }

    private void SelectDevice(string id)
    {
        TargetDeviceTabViewModel tab = Panel.DestinationTab.TargetDevice;
        tab.Device = tab.Devices.Single(device => device.Id == id);
    }

    private void EditPreset(string id, RecipeStep step)
    {
        Window.SelectPresetRecipeCommand.Execute(id);
        Panel.EditCommand.Execute(null);
        Open(step);
    }

    // Saves a recipe of the user, and shows one of its steps.
    private void EditOwn(string finnishName, string englishName, RecipeStep step, Recipe recipe)
    {
        Window.SelectRecipeCommand.Execute(null);
        Window.SelectRecipeCommand.Execute(recipe with { Name = "Values" });
        Panel.EditCommand.Execute(null);
        Panel.Name = Name(finnishName, englishName);
        Panel.SaveCommand.Execute(null);
        Open(step);
    }

    private void EditRelayMaps()
    {
        EditOwn("Vie viestikartat", "Export Relay Maps", RecipeStep.Content, MakePdf(RecipeQuestion.Courses, RecipeQuestion.Colorants, RecipeQuestion.Folder) with { AsksConfirmation = true });
    }

    // Makes a recipe that exports the course maps into PDF files.
    private static Recipe MakePdf(params RecipeQuestion[] asked)
    {
        return new Recipe { Look = MapPresentation.ProcessTones, Connection = DeviceConnection.File, Format = PrintFormat.Pdf, AskedQuestions = asked };
    }

    // Makes a recipe that exports images of the course maps for a web page.
    private static Recipe MakeImagesForDisplay(params RecipeQuestion[] asked)
    {
        return new Recipe { Look = MapPresentation.Display, PresentationDevice = PresentationDevice.Display, Connection = DeviceConnection.File, Format = PrintFormat.Png, AskedQuestions = asked };
    }

    private static RecipeQuestion[] QuestionsOf(params RecipeStep[] steps)
    {
        return steps.SelectMany(RecipeSteps.QuestionsOf).ToArray();
    }

    // Presses the button of the toolbar that runs the selected recipe, which opens its questions.
    private async Task RunAsync()
    {
        Panel.HideCommand.Execute(null);
        Window.RunRecipeCommand.Execute(null);
        await SettleAsync();
    }

    // Shows the first course with a place beside one of its controls in the middle of the map view.
    // offset: the place from the control, in millimeters on the map.
    private async Task ShowControlAsync(string code, float zoom, SizeF offset)
    {
        Window.SelectedTabIndex = 1;
        Window.UpdateStateOnIdle();
        await SettleAsync(1000);
        EventDB eventDB = Panel.Controller!.GetEventDB();
        PointF control = eventDB.AllControlPointIds.Select(id => eventDB.GetControl(id)).First(candidate => candidate.code == code).location;
        Window.MapZoomFactor = zoom;
        Window.MapViewport.ShowArea(MapAreaShowMode.FitRectangle, new RectangleF(control + offset, SizeF.Empty));
    }

    // ===== The drawing =====

    private TControl Find<TControl>(string? name = null) where TControl : Control
    {
        return window.GetVisualDescendants().OfType<TControl>().Single(control => name == null || control.Name == name);
    }

    private async Task ResizeAsync(int height)
    {
        (window.Width, window.Height) = (WindowWidth, height);
        await SettleAsync(500);
    }

    // Lets the window lay itself out and draw the map.
    private static async Task SettleAsync(int milliseconds = 300)
    {
        for (int elapsed = 0; elapsed < milliseconds; elapsed += 50) {
            await Task.Delay(50);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    // The place of a control in the pictures of two pixels to a unit.
    private SKRectI PlaceOf(Control control)
    {
        Avalonia.Point corner = control.TranslatePoint(default, window)!.Value;
        return SKRectI.Create((int)Math.Round(corner.X * PixelsPerUnit), (int)Math.Round(corner.Y * PixelsPerUnit), (int)Math.Round(control.Bounds.Width * PixelsPerUnit), (int)Math.Round(control.Bounds.Height * PixelsPerUnit));
    }

    private SKRectI PlaceOfPanel()
    {
        return PlaceOf(Find<RecipePanel>());
    }

    // The place of the choices of the open step, with the lines at their left and above them.
    // height: the height, in units.
    private SKRectI PlaceOfChoices(int height)
    {
        SKRectI choices = PlaceOf(Find<ScrollViewer>("stepScrollViewer"));
        return new SKRectI(choices.Left - PixelsPerUnit, choices.Top - PixelsPerUnit, PlaceOfPanel().Right, choices.Top + height * PixelsPerUnit);
    }

    // The place of the question of the connection, with what is below it.
    // height: the height, in units.
    private SKRectI PlaceOfConnection(int height)
    {
        SKRectI choices = PlaceOfChoices(0), connection = PlaceOf(window.GetVisualDescendants().OfType<RecipeQuestionView>().Single(view => view.Question == Panel.DestinationTab.ConnectionQuestion));
        return choices with { Top = connection.Top - 8 * PixelsPerUnit, Bottom = connection.Top + height * PixelsPerUnit };
    }

    private async Task<SKBitmap> DrawWindowAsync(double scaling)
    {
        if (window.RenderScaling != scaling)
            window.SetRenderScaling(scaling);
        await SettleAsync();
        using MemoryStream stream = new MemoryStream();
        window.CaptureRenderedFrame()!.Save(stream);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    private async Task<SKBitmap> CutAsync(Func<SKRectI> findPlace)
    {
        using SKBitmap whole = await DrawWindowAsync(PixelsPerUnit);
        SKRectI place = findPlace();
        SKBitmap part = new SKBitmap(place.Width, place.Height);
        using SKCanvas canvas = new SKCanvas(part);
        canvas.DrawBitmap(whole, -place.Left, -place.Top);
        return part;
    }

    private Task<SKBitmap> CutPanelAsync()
    {
        return CutAsync(PlaceOfPanel);
    }

    private async Task SaveWindowAsync(string name)
    {
        window.SetRenderScaling(1);
        await SettleAsync(4000);
        Write(name, await DrawWindowAsync(1));
    }

    private void Save(string name, params SKBitmap[] row)
    {
        Save(name, row.Select(picture => (picture, 0)).ToArray());
    }

    // Saves rows of pictures as one picture. Each has its distance from the top of its row.
    private void Save(string name, params (SKBitmap Picture, int Top)[][] rows)
    {
        int width = rows.Max(row => row.Sum(one => one.Picture.Width + Gap) - Gap), height = rows.Sum(row => HeightOf(row) + Gap) - Gap, y = 0;
        using SKBitmap all = new SKBitmap(width, height);
        using SKCanvas canvas = new SKCanvas(all);
        canvas.Clear(SKColors.White);
        foreach ((SKBitmap Picture, int Top)[] row in rows) {
            int x = 0;
            foreach ((SKBitmap picture, int top) in row) {
                canvas.DrawBitmap(picture, x, y + top);
                x += picture.Width + Gap;
            }
            y += HeightOf(row) + Gap;
        }
        Write(name, all);

        static int HeightOf((SKBitmap Picture, int Top)[] row) => row.Max(one => one.Top + one.Picture.Height);
    }

    private void Write(string name, SKBitmap picture)
    {
        string file = Path.Combine(folder, name + (isFinnish ? "-fi" : "") + ".png");
        using (FileStream stream = File.Create(file))
            picture.Encode(stream, SKEncodedImageFormat.Png, 100);
        Console.WriteLine($"{file}: {picture.Width} x {picture.Height}");
    }
}
