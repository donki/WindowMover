using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using SocWindowMover.App;
using SocWindowMover.App.Services;
using SocWindowMover.Localization;
using SocWindowMover.Settings;
using SocWindowMover.Windows;

namespace SocWindowMover.Tests;

/// <summary>
/// El hilo de interfaz de las pruebas (como en sOC Scanner): un hilo STA con la <see cref="App"/> de
/// la aplicación (sus estilos y colores) en modo aislado y con el escritorio simulado. Las ventanas se
/// crean y se manejan aquí con <see cref="Run"/>, fuera de la pantalla y sin activarse; las modales las
/// contesta la prueba (<see cref="Answer"/>) y abrir direcciones va contra un doble.
/// </summary>
public static class Ui
{
    private static readonly Lazy<Dispatcher> _dispatcher = new(Start, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Queue<Func<Window, bool>> _answers = new();

    public const double Offscreen = -32000;

    public static Dispatcher Dispatcher => _dispatcher.Value;

    public static App.App Application { get; private set; } = null!;

    /// <summary>Carpeta del modo aislado de toda la tanda.</summary>
    public static string SandboxFolder { get; } = Path.Combine(Path.GetTempPath(), "sOCWindowMover-tests-ui", Guid.NewGuid().ToString("N"));

    private static Dispatcher Start()
    {
        Dispatcher? dispatcher = null;
        Exception? error = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            try
            {
                Environment.SetEnvironmentVariable(Sandbox.Variable, SandboxFolder);
                Environment.SetEnvironmentVariable(Sandbox.RealVariable, null);
                typeof(System.Windows.Application).GetField("_resourceAssembly", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
                    .SetValue(null, typeof(App.App).Assembly);
                App.App.SkipStartup = true;
                App.App.BeforeShow = Hide;
                var app = new App.App();
                app.InitializeComponent();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                Application = app;
                dispatcher = Dispatcher.CurrentDispatcher;
                dispatcher.UnhandledException += (_, e) => { LastError = e.Exception; e.Handled = true; };
                InstallHooks();
                File.WriteAllText(Path.Combine(Directory.CreateDirectory(SandboxFolder).FullName, "settings.json"),
                    $$"""{ "Language": "es", "GuideShown": true, "LastSeenVersion": "{{WhatsNew.CurrentVersion()}}" }""");
                // El arranque de verdad (modo aislado: escritorio simulado, sin bandeja ni atajos).
                app.Start([]);
            }
            catch (Exception ex)
            {
                error = ex;
            }
            ready.Set();
            if (error is null)
                Dispatcher.Run();
        })
        { IsBackground = true, Name = "Ui de las pruebas" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        if (error is not null)
            throw new InvalidOperationException("No se pudo arrancar el hilo de interfaz de las pruebas", error);
        return dispatcher!;
    }

    private static void InstallHooks()
    {
        Dialogs.ShowModal = w =>
        {
            Hide(w);
            Modals.Add(w);
            w.Dispatcher.BeginInvoke(() => Respond(w), DispatcherPriority.ApplicationIdle);
            return w.ShowDialog();
        };
        Dialogs.Start = psi =>
        {
            if (StartFails)
                throw new System.ComponentModel.Win32Exception(2);
            Started.Add(psi);
        };
    }

    /// <summary>Todo como al principio: ajustes nuevos en español, escritorio simulado nuevo, sin ventanas abiertas.</summary>
    public static SimulatedWindowSystem Reset(MoverSettings? settings = null)
    {
        _ = Dispatcher;
        var sim = Run(() =>
        {
            foreach (Window w in System.Windows.Application.Current.Windows.Cast<Window>().ToList())
                w.Close();
            MoverSettings.FilePath = Path.Combine(SandboxFolder, "settings.json");
            AppLog.Folder = SandboxFolder;
            App.App.Settings = settings ?? new MoverSettings { Language = "es", GuideShown = true, LastSeenVersion = WhatsNew.CurrentVersion() };
            Loc.Use(App.App.Settings.Language ?? "es");
            var s = SimulatedWindowSystem.CreateDefault(Loc.Get);
            App.App.Mover = new WindowMoverService(s, () => App.App.Settings.Proportional);
            App.App.MainView = null;
            return s;
        });
        _answers.Clear();
        Modals.Clear();
        Started.Clear();
        StartFails = false;
        LastError = null;
        return sim;
    }

    public static Exception? LastError { get; set; }
    public static List<Window> Modals { get; } = [];
    public static List<ProcessStartInfo> Started { get; } = [];
    public static bool StartFails { get; set; }

    public static void Hide(Window w)
    {
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Left = Offscreen;
        w.Top = Offscreen;
        w.ShowInTaskbar = false;
        w.ShowActivated = false;
    }

    /// <summary>Encola la respuesta a la próxima modal: devuelve true si ya la ha cerrado (si no, se cierra).</summary>
    public static void Answer(Func<Window, bool> answer) => _answers.Enqueue(answer);

    public static void Answer<T>(Action<T> answer) where T : Window =>
        Answer(w =>
        {
            Assert.IsType<T>(w);
            answer((T)w);
            return !w.IsVisible;
        });

    public static void AnswerOk() => Answer(w => { Click(Find<ButtonBase>(w, "OkButton")); return true; });

    public static int PendingAnswers => _answers.Count;

    private static void Respond(Window w)
    {
        if (!w.IsVisible)
            return;
        var closed = false;
        if (_answers.Count > 0)
        {
            try { closed = _answers.Dequeue()(w); }
            catch (Exception ex) { LastError = ex; }
        }
        if (!closed && w.IsVisible)
            w.Close();
    }

    public static void Run(Action action) => Dispatcher.Invoke(action);

    public static T Run<T>(Func<T> func) => Dispatcher.Invoke(func);

    /// <summary>Deja que el hilo de interfaz termine lo que tenga pendiente.</summary>
    public static void Settle() => Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    public static T Show<T>(T w) where T : Window
    {
        Hide(w);
        w.Show();
        return w;
    }

    private static readonly System.Reflection.MethodInfo OnClick =
        typeof(ButtonBase).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

    /// <summary>Pulsa como el ratón (OnClick: en un botón IsCancel también cierra el diálogo). Uno desactivado no se pulsa.</summary>
    public static void Click(ButtonBase button)
    {
        if (!button.IsEnabled)
            throw new InvalidOperationException($"{AutomationProperties.GetAutomationId(button)} está desactivado");
        OnClick.Invoke(button, null);
    }

    /// <summary>Un elemento por su AutomationId o su x:Name, en el árbol lógico.</summary>
    public static T Find<T>(DependencyObject root, string id) where T : DependencyObject =>
        TryFind<T>(root, id) ?? throw new InvalidOperationException($"No está {id}");

    public static T? TryFind<T>(DependencyObject root, string id) where T : DependencyObject
    {
        if (root is T match && (AutomationProperties.GetAutomationId(root) == id || (root as FrameworkElement)?.Name == id))
            return match;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            if (TryFind<T>(child, id) is { } found)
                return found;
        return null;
    }

    public static List<T> All<T>(DependencyObject root) where T : DependencyObject
    {
        var list = new List<T>();
        void Walk(DependencyObject d)
        {
            if (d is T t)
                list.Add(t);
            foreach (var c in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>())
                Walk(c);
        }
        Walk(root);
        return list;
    }

    /// <summary>Todo el texto de los TextBlock de una ventana (para comprobar lo que dice).</summary>
    public static string AllText(DependencyObject root) => Dispatcher.CheckAccess()
        ? string.Join(" | ", All<TextBlock>(root).Where(t => !string.IsNullOrEmpty(t.Text)).Select(t => t.Text))
        : Run(() => AllText(root));
}

/// <summary>Las pruebas que usan el hilo de interfaz o el estado estático de la aplicación van de una en una.</summary>
[CollectionDefinition("app", DisableParallelization = true)]
public sealed class AppCollection;
