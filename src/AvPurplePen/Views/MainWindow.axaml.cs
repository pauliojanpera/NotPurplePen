// MainWindow.axaml.cs
//
// Code-behind for the main window. Handles UI events that need
// direct window interaction (like showing modal dialogs), which
// don't fit cleanly into the ViewModel layer.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvPurplePen.Controls;
using AvUtil;
using PurplePen;
using PurplePen.ViewModels;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace AvPurplePen.Views
{
    /// <summary>
    /// The main application window.
    /// </summary>
    public partial class MainWindow : Window
    {
        private MousePointerShape _mapMousePointerShape = new MousePointerShape(PredefinedMousePointerShape.Arrow);
        private MousePointerShape _topologyMousePointerShape = new MousePointerShape(PredefinedMousePointerShape.Arrow);

        // Set to true once the user has confirmed exit (the current file was closed
        // successfully). While false, the window's close button (the X) is intercepted
        // and routed through the Exit command so the user is prompted to save first.
        private bool exitConfirmed = false;

        // The ViewModel whose ExitRequested event we are currently subscribed to.
        // Tracked so we can unsubscribe when the DataContext changes.
        private MainWindowViewModel? subscribedViewModel;

        // The width of the editing tools of the toolbar with their texts, as they last had them.
        private double widthOfToolsWithTexts;

        // Hides what came of the last run after a while.
        private readonly DispatcherTimer noticeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };

        // The shortcuts of the window and of the main menu that a text field has for itself while it has the focus.
        private readonly List<KeyBinding> waitingKeyBindings = new List<KeyBinding>();
        private readonly Dictionary<NativeMenuItem, KeyGesture> waitingGestures = new Dictionary<NativeMenuItem, KeyGesture>();

        // Has the MousePointerShape that should be used in the map viewer.
        public static readonly DirectProperty<MainWindow, MousePointerShape> MapMousePointerShapeProperty =
                AvaloniaProperty.RegisterDirect<MainWindow, MousePointerShape>(
                    nameof(MapMousePointerShape),
                    getter: o => o.MapMousePointerShape,
                    setter: (o, value) => o.MapMousePointerShape = value);

        // Has the MousePointerShape that should be used in the topology view.
        public static readonly DirectProperty<MainWindow, MousePointerShape> TopologyMousePointerShapeProperty =
                AvaloniaProperty.RegisterDirect<MainWindow, MousePointerShape>(
                    nameof(TopologyMousePointerShape),
                    getter: o => o.TopologyMousePointerShape,
                    setter: (o, value) => o.TopologyMousePointerShape = value);

        /// <summary>
        /// Initializes the main window and its components.
        /// </summary>
        public MainWindow()
        {
            InitializeComponent();
            ApplicationIdleService.ApplicationIdle += ApplicationIdle;

            // Track modifier-key state at the window level (tunneling, including handled events) so it is
            // current regardless of which child control has focus when the Help menu is opened.
            AddHandler(KeyDownEvent, TrackModifiers, RoutingStrategies.Tunnel, handledEventsToo: true);
            AddHandler(KeyUpEvent, TrackModifiers, RoutingStrategies.Tunnel, handledEventsToo: true);

            // The arrow keys that scroll the map. Tunneling, so the window sees them before the focused
            // control does; otherwise a control such as the course tab strip, once clicked, would take
            // the arrow keys for its own navigation.
            AddHandler(KeyDownEvent, MainWindow_KeyDown, RoutingStrategies.Tunnel);

            // The Escape key (cancel mode or clear selection). Bubbling, and not for handled events, so the
            // focused control gets the key first; in particular the in-window menu, entered with Alt, must
            // be able to use Escape to close itself.
            AddHandler(KeyDownEvent, MainWindow_EscapeKeyDown, RoutingStrategies.Bubble);

            // Any menu in the window closing: the main menu bar or a toolbar drop-down. Avalonia leaves the
            // keyboard focus on a menu after it closes, which would keep taking the arrow keys and Escape.
            AddHandler(MenuBase.ClosedEvent, Menu_Closed, RoutingStrategies.Bubble, handledEventsToo: true);

            // The keys that edit a text belong to the text field that has the focus.
            AddHandler(GotFocusEvent, (sender, e) => GiveKeysToTextField(e.Source is TextBox), RoutingStrategies.Bubble, handledEventsToo: true);
            AddHandler(LostFocusEvent, (sender, e) => GiveKeysToTextField(false), RoutingStrategies.Bubble, handledEventsToo: true);

            // The tools of the recipe always fit in the toolbar.
            foreach (Control part in new Control[] { toolbar, recipeTools, editingTools })
                part.SizeChanged += (sender, e) => FitToolbar();

            // The recipe panel takes its place from the map or from the page, which stays where it is.
            recipePanelPlace.PropertyChanged += (sender, e) => {
                if (e.Property == IsVisibleProperty)
                    KeepPlaceAtNextResize();
            };
            recipePanel.PropertyChanged += (sender, e) => {
                if (e.Property == WidthProperty)
                    KeepPlaceAtNextResize();
            };

            DoubleClicks.TakeAsOnePress(runRecipeButton);
            noticeTimer.Tick += (sender, e) => HideNotice();
            notice.PointerPressed += (sender, e) => HideNotice();
            notice.PropertyChanged += (sender, e) => {
                if (e.Property == IsVisibleProperty) {
                    noticeTimer.Stop();
                    noticeTimer.IsEnabled = notice.IsVisible;
                }
            };

            // The window's close button (the X) and the File/Exit menu both route through
            // the ViewModel's Exit command, which prompts to save before allowing the exit.
            DataContextChanged += MainWindow_DataContextChanged;
            Closing += MainWindow_Closing;
            Activated += MainWindow_Activated;
        }

        // Keep our subscription to the ViewModel's ExitRequested event in sync with the
        // current DataContext.
        private void MainWindow_DataContextChanged(object? sender, EventArgs e)
        {
            if (subscribedViewModel != null) {
                subscribedViewModel.ExitRequested -= ViewModel_ExitRequested;
                subscribedViewModel.ReloadInitialScreenRequested -= ViewModel_ReloadInitialScreenRequested;
                subscribedViewModel.Colorants.CollectionChanged -= ViewModel_ColorantsChanged;
                subscribedViewModel = null;
            }

            if (DataContext is MainWindowViewModel viewModel) {
                viewModel.ExitRequested += ViewModel_ExitRequested;
                viewModel.ReloadInitialScreenRequested += ViewModel_ReloadInitialScreenRequested;
                viewModel.Colorants.CollectionChanged += ViewModel_ColorantsChanged;
                subscribedViewModel = viewModel;
            }
            UpdateColorantItems();
        }

        /// <inheritdoc/>
        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);
            LocalizedStringManager.Instance.LanguageChanged += ShowTextsInNewLanguage;
        }

        /// <inheritdoc/>
        protected override void OnClosed(EventArgs e)
        {
            LocalizedStringManager.Instance.LanguageChanged -= ShowTextsInNewLanguage;
            base.OnClosed(e);
        }

        // Start the bindings again that show the texts of the ViewModel by their keys, as they do not follow the language of the user
        // interface.
        private void ShowTextsInNewLanguage()
        {
            foreach (Control part in new Control[] { recipeTools, statusBar, recipePanelPlace, pageViewPlace }) {
                part.DataContext = null;
                part.ClearValue(DataContextProperty);
            }
            editingTools.Classes.Remove("iconsOnly");
        }

        // Keep the view that shows, the map or the page, in its place on the display when its right edge moves next.
        private void KeepPlaceAtNextResize()
        {
            if (pageViewPlace.IsVisible)
                pageView.KeepPlaceAtNextResize();
            else
                mapViewer.KeepPlaceAtNextResize();
        }

        // Hide what came of the last run.
        private void HideNotice()
        {
            if (DataContext is MainWindowViewModel viewModel)
                viewModel.RecipePanel.Notice = null;
        }

        // Leave the texts of the editing tools out when they do not fit in the toolbar beside the tools of the recipe.
        private void FitToolbar()
        {
            if (!editingTools.Classes.Contains("iconsOnly"))
                widthOfToolsWithTexts = editingTools.Children.Where(tool => tool.IsVisible).Sum(tool => tool.DesiredSize.Width + editingTools.Spacing);
            editingTools.Classes.Set("iconsOnly", widthOfToolsWithTexts + recipeTools.DesiredSize.Width > toolbar.Bounds.Width);
        }

        // The colorants of the map display changed in the ViewModel: make their check boxes again.
        private void ViewModel_ColorantsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            UpdateColorantItems();
        }

        // Make a check box for each colorant of the ViewModel (MainWindowViewModel.Colorants) in the submenu Colorants of
        // the View menu, in place of those made before: NativeMenu has no items source. A check box tells whether the map
        // display shows the colorant, and is visible while the drawing has the colorant. The spot colorants have the names
        // that their maps give them, and the others translated names.
        private void UpdateColorantItems()
        {
            NativeMenu? colorantsMenu = FindMarkedMenu("colorants");
            if (colorantsMenu == null)
                return;

            colorantsMenu.Items.Clear();
            if (subscribedViewModel == null)
                return;

            foreach (ColorantVisibility colorant in subscribedViewModel.Colorants) {
                NativeMenuItem item = new NativeMenuItem() { ToggleType = MenuItemToggleType.CheckBox };
                if (colorant.IsSpotColorant)
                    SetNameAsHeader(item, colorant.Name);
                else
                    BindLocalizedHeader(item, ColorantNameKey(colorant.Name));
                item.Bind(NativeMenuItem.IsCheckedProperty, new Binding(nameof(ColorantVisibility.IsShown)) { Source = colorant, Mode = BindingMode.TwoWay });
                item.Bind(NativeMenuItem.IsVisibleProperty, new Binding(nameof(ColorantVisibility.IsInDrawing)) { Source = colorant });
                colorantsMenu.Items.Add(item);
            }
        }

        // The key of the translated name of a process colorant or a colorant of the display (Colorant.ProcessColorants,
        // Colorant.DisplayColorants), by its name.
        // name: the name of the colorant.
        private static string ColorantNameKey(string name)
        {
            return "MainFrame_" + name.ToLowerInvariant() + "ColorantMenu_Text";
        }

        // Give an item a text that follows the language of the user interface.
        // item: the item.
        // key: the key of the text.
        private static void BindLocalizedHeader(NativeMenuItem item, string key)
        {
            item.Bind(NativeMenuItem.HeaderProperty, new Binding(nameof(LocalizedString.Value)) { Source = LocalizedStringManager.Instance.GetLocalizedString(key) });
        }

        // Give an item a name that is not a text of the user interface, as it is: an underscore in a header marks an access key, and
        // two of them are an underscore.
        // item: the item.
        // name: the name.
        private static void SetNameAsHeader(NativeMenuItem item, string name)
        {
            item.Header = name.Replace("_", "__");
        }

        // Let a text field that has the focus have the keys that edit a text, for example Delete and the one that selects all. A KeyBinding
        // of the window, and an item of the menu bar of macOS, would take them before the field.
        // isInTextField: whether a text field has the focus.
        private void GiveKeysToTextField(bool isInTextField)
        {
            if (isInTextField == (waitingKeyBindings.Count > 0))
                return;

            if (isInTextField) {
                waitingKeyBindings.AddRange(KeyBindings.Where(binding => IsTextEditingGesture(binding.Gesture)));
                KeyBindings.RemoveAll(waitingKeyBindings.Contains);
                foreach (NativeMenuItem item in EnumerateItems(NativeMenu.GetMenu(this)).Where(item => IsTextEditingGesture(item.Gesture))) {
                    waitingGestures.Add(item, item.Gesture!);
                    item.Gesture = null;
                }
            }
            else {
                KeyBindings.AddRange(waitingKeyBindings);
                waitingKeyBindings.Clear();
                foreach ((NativeMenuItem item, KeyGesture gesture) in waitingGestures)
                    item.Gesture = gesture;
                waitingGestures.Clear();
            }
        }

        // Does a gesture edit the text in a text field?
        // gesture: the gesture, or null.
        private bool IsTextEditingGesture(KeyGesture? gesture)
        {
            if (gesture == null || this.GetPlatformSettings()?.HotkeyConfiguration is not PlatformHotkeyConfiguration hotkeys)
                return false;
            return gesture.Key is Key.Delete or Key.Back
                || new[] { hotkeys.Undo, hotkeys.Redo, hotkeys.SelectAll, hotkeys.Cut, hotkeys.Copy, hotkeys.Paste }.Any(gestures => gestures.Contains(gesture));
        }

        // The items of a menu and of its submenus.
        // menu: the menu, or null.
        private static IEnumerable<NativeMenuItem> EnumerateItems(NativeMenu? menu)
        {
            return (menu == null) ? Enumerable.Empty<NativeMenuItem>() : menu.Items.OfType<NativeMenuItem>().SelectMany(item => EnumerateItems(item.Menu).Prepend(item));
        }

        // Find the submenu of the item of the main menu that has a mark (MenuMarks), or null.
        // mark: the mark.
        private NativeMenu? FindMarkedMenu(string mark)
        {
            return EnumerateItems(NativeMenu.GetMenu(this)).FirstOrDefault(item => MenuMarks.GetMark(item) == mark)?.Menu;
        }

        // Raised by the ViewModel when the current file has been closed but a new event could not be
        // created or loaded, so there is no open file.
        private void ViewModel_ReloadInitialScreenRequested()
        {
            ShowInitialScreenInstead();
        }

        /// <summary>
        /// Replaces this main window with the welcome screen. Used both when the ViewModel closes
        /// the current file without opening another, and when a file named on the command line
        /// fails to load. Bypasses the save prompt in MainWindow_Closing, because in both cases
        /// there is nothing left to save.
        /// </summary>
        public void ShowInitialScreenInstead()
        {
            InitialScreenWindow initialScreen = new InitialScreenWindow {
                DataContext = new InitialScreenViewModel(),
            };

            // Make the welcome screen the application's main window. This keeps the app alive when this
            // window closes and makes the dialog service parent modal dialogs to the welcome screen.
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
                desktop.MainWindow = initialScreen;
            }

            initialScreen.Show();
            initialScreen.Activate();

            // The current file is already closed, so bypass the save prompt in the close handler and
            // close this main window.
            exitConfirmed = true;
            Close();
        }

        // Raised by the ViewModel once the current file has been closed successfully and
        // the application should exit. Allow the window to actually close now.
        private void ViewModel_ExitRequested()
        {
            exitConfirmed = true;
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
                desktop.Shutdown();
            }
            else {
                Close();
            }
        }

        // Intercept the window's close button. Until the user has confirmed the exit (via
        // the Exit command, which prompts to save), cancel the close and run that command.
        private void MainWindow_Closing(object? sender, WindowClosingEventArgs e)
        {
            if (exitConfirmed)
                return;   // exit already confirmed; let the window close.

            e.Cancel = true;
            if (DataContext is MainWindowViewModel viewModel && viewModel.ExitCommand.CanExecute(null)) {
                viewModel.ExitCommand.Execute(null);
            }
        }

        // Records the currently-held keyboard modifiers from any key event and updates whether the
        // hidden Debug and Translate submenus in the Help menu are shown. They are revealed only while
        // Ctrl+Shift or Ctrl+Alt is held down (matching the WinForms helpMenu_DropDownOpening behavior).
        // The main menu is a NativeMenu, whose items are not controls and so can neither be named nor
        // have their submenu-opening event handled; the visibility is therefore driven from the
        // ViewModel as the modifiers change, rather than being evaluated when the Help menu opens.
        private void TrackModifiers(object? sender, KeyEventArgs e)
        {
            bool show = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift)) == (KeyModifiers.Control | KeyModifiers.Shift) ||
                        (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt)) == (KeyModifiers.Control | KeyModifiers.Alt);
            if (DataContext is MainWindowViewModel viewModel) {
                viewModel.ShowHiddenHelpMenus = show;
            }
        }

        // Handles key presses as they tunnel down from the window, before the focused control sees them.
        // Unmodified arrow keys scroll the main map by the same step as clicking a scroll bar arrow, no
        // matter which control has focus (for example the course tab strip), except for controls where
        // the arrow keys are essential: text boxes (moving the caret), menus (moving between items) and the
        // recipe panel (moving between steps and values). While the page view shows in place of the map, they
        // scroll the page, and Page Up and Page Down go to the previous and to the next page.
        //   sender: the window.
        //   e: the key event arguments.
        private void MainWindow_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Handled || e.KeyModifiers != KeyModifiers.None)
                return;
            if (IsArrowKeyControl(e.Source))
                return;

            PageViewModel? page = (DataContext is MainWindowViewModel { IsPageShown: true } viewModel) ? viewModel.Page : null;
            Action<int, int> scroll = (page != null) ? pageView.ScrollBySmallIncrements : mapViewer.ScrollBySmallIncrements;
            switch (e.Key) {
            case Key.Left:
                scroll(-1, 0);
                break;
            case Key.Right:
                scroll(1, 0);
                break;
            case Key.Up:
                scroll(0, -1);
                break;
            case Key.Down:
                scroll(0, 1);
                break;
            case Key.PageUp when page?.PreviousPageCommand.CanExecute(null) == true:
                page.PreviousPageCommand.Execute(null);
                break;
            case Key.PageDown when page?.NextPageCommand.CanExecute(null) == true:
                page.NextPageCommand.Execute(null);
                break;
            default:
                return;
            }

            e.Handled = true;
        }

        // Handles the Escape key once it has bubbled up to the window without the focused control using
        // it, running the Escape command (which cancels the current mode or clears the selection). This
        // is not a Window KeyBinding, because Avalonia runs KeyBindings before the focused control sees
        // the key, which would stop the menu from closing on Escape.
        //   sender: the window.
        //   e: the key event arguments.
        private void MainWindow_EscapeKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Handled || e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None)
                return;
            if (IsInMenu(e.Source))
                return;   // Escape inside a menu belongs to the menu, even if it chose not to use it.

            if (DataContext is MainWindowViewModel viewModel && viewModel.EscapeKeyCommand.CanExecute(null)) {
                viewModel.EscapeKeyCommand.Execute(null);
                e.Handled = true;
            }
        }

        // Called when any menu in the window closes. Avalonia leaves the keyboard focus on the menu after
        // it closes; in particular, Escape on a top-level menu item closes the menu and then explicitly
        // focuses the Menu itself. While a menu has focus it takes the arrow keys (reopening itself) and
        // Escape, so the arrow keys would stop scrolling the map. The focus change is posted, so it runs
        // after the menu's own key handling (and its Focus call) has finished.
        //   sender: the window.
        //   e: the event arguments; the source is the menu that closed.
        private void Menu_Closed(object? sender, RoutedEventArgs e)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(MoveFocusOutOfClosedMenu);
        }

        // If the keyboard focus is on a menu that is no longer open, moves it to the main map viewer or to the
        // page view that shows in its place, so that the arrow keys and Escape act on the map or the page again.
        // Does nothing while this window is not active (for example, a menu command has opened a dialog): the
        // focus is checked again when this window is activated.
        private void MoveFocusOutOfClosedMenu()
        {
            if (!IsActive)
                return;
            if (FocusManager?.GetFocusedElement() is not Visual focused)
                return;

            MenuBase? menu = focused as MenuBase ?? focused.FindAncestorOfType<MenuBase>();
            if (menu != null && !menu.IsOpen) {
                (mapViewer.IsVisible ? (Control)mapViewer : pageView).Focus();
            }
        }

        // Returns whether the given key event source is, or is inside, a control that needs the arrow
        // keys for itself and so should keep them rather than have them scroll the map. The items of an open
        // combo box live in a separate popup, whose visual tree does not reach the recipe panel.
        //   source: the source of the key event (the focused element).
        private static bool IsArrowKeyControl(object? source)
        {
            if (source is not Visual visual)
                return false;

            foreach (Visual v in visual.GetSelfAndVisualAncestors()) {
                if (v is TextBox || v is ComboBoxItem || v is RecipePanel || IsMenuControl(v))
                    return true;
            }

            return false;
        }

        // Returns whether the given visual is part of a menu. A MenuBase covers the menu bar itself.
        // The items of an open drop-down live in a separate popup whose visual tree ends at the popup
        // root and never reaches the Menu, so MenuItem must be tested too. (NativeMenuBar's items are
        // the private NativeMenuItemPresenter class, which derives from MenuItem.)
        //   v: the visual to test.
        private static bool IsMenuControl(Visual v)
        {
            return v is MenuBase || v is MenuItem;
        }

        // Returns whether the given key event source is, or is inside, a menu.
        //   source: the source of the key event (the focused element).
        private static bool IsInMenu(object? source)
        {
            return source is Visual visual && visual.GetSelfAndVisualAncestors().Any(IsMenuControl);
        }

        public MousePointerShape MapMousePointerShape {
            get => _mapMousePointerShape;
            set {
                _mapMousePointerShape = value;
                mapViewer.Cursor = Cursors.CursorFromMousePointerShape(value);
            }
        }

        public MousePointerShape TopologyMousePointerShape {
            get => _topologyMousePointerShape;
            set {
                _topologyMousePointerShape = value;
                mapViewerTopology.Cursor = Cursors.CursorFromMousePointerShape(value);
            }
        }

        // Mouse activity in the main map viewer.
        private async void MapViewer_MouseActivity(object? sender, MapViewer.FancyMouseEventArgs e)
        {
            MainWindowViewModel? vm = this.DataContext as MainWindowViewModel;
            if (vm == null)
                return;

            // Only left and right buttons have meaning (except for move)
            if (e.Button != MouseButton.Left && e.Button != MouseButton.Right && e.FancyAction != MapViewer.FancyMouseAction.Move)
                return;

            bool isRightButton = (e.Button == MouseButton.Right);
            PointF location = Conv.ToPointF(e.WorldLocation);
            PointF locationStart = Conv.ToPointF(e.WorldDragStart);
            float pixelSize = mapViewer.PixelSize;
            DragAction dragAction = DragAction.None;
            
            switch (e.FancyAction) {
            case MapViewer.FancyMouseAction.Move:
                vm.MapViewerMouseMove(location, pixelSize);
                break;

            case MapViewer.FancyMouseAction.Down:
                if (isRightButton)
                    dragAction = vm.MapViewerRightButtonDown(location, pixelSize);
                else
                    dragAction = vm.MapViewerLeftButtonDown(location, pixelSize);
                break;

            case MapViewer.FancyMouseAction.Drag:
                if (isRightButton)
                    vm.MapViewerRightButtonDrag(location, locationStart, pixelSize);
                else
                    vm.MapViewerLeftButtonDrag(location, locationStart, pixelSize);
                break;

            case MapViewer.FancyMouseAction.Up:
                if (isRightButton) 
                    vm.MapViewerRightButtonUp(location, pixelSize);
                else
                    vm.MapViewerLeftButtonUp(location, pixelSize);
                break;

            case MapViewer.FancyMouseAction.DragEnd:
                if (isRightButton)
                    await vm.MapViewerRightButtonEndDrag(location, locationStart, pixelSize);
                else
                    await vm.MapViewerLeftButtonEndDrag(location, locationStart, pixelSize);
                break;

            case MapViewer.FancyMouseAction.Click:
                if (isRightButton)
                    await vm.MapViewerRightButtonClick(location, pixelSize);
                else
                    await vm.MapViewerLeftButtonClick(location, pixelSize);
                break;

            case MapViewer.FancyMouseAction.DragCancel:
                if (isRightButton)
                    vm.MapViewerRightButtonCancelDrag();
                else
                    vm.MapViewerLeftButtonCancelDrag();
                break;

            case MapViewer.FancyMouseAction.Hover:
                break;

            default:
                break;
            }

            switch (dragAction) {
            case DragAction.None:
                e.MouseDownResult = MapViewer.MouseDownResult.None; break;
            case DragAction.SuppressClick:
                e.MouseDownResult = MapViewer.MouseDownResult.SuppressClick; break;
            case DragAction.MapPan:
                e.MouseDownResult = MapViewer.MouseDownResult.ImmediatePan;  break;
            case DragAction.ImmediateDrag:
                e.MouseDownResult = MapViewer.MouseDownResult.ImmediateDrag; break;
            case DragAction.DelayedDrag:
                e.MouseDownResult = MapViewer.MouseDownResult.DelayedDrag; break;
            case DragAction.DelayedMapPan:
                e.MouseDownResult = MapViewer.MouseDownResult.DelayedPan; break;
            default:
                break;
            }
        }

        // Mouse activity in the topology viewer.
        private async void TopologyViewer_MouseActivity(object? sender, MapViewer.FancyMouseEventArgs e)
        {
            MainWindowViewModel? vm = this.DataContext as MainWindowViewModel;
            if (vm == null)
                return;

            // Only left and right buttons have meaning (except for move)
            if (e.Button != MouseButton.Left && e.Button != MouseButton.Right && e.FancyAction != MapViewer.FancyMouseAction.Move)
                return;

            bool isRightButton = (e.Button == MouseButton.Right);
            PointF location = Conv.ToPointF(e.WorldLocation);
            PointF locationStart = Conv.ToPointF(e.WorldDragStart);
            float pixelSize = mapViewerTopology.PixelSize;
            DragAction dragAction = DragAction.None;

            switch (e.FancyAction) {
            case MapViewer.FancyMouseAction.Move:
                vm.TopologyViewerMouseMove(location, pixelSize);
                break;

            case MapViewer.FancyMouseAction.Down:
                if (isRightButton)
                    dragAction = vm.TopologyViewerRightButtonDown(location, pixelSize);
                else
                    dragAction = vm.TopologyViewerLeftButtonDown(location, pixelSize);
                break;

            case MapViewer.FancyMouseAction.Drag:
                if (isRightButton)
                    vm.TopologyViewerRightButtonDrag(location, locationStart, pixelSize);
                else
                    vm.TopologyViewerLeftButtonDrag(location, locationStart, pixelSize);
                break;

            case MapViewer.FancyMouseAction.Up:
                if (isRightButton)
                    vm.TopologyViewerRightButtonUp(location, pixelSize);
                else
                    vm.TopologyViewerLeftButtonUp(location, pixelSize);
                break;

            case MapViewer.FancyMouseAction.DragEnd:
                if (isRightButton)
                    await vm.TopologyViewerRightButtonEndDrag(location, locationStart, pixelSize);
                else
                    await vm.TopologyViewerLeftButtonEndDrag(location, locationStart, pixelSize);
                break;

            case MapViewer.FancyMouseAction.Click:
                if (isRightButton)
                    await vm.TopologyViewerRightButtonClick(location, pixelSize);
                else
                    await vm.TopologyViewerLeftButtonClick(location, pixelSize);
                break;

            case MapViewer.FancyMouseAction.DragCancel:
                if (isRightButton)
                    vm.TopologyViewerRightButtonCancelDrag();
                else
                    vm.TopologyViewerLeftButtonCancelDrag();
                break;

            case MapViewer.FancyMouseAction.Hover:
                break;

            default:
                break;
            }

            switch (dragAction) {
            case DragAction.None:
                e.MouseDownResult = MapViewer.MouseDownResult.None; break;
            case DragAction.SuppressClick:
                e.MouseDownResult = MapViewer.MouseDownResult.SuppressClick; break;
            case DragAction.MapPan:
                e.MouseDownResult = MapViewer.MouseDownResult.ImmediatePan; break;
            case DragAction.ImmediateDrag:
                e.MouseDownResult = MapViewer.MouseDownResult.ImmediateDrag; break;
            case DragAction.DelayedDrag:
                e.MouseDownResult = MapViewer.MouseDownResult.DelayedDrag; break;
            case DragAction.DelayedMapPan:
                e.MouseDownResult = MapViewer.MouseDownResult.DelayedPan; break;
            default:
                break;
            }
        }

        // Called when this window becomes the active window. Lets the ViewModel react to the user
        // returning to the application (for example, to notice that the map file changed on disk).
        private void MainWindow_Activated(object? sender, EventArgs e)
        {
            if (this.IsVisible) {
                if (this.DataContext is MainWindowViewModel viewModel) {
                    viewModel.WindowActivated();
                }

                // A menu that closed while another window was active (a menu command that opened a dialog)
                // may have left the focus on itself. Posted so it runs after Avalonia restores this window's
                // focused element.
                Avalonia.Threading.Dispatcher.UIThread.Post(MoveFocusOutOfClosedMenu);
            }
        }

        // This is called when the application becomes idle after processing input. We can use this to update
        // the UI in response to changes that may have occurred.
        private void ApplicationIdle(object? sender, System.EventArgs e)
        {
            if (this.IsVisible) {
                // The application is idle. If the application state has changed, update the
                // user interface to match.
                if (this.DataContext is MainWindowViewModel viewModel) {
                    viewModel.UpdateStateOnIdle();
                }
            }
        }
    }
}
