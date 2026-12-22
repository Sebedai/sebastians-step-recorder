using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace StepRecorder.App.Ui;

/// <summary>
/// Zurückhaltende Animationen wie in Windows: kurzes Einblenden eines Fensterinhalts und weiches Überblenden
/// nach einem Inhaltswechsel. Abgeschaltet, wenn Windows keine Animationen zeigen soll (Barrierefreiheit) oder
/// STEPRECORDER_NOANIM=1 gesetzt ist.
/// </summary>
static class Anim
{
    public static bool On => SystemParameters.ClientAreaAnimation && Environment.GetEnvironmentVariable("STEPRECORDER_NOANIM") != "1";

    static readonly IEasingFunction Out = new CubicEase { EasingMode = EasingMode.EaseOut };

    static DoubleAnimation A(double? from, double to, int ms, int delay = 0) => new()
    {
        From = from, To = to, Duration = TimeSpan.FromMilliseconds(ms), BeginTime = TimeSpan.FromMilliseconds(delay), EasingFunction = Out
    };

    /// <summary>Einblenden mit kleinem Versatz nach oben (dy &gt; 0) bzw. unten; danach ist das Element wieder ganz normal.</summary>
    public static void Appear(UIElement e, int delayMs = 0, double dy = 4, int ms = 200)
    {
        if (!On) return;
        var tt = new TranslateTransform(0, dy);
        var old = e.RenderTransform;
        e.RenderTransform = old is null || old == Transform.Identity ? tt : new TransformGroup { Children = { old, tt } };
        e.Opacity = 0;
        var fade = A(0, 1, ms, delayMs);
        fade.FillBehavior = FillBehavior.Stop;
        fade.Completed += (_, _) => { e.Opacity = 1; e.RenderTransform = old ?? Transform.Identity; };
        var move = A(dy, 0, ms + 60, delayMs);
        tt.BeginAnimation(TranslateTransform.YProperty, move);
        e.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    /// <summary>Weiches Überblenden nach einem Inhaltswechsel (z. B. anderer Schritt).</summary>
    public static void Refresh(UIElement e, double from = 0.25, int ms = 220)
    {
        if (!On) return;
        var a = A(from, 1, ms);
        a.FillBehavior = FillBehavior.Stop;
        e.BeginAnimation(UIElement.OpacityProperty, a);
    }

    /// <summary>Anteil, um den WPF-UI den Inhalt eines Aufklappers noch verschiebt (1 = zu, 0 = offen); die Klasse ist dort nicht öffentlich.</summary>
    static readonly DependencyProperty? Slide = typeof(Wpf.Ui.Controls.CardExpander).Assembly.GetType("Wpf.Ui.Animations.AnimationProperties")?.GetField("AnimationTagValueProperty")?.GetValue(null) as DependencyProperty;

    /// <summary>
    /// Aufklapper gleiten nur, wenn jemand sie aufklappt. Was beim Erscheinen schon offen ist, steht sofort da – sonst rutschte der Inhalt
    /// bei jedem Schrittwechsel neu herein. Ohne Animationen öffnet sich auch von Hand alles ohne Bewegung.
    /// </summary>
    public static Expander Calm(Expander ex)
    {
        ex.Loaded += (_, _) => { if (ex.IsExpanded || !On) Hold(ex, true); };
        // ab dem ersten Zuklappen von Hand gleitet er wieder
        if (On) ex.Collapsed += (_, e) => { if (ReferenceEquals(e.OriginalSource, ex)) Hold(ex, false); };
        return ex;
    }

    /// <summary>Inhalt an seinem Platz festhalten: Die Bewegung aus der Vorlage läuft auf einer Ebene darunter und lässt sich nur überdecken, nicht anhalten.</summary>
    static void Hold(Expander ex, bool still)
    {
        if (Slide != null && ex.Template?.FindName("ContentPresenterBorder", ex) is UIElement content)
            content.BeginAnimation(Slide, still ? new DoubleAnimation(0, TimeSpan.Zero) : null);
    }
}
