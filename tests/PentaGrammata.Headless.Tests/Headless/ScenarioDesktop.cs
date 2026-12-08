using System.Net;
using System.Reflection;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PentaGrammata.Composition;
using PentaGrammata.Configuration;
using PentaGrammata.Interfaces;
using PentaGrammata.Presentation;
using PentaGrammata.ViewModels;
using PentaGrammata.Views;
using PentaGrammata.Stores;
using Promptuarium.Serializer;

namespace PentaGrammata.Tests.Headless;

// All domain, presentation and persistence services come from production composition.
// Only machine boundaries (audio device, HTTP server, native file selection and profile path)
// are controlled by the scenario driver.
internal sealed class ScenarioDesktop : IAsyncDisposable
{
    public static IStorageProvider? Storage { get; private set; }
    public ServiceProvider Services { get; }
    public MainWindow Main { get; }
    public MainWindowViewModel ViewModel => (MainWindowViewModel)Main.DataContext!;
    public IConfigurationService Configuration => Services.GetRequiredService<IConfigurationService>();
    public DeviceAudio Audio { get; } = new();
    public ScenarioHttp Http { get; } = new();
    public Queue<string?> SaveChoices { get; } = new();
    public Queue<string?> OpenChoices { get; } = new();
    public string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "pentagrammata-scenario-" + Guid.NewGuid().ToString("N"));

    public ScenarioDesktop(Action<AppConfiguration>? configure = null)
    {
        Directory.CreateDirectory(DirectoryPath);
        var config = new AppConfiguration
        {
            AppMajorVersion = ConfigurationFormat.CurrentMajorVersion,
            Practice = new Practice { Topic = PracticeTopic.CustomText, CustomText = "TEST", DefaultDurationMins = 1, DefaultCharacterSet = "Scenario", CharacterWpm = 20, AverageWpm = 15, ErrorThreshold = 5 },
            UiPreferences = new UiPreferences { Practice = new PracticePreferences { RevealSentTextAfterPractice = false } },
            CharacterSets = new CharacterSets { ["Scenario"] = "A" },
            Audio = new Audio { SampleRate = 8000, Frequency = 650, VolumeDb = -12, BeepRampMs = 4 },
        };
        configure?.Invoke(config);
        var paths = new ProfilePaths(DirectoryPath);
        File.WriteAllBytes(paths.PreferredUserConfigPath, PromptuariumSerializer.Serialize(config, ConfigurationFormat.Options));
        Storage = Substitute.For<IStorageProvider>();
        Storage.CanOpen.Returns(true);
        Storage.CanSave.Returns(true);
        Storage.SaveFilePickerAsync(Arg.Any<FilePickerSaveOptions>()).Returns(_ =>
            Task.FromResult(SaveChoices.Count == 0 ? null : FileChoice(SaveChoices.Dequeue())));
        Storage.OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>()).Returns(_ =>
        {
            var choice = OpenChoices.Count == 0 ? null : FileChoice(OpenChoices.Dequeue());
            return Task.FromResult<IReadOnlyList<IStorageFile>>(choice is null ? [] : [choice]);
        });
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure();
        services.AddStores();
        services.AddServices();
        services.AddViewModels();
        services.AddSingleton<IAppPaths>(paths);
        services.AddSingleton<IAudioPlayer>(Audio);
        services.AddSingleton(new HttpClient(Http));
        Services = services.BuildServiceProvider();
        Main = new MainWindow { DataContext = Services.GetRequiredService<MainWindowViewModel>() };
        Services.GetRequiredService<IWindowContext>().MainWindow = Main;
        Services.GetRequiredService<IWindowSizeService>().Track(Main);
        Main.Show();
        Main.UpdateLayout();
    }

    private static IStorageFile? FileChoice(string? path)
    {
        if (path is null) return null;
        var file = Substitute.For<IStorageFile>();
        file.Name.Returns(Path.GetFileName(path));
        file.Path.Returns(new Uri(path));
        file.OpenWriteAsync().Returns(_ => Task.FromResult<Stream>(File.Create(path)));
        file.OpenReadAsync().Returns(_ => Task.FromResult<Stream>(File.OpenRead(path)));
        return file;
    }

    public static IEnumerable<T> Controls<T>(Window window) where T : class =>
        window.GetLogicalDescendants().OfType<T>().Concat(window.GetVisualDescendants().OfType<T>()).Distinct();

    /// <summary>
    /// The one control of the type on screen: only the visual tree, so the content of the
    /// unselected tabs (logical children that are not shown) does not count.
    /// </summary>
    public static T Shown<T>(Window window) where T : class =>
        window.GetVisualDescendants().OfType<T>().Single();

    public static Button Button(Window window, string caption) => Controls<Button>(window).Single(b => Equals(b.Content, caption));

    public static T Tip<T>(Window window, string prefix) where T : Control =>
        Controls<T>(window).Single(c => ToolTip.GetTip(c)?.ToString()?.StartsWith(prefix, StringComparison.Ordinal) == true);

    public static void Click(TopLevel window, Control control)
    {
        window.UpdateLayout();
        Assert.IsTrue(control.IsEffectivelyEnabled, $"Cannot operate disabled control {control}.");
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window);
        Assert.IsNotNull(point, "Control must be attached to the visible window.");
        // A user moves the pointer to the control first, which closes a tooltip left open
        // elsewhere (e.g. where the pointer rested after a dialog closed). Headless input has
        // no motion between clicks, so do both here, or an overlapping tooltip takes the click.
        window.MouseMove(point.Value);
        foreach (var other in window.GetVisualDescendants().OfType<Control>().Where(c => !ReferenceEquals(c, control) && ToolTip.GetIsOpen(c)))
        {
            ToolTip.SetIsOpen(other, false);
        }

        window.UpdateLayout();
        window.MouseDown(point.Value, MouseButton.Left);
        window.MouseUp(point.Value, MouseButton.Left);
    }

    public static void Click(Window window, string caption) => Click(window, Button(window, caption));

    public void Menu(string caption)
    {
        var item = Controls<MenuItem>(Main).Single(m => Equals(m.Header, caption));
        Assert.IsTrue(item.IsEnabled, $"Menu item {caption} is disabled.");
        Assert.IsNotNull(item.Command);
        Assert.IsTrue(item.Command.CanExecute(item.CommandParameter));
        var parent = item.GetLogicalAncestors().OfType<MenuItem>().First();
        Click(Main, parent);
        var popup = TopLevel.GetTopLevel(item);
        Assert.IsNotNull(popup, $"The submenu containing {caption} must open.");
        Click(popup, item);
    }

    public static void Text(Window window, TextBox box, string text)
    {
        box.Focus();
        box.SelectAll();
        window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
        window.KeyRelease(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
        window.KeyTextInput(text);
    }

    // The settings dialog nests a TabControl (the topic lists) inside its Topics tab:
    // Tab selects among the outer tabs, SubTab among the nested ones.
    public static void Tab(Window window, int index)
    {
        Controls<TabControl>(window).Single(t => t.FindLogicalAncestorOfType<TabControl>() is null).SelectedIndex = index;
        window.UpdateLayout();
    }

    public static void SubTab(Window window, int index)
    {
        Controls<TabControl>(window).Single(t => t.FindLogicalAncestorOfType<TabControl>() is not null).SelectedIndex = index;
        window.UpdateLayout();
    }

    // Settings tabs: Practice, Topics, Character sets, Audio, Noise.
    public const int TopicsTab = 1, CharacterSetsTab = 2, AudioTab = 3, NoiseTab = 4;
    // Topic sub-tabs: Callsigns (EMEA), Callsigns (global), Cities, Names, Abbreviations, Custom text.
    public const int EmeaCallsignsSubTab = 0, GlobalCallsignsSubTab = 1, CitiesSubTab = 2, NamesSubTab = 3, AbbreviationsSubTab = 4, CustomTextSubTab = 5;

    /// <summary>
    /// The repetition editors ("Repeat N to M times") of the selected Topics sub-tab. A tab
    /// visited before keeps its content in the tree, so only the selected tab's editors count.
    /// </summary>
    public static (NumericUpDown Minimum, NumericUpDown Maximum) RepeatRange(Window settings)
    {
        settings.UpdateLayout();
        var selected = (TabItem)Controls<TabControl>(settings).Single(t => t.FindLogicalAncestorOfType<TabControl>() is not null).SelectedItem!;
        NumericUpDown Editor(string prefix) => Controls<NumericUpDown>(settings).Single(c =>
            ToolTip.GetTip(c)?.ToString()?.StartsWith(prefix, StringComparison.Ordinal) == true
            && ReferenceEquals(c.FindLogicalAncestorOfType<TabItem>(), selected));
        return (Editor("The fewest times"), Editor("The most times"));
    }

    /// <summary>Opens Topics / Custom text in the settings dialog and returns the custom text box.</summary>
    public static TextBox CustomText(Window settings)
    {
        Tab(settings, TopicsTab);
        SubTab(settings, CustomTextSubTab);
        return Tip<TextBox>(settings, "The text the Custom text topic");
    }

    public ComboBox TopicBox => Main.FindControl<ComboBox>("TopicComboBox")!;
    public ComboBox CharacterSetBox => Main.FindControl<ComboBox>("CharacterSetComboBox")!;

    private IEnumerable<Window> Windows(Window owner) => owner.OwnedWindows.SelectMany(w => new[] { w }.Concat(Windows(w)));

    public async Task<T> Dialog<T>() where T : Window
    {
        T? dialog = null;
        await Until(() => (dialog = Windows(Main).OfType<T>().LastOrDefault(w => w.IsVisible)) is not null, $"open {typeof(T).Name}");
        dialog!.UpdateLayout();
        return dialog;
    }

    public static async Task Until(Func<bool> condition, string activity, int timeoutSeconds = 15)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        while (!condition())
        {
            try { await Task.Delay(10, timeout.Token); }
            catch (OperationCanceledException) { Assert.Fail($"Timed out waiting to {activity}."); }
        }
    }

    public async Task Practice(string? received, bool stop = false, bool failAudio = false)
    {
        Audio.Begin(failAudio);
        using var trace = new ClickTrace(Main);
        Click(Main, "Practice");
        await Until(() => Audio.Started || !ViewModel.Practice.IsPracticeOperationActive, "start audio playback");
        Assert.IsTrue(Audio.Started, $"The real Morse renderer must reach the audio device. {trace.Report()}");
        if (received is not null) Text(Main, Main.FindControl<TextBox>("ReceivedTextBox")!,
            // "@sent" types the sent text as a person would: with ordinary spaces only.
            received == "@sent" ? PentaGrammata.Services.PracticeItems.ToPlain(Services.GetRequiredService<IPracticeController>().LastGeneratedText) : received);
        if (stop) Click(Main, "Stop"); else Audio.Complete();
        await Until(() => !ViewModel.Practice.IsPracticeOperationActive, "finish practice");
    }

    public async Task<PracticeResultWindow> Result()
    {
        Click(Main, "Check result");
        return await Dialog<PracticeResultWindow>();
    }

    /// <summary>
    /// Saves the result as the user does, with the main window's "Save result" button. A
    /// result window left open is closed first (it is modal).
    /// </summary>
    public async Task SaveResult(PracticeResultWindow? result = null, bool suppress = true)
    {
        if (result is not null) await CloseResult(result);
        Assert.IsTrue(Button(Main, "Save result").IsEffectivelyEnabled, "A finished session with a copy must be savable.");
        Click(Main, "Save result");
        if (!Configuration.IsDialogSuppressed("ResultsSaved"))
        {
            var info = await Dialog<InfoDialog>();
            Assert.AreEqual("Results saved", info.Title);
            Click(info, suppress ? "Do not show again" : "OK");
        }
        await Until(() => !ViewModel.Practice.SaveResultCommand.IsRunning, "save results");
        Assert.IsFalse(Button(Main, "Save result").IsEffectivelyEnabled);
    }

    /// <summary>Closes the result window with its Close button (a no-op once it is closed).</summary>
    public async Task CloseResult(PracticeResultWindow result)
    {
        if (result.IsVisible) Click(result, "Close");
        await Until(() => !ViewModel.Practice.CheckResultCommand.IsRunning, "close result dialog");
    }

    public async ValueTask DisposeAsync()
    {
        Audio.Complete();
        var windows = Windows(Main).ToArray();
        var pendingCommands = windows
            .Append(Main)
            .Select(w => w.DataContext)
            .OfType<object>()
            .Concat(windows.Append(Main).Select(w => w.DataContext).OfType<MainWindowViewModel>().Select(vm => vm.Practice))
            .SelectMany(AsyncCommands)
            .Distinct()
            .ToArray();
        foreach (var dialog in windows.Reverse()) dialog.Close();
        Main.Close();
        await Until(() => pendingCommands.All(command => !command.IsRunning), "finish pending window commands during cleanup");
        await Configuration.FlushAsync();
        await Services.DisposeAsync();
        SqliteConnection.ClearAllPools();
        await DeleteProfileAsync();
        Storage = null;
    }

    private static IEnumerable<IAsyncRelayCommand> AsyncCommands(object viewModel) =>
        viewModel.GetType()
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => typeof(IAsyncRelayCommand).IsAssignableFrom(property.PropertyType))
            .Select(property => property.GetValue(viewModel))
            .OfType<IAsyncRelayCommand>();

    private async Task DeleteProfileAsync()
    {
        const int attempts = 20;
        for (var attempt = 0; ; attempt++)
        {
            if (!Directory.Exists(DirectoryPath)) return;
            try
            {
                Directory.Delete(DirectoryPath, recursive: true);
                return;
            }
            catch (IOException) when (OperatingSystem.IsWindows() && attempt < attempts - 1)
            {
                // Windows reports sharing violations while a just-closed SQLite handle is
                // being released. All test commands have completed and pools were cleared;
                // retry briefly to cover that close window, then fail with the original path.
                SqliteConnection.ClearAllPools();
                await Task.Delay(100);
            }
            catch (UnauthorizedAccessException) when (OperatingSystem.IsWindows() && attempt < attempts - 1)
            {
                SqliteConnection.ClearAllPools();
                await Task.Delay(100);
            }
        }
    }

    private sealed class ProfilePaths(string directory) : IAppPaths
    {
        public string AppDataDirectory => directory;
        public string PreferredUserConfigPath => Path.Combine(directory, "settings.prmt");
        public IReadOnlyList<string> UserConfigPaths => [PreferredUserConfigPath];
    }
}

