using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;

namespace SukiUI.Motion.Tests;

/// <summary>The single Visual.Effect slot shared by the blur and shadow properties.</summary>
public class EffectSlotTests
{
    // The blur and shadow properties ADOPT the effect already in the slot and mutate it
    // in place. An effect coming from a style setter is one instance shared by every control
    // the style matches, so animating one control's shadow changes them all.
    [AvaloniaFact]
    public void Animating_a_styled_shadow_does_not_touch_other_controls()
    {
        var (first, second, h) = TwoStyledBorders(new DropShadowEffect { Opacity = 0.5, BlurRadius = 10 });
        using var _ = h;
        Assert.Same(first.Effect, second.Effect); // precondition: the setter value is shared

        SukiMotion.ShadowOpacityProperty.Write(first, 0.9);
        SukiMotion.ShadowBlurProperty.Write(first, 30);

        var other = Assert.IsType<DropShadowEffect>(second.Effect);
        Assert.Equal(0.5, other.Opacity);
        Assert.Equal(10, other.BlurRadius);
    }

    [AvaloniaFact]
    public void Animating_a_styled_blur_does_not_touch_other_controls()
    {
        var (first, second, h) = TwoStyledBorders(new BlurEffect { Radius = 4 });
        using var _ = h;
        Assert.Same(first.Effect, second.Effect); // precondition: the setter value is shared

        SukiMotion.BlurProperty.Write(first, 12);

        Assert.Equal(4, Assert.IsType<BlurEffect>(second.Effect).Radius);
    }

    [AvaloniaFact]
    public void Animating_a_styled_backdrop_blur_does_not_touch_other_controls()
    {
        var first = new Border { Width = 50, Height = 50 };
        var second = new Border { Width = 50, Height = 50 };
        var panel = new StackPanel { Children = { first, second } };
        using var h = new MotionHarness(panel);
        h.Window.Styles.Add(new Style(x => x.OfType<Border>())
        {
            Setters = { new Setter(Visual.BackdropEffectProperty, new BlurEffect { Radius = 85 }) },
        });
        MotionHarness.Flush();
        Assert.Same(first.BackdropEffect, second.BackdropEffect);

        SukiMotion.BackdropBlurProperty.Write(first, 20);

        Assert.Equal(20, Assert.IsType<BlurEffect>(first.BackdropEffect).Radius);
        Assert.Equal(85, Assert.IsType<BlurEffect>(second.BackdropEffect).Radius);
    }

    [AvaloniaFact]
    public void Backdrop_blur_ramps_smoothly_and_detaches_below_threshold()
    {
        var border = new Border { Width = 50, Height = 50 };
        using var h = new MotionHarness(border);

        _ = Motion.Of(border)
            .Animate(SukiMotion.BackdropBlurProperty).From(0.0).To(85.0).Over(TimeSpan.FromMilliseconds(160))
            .PlayAsync();

        Assert.Null(border.BackdropEffect);
        h.Frames(5);
        Assert.InRange(SukiMotion.BackdropBlurProperty.Read(border), 20.0, 65.0);
        h.Frames(8);
        Assert.Equal(85.0, Assert.IsType<BlurEffect>(border.BackdropEffect).Radius, 1);

        _ = Motion.Of(border)
            .Animate(SukiMotion.BackdropBlurProperty).To(0.0).Over(TimeSpan.FromMilliseconds(160))
            .PlayAsync();
        h.Frames(12);
        Assert.Null(border.BackdropEffect);
    }

    private static (Border First, Border Second, MotionHarness Harness) TwoStyledBorders(IEffect effect)
    {
        var first = new Border { Width = 50, Height = 50 };
        var second = new Border { Width = 50, Height = 50 };
        var panel = new StackPanel { Children = { first, second } };
        var h = new MotionHarness(panel);
        h.Window.Styles.Add(new Style(x => x.OfType<Border>())
        {
            Setters = { new Setter(Visual.EffectProperty, effect) },
        });
        MotionHarness.Flush();
        return (first, second, h);
    }
}