/// <summary>
/// Explains a click that never reached its button: on rare runs the first click on Practice is
/// swallowed by the popup overlay layer. Passive on purpose, because walking the visual tree
/// before the click changes the timing and hides the failure.
/// </summary>
internal sealed class ClickTrace : IDisposable
{
    private const int MaximumPopupEvents = 12;
    private static readonly Queue<string> PopupEvents = new();
    private static bool _hooked;
    private readonly TopLevel _window;
    private readonly List<string> _pressed = [];
    private readonly List<string> _released = [];

    public ClickTrace(TopLevel window)
    {
        _window = window;
        Hook();
        _window.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        _window.AddHandler(InputElement.PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    public string Report() =>
        $"Pressed: [{string.Join(", ", _pressed)}]. Released: [{string.Join(", ", _released)}]. " +
        $"Recent popups: [{string.Join("; ", PopupEvents)}].";

    public void Dispose()
    {
        _window.RemoveHandler(InputElement.PointerPressedEvent, OnPressed);
        _window.RemoveHandler(InputElement.PointerReleasedEvent, OnReleased);
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e) => _pressed.Add(e.Source?.GetType().Name ?? "none");

    private void OnReleased(object? sender, PointerReleasedEventArgs e) => _released.Add(e.Source?.GetType().Name ?? "none");

    private static void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        Popup.IsOpenProperty.Changed.AddClassHandler<Popup>((popup, e) => Record(
            $"popup open={e.NewValue} parent={popup.Parent?.GetType().Name} owner={popup.TemplatedParent?.GetType().Name} target={popup.PlacementTarget?.GetType().Name}"));
        ToolTip.IsOpenProperty.Changed.AddClassHandler<Control>((control, e) => Record(
            $"tooltip open={e.NewValue} on={control.GetType().Name} tip={ToolTip.GetTip(control)}"));
    }

    private static void Record(string popupEvent)
    {
        PopupEvents.Enqueue($"{DateTime.Now:HH:mm:ss.fff} {popupEvent}");
        if (PopupEvents.Count > MaximumPopupEvents) PopupEvents.Dequeue();
    }
}

internal sealed class DeviceAudio : IAudioPlayer
{
    private TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _fail;
    public bool Started { get; private set; }
    public int SampleRate { get; private set; }
    public short[] Samples { get; private set; } = [];
    public void Begin(bool fail) { Started = false; _fail = fail; _completion = new(TaskCreationOptions.RunContinuationsAsynchronously); }
    public void Complete() => _completion.TrySetResult();
    public async Task PlayAudioAsync(short[] audioData, int sampleRate, CancellationToken cancellationToken)
    {
        Samples = audioData;
        SampleRate = sampleRate;
        Started = true;
        await _completion.Task.WaitAsync(cancellationToken);
        if (_fail) throw new IOException("Scenario audio device disconnected");
    }
}

internal sealed class ScenarioHttp : HttpMessageHandler
{
    public string Version { get; set; } = "99.0.0.0";
    public bool Fail { get; set; }
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Fail) throw new HttpRequestException("Scenario server unavailable");
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { tag_name = Version, html_url = "https://example.test/release" })),
        });
    }
}

public sealed class HeadlessTestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
    {
        var factory = Substitute.For<IStorageProviderFactory>();
        factory.CreateProvider(Arg.Any<TopLevel>()).Returns(_ => ScenarioDesktop.Storage!);
        return AppBuilder.Configure<ScenarioApplication>()
            .UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont().With(factory);
    }
}

public sealed class ScenarioApplication : Application
{
    public override void Initialize()
    {
        var app = new App();
        app.Initialize();
        var resources = app.Resources;
        app.Resources = new ResourceDictionary();
        Resources = resources;
        var styles = app.Styles.ToArray();
        app.Styles.Clear();
        foreach (var style in styles) Styles.Add(style);
        RequestedThemeVariant = app.RequestedThemeVariant;
    }
}
