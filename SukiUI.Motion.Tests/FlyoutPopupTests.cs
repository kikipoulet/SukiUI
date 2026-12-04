using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Styling;

namespace SukiUI.Motion.Tests;

/// <summary>
/// The SukiUI Flyout / MenuFlyout shape: Avalonia's PopupFlyoutBase owns the Popup and creates
/// a FlyoutPresenter or MenuFlyoutPresenter as its child; the popup section tracks the popup's
/// open state and holds PopupFlyoutBase.Closing open through the collapse.
/// </summary>
public class FlyoutPopupTests
{
    private static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(160);

    private static ControlTheme BuildFlyoutPresenterTheme(PopupFlyoutBase flyout) =>
        new(typeof(FlyoutPresenter))
        {
            Setters =
            {
                new Setter(TemplatedControl.TemplateProperty, new FuncControlTemplate<FlyoutPresenter>((presenter, scope) =>
                {
                    var content = new ContentPresenter
                    {
                        Name = "PART_ContentPresenter",
                        [!ContentPresenter.ContentProperty] = presenter[!ContentControl.ContentProperty],
                    };
                    var root = new Border
                    {
                        Name = "PART_LayoutTransform",
                        RenderTransformOrigin = new RelativePoint(0.5, 0, RelativeUnit.Relative),
                        Width = 120,
                        Height = 60,
                        Child = content,
                    };
                    scope.Register(content.Name, content);
                    scope.Register(root.Name, root);
                    ConfigureMotion(presenter, flyout);
                    return root;
                })),
            },
        };

    private static ControlTheme BuildMenuFlyoutPresenterTheme(MenuFlyout flyout) =>
        new(typeof(MenuFlyoutPresenter))
        {
            Setters =
            {
                new Setter(TemplatedControl.TemplateProperty, new FuncControlTemplate<MenuFlyoutPresenter>((presenter, scope) =>
                {
                    var items = new ItemsPresenter { Name = "PART_ItemsPresenter" };
                    var root = new Border
                    {
                        Name = "PART_LayoutTransform",
                        RenderTransformOrigin = new RelativePoint(0.5, 0, RelativeUnit.Relative),
                        Child = items,
                    };
                    scope.Register(items.Name, items);
                    scope.Register(root.Name, root);
                    ConfigureMotion(presenter, flyout);
                    return root;
                })),
            },
        };

    private static void ConfigureMotion(TemplatedControl presenter, PopupFlyoutBase flyout)
    {
        Motion.Configure(presenter, motion =>
        {
            var popup = motion.Popup()
                .ResolvedBy(p => p.GetLogicalParent() as Popup)
                .RootPart("PART_LayoutTransform")
                .ItemsPresenterPart("PART_ItemsPresenter")
                .OpenWithPopup()
                .HoldOpenThroughCollapse((_, _, handler) =>
                {
                    EventHandler<CancelEventArgs> onClosing = (s, e) =>
                    {
                        if (flyout.IsOpen)
                            handler(s, e);
                    };
                    flyout.Closing += onClosing;
                    return new DelegateDisposable(() => flyout.Closing -= onClosing);
                });

            popup.OnOpening()
                 .Animate(popup.Root, SukiMotion.ScaleYProperty).From(0.72).To(1.0).WithSpring(new Spring(20.0, 40.8))
                 .And()
                 .Animate(popup.Root, Visual.OpacityProperty).From(0.0).To(1.0).Over(Fade);

            popup.OnClosing()
                 .Animate(popup.Root, SukiMotion.ScaleYProperty).To(0.888).WithSpring(new Spring(26.7, 34.7))
                 .And()
                 .Animate(popup.Root, Visual.OpacityProperty).To(0.0).Over(Fade);
        });
    }

    private static Border RootOf(PopupFlyoutBase flyout) =>
        ((TemplatedControl)flyout.Popup.Child!).GetTemplateDescendants().OfType<Border>()
            .Single(b => b.Name == "PART_LayoutTransform");

    [AvaloniaFact]
    public void Opening_a_flyout_animates_from_start_pose_to_rest()
    {
        var button = new Button { Content = "Open" };
        var flyout = new Flyout { Content = new TextBlock { Text = "Hello" } };
        flyout.FlyoutPresenterTheme = BuildFlyoutPresenterTheme(flyout);
        using var h = new MotionHarness(button);

        flyout.ShowAt(button);
        MotionHarness.Flush();

        var root = RootOf(flyout);
        Assert.True(flyout.IsOpen);
        Assert.True(flyout.Popup.IsOpen);
        Assert.Equal(0.0, root.Opacity);

        h.Frames(40);
        Assert.Equal(1.0, root.Opacity);
        Assert.Equal(1.0, SukiMotion.ScaleYProperty.Read(root), 3);
    }

    [AvaloniaFact]
    public void Hiding_a_flyout_holds_the_popup_open_through_the_collapse_then_closes()
    {
        var button = new Button { Content = "Open" };
        var flyout = new Flyout { Content = new TextBlock { Text = "Hello" } };
        flyout.FlyoutPresenterTheme = BuildFlyoutPresenterTheme(flyout);
        using var h = new MotionHarness(button);

        flyout.ShowAt(button);
        h.Frames(40);

        var root = RootOf(flyout);
        flyout.Hide();
        h.Frames(4);

        Assert.True(flyout.Popup.IsOpen, "popup closed before the collapse finished");
        Assert.True(flyout.IsOpen);
        Assert.InRange(root.Opacity, 0.01, 0.99);

        h.Frames(20);
        Assert.False(flyout.Popup.IsOpen, "popup stayed open after the collapse finished");
        Assert.False(flyout.IsOpen);
    }

    [AvaloniaFact]
    public void Reopening_a_flyout_after_collapse_animates_again()
    {
        var button = new Button { Content = "Open" };
        var flyout = new Flyout { Content = new TextBlock { Text = "Hello" } };
        flyout.FlyoutPresenterTheme = BuildFlyoutPresenterTheme(flyout);
        using var h = new MotionHarness(button);

        flyout.ShowAt(button);
        h.Frames(40);
        flyout.Hide();
        h.Frames(25);
        Assert.False(flyout.Popup.IsOpen);

        flyout.ShowAt(button);
        MotionHarness.Flush();

        var root = RootOf(flyout);
        Assert.True(flyout.Popup.IsOpen);
        Assert.Equal(0.0, root.Opacity);

        h.Frames(40);
        Assert.Equal(1.0, root.Opacity);
    }

    [AvaloniaFact]
    public void Extra_close_request_mid_collapse_does_not_restart_the_close()
    {
        var button = new Button { Content = "Open" };
        var flyout = new Flyout { Content = new TextBlock { Text = "Hello" } };
        flyout.FlyoutPresenterTheme = BuildFlyoutPresenterTheme(flyout);
        using var h = new MotionHarness(button);

        // Baseline: how many frames a normal collapse takes.
        flyout.ShowAt(button);
        h.Frames(40);
        flyout.Hide();
        int baselineFrames = 0;
        while (flyout.Popup.IsOpen && baselineFrames < 60)
        {
            h.Frame();
            baselineFrames++;
        }
        Assert.InRange(baselineFrames, 2, 59);

        // Reopen, close, and fire an extra Hide() halfway through (e.g. repeated outside clicks).
        flyout.ShowAt(button);
        h.Frames(40);
        flyout.Hide();
        int half = baselineFrames / 2;
        h.Frames(half);
        Assert.True(flyout.Popup.IsOpen);

        flyout.Hide();
        h.Frames(baselineFrames - half + 1);
        Assert.False(flyout.Popup.IsOpen);
        Assert.False(flyout.IsOpen);
    }

    [AvaloniaFact]
    public void MenuFlyout_closes_with_animation_when_presenter_closes()
    {
        var button = new Button { Content = "Menu" };
        var flyout = new MenuFlyout
        {
            ItemsSource = new[] { new MenuItem { Header = "One" }, new MenuItem { Header = "Two" } },
        };
        flyout.FlyoutPresenterTheme = BuildMenuFlyoutPresenterTheme(flyout);
        using var h = new MotionHarness(button);

        flyout.ShowAt(button);
        h.Frames(40);

        var presenter = (MenuFlyoutPresenter)flyout.Popup.Child!;
        presenter.Close();
        h.Frames(4);

        Assert.True(flyout.Popup.IsOpen, "MenuFlyout closed without playing its collapse");

        h.Frames(20);
        Assert.False(flyout.Popup.IsOpen);
        Assert.False(flyout.IsOpen);
    }

    [AvaloniaFact]
    public void Switching_placement_target_closes_old_popup_and_opens_at_new_target()
    {
        var buttonA = new Button { Content = "A" };
        var buttonB = new Button { Content = "B" };
        var host = new StackPanel { Children = { buttonA, buttonB } };
        var flyout = new Flyout { Content = new TextBlock { Text = "Hello" } };
        flyout.FlyoutPresenterTheme = BuildFlyoutPresenterTheme(flyout);
        using var h = new MotionHarness(host);

        flyout.ShowAt(buttonA);
        h.Frames(40);
        Assert.Same(buttonA, flyout.Target);

        flyout.ShowAt(buttonB);
        h.Frames(40);

        Assert.True(flyout.IsOpen);
        Assert.True(flyout.Popup.IsOpen);
        Assert.Same(buttonB, flyout.Target);
        Assert.Equal(1.0, RootOf(flyout).Opacity);
    }

    [AvaloniaFact]
    public void Overlay_hosted_flyout_animates_open_and_holds_close_through_collapse()
    {
        var button = new Button { Content = "Open" };
        var flyout = new Flyout { Content = new TextBlock { Text = "Frosted" } };
        flyout.FlyoutPresenterTheme = BuildFlyoutPresenterTheme(flyout);
        flyout.Popup.ShouldUseOverlayLayer = true;
        using var h = new MotionHarness(button);

        flyout.ShowAt(button);
        MotionHarness.Flush();

        var root = RootOf(flyout);
        Assert.True(flyout.Popup.IsUsingOverlayLayer);
        Assert.Equal(0.0, root.Opacity);

        h.Frames(40);
        Assert.Equal(1.0, root.Opacity);

        flyout.Hide();
        h.Frames(4);
        Assert.True(flyout.Popup.IsOpen);
        Assert.InRange(root.Opacity, 0.01, 0.99);

        h.Frames(20);
        Assert.False(flyout.Popup.IsOpen);
        Assert.False(flyout.IsOpen);
    }

    private sealed class DelegateDisposable(Action dispose) : IDisposable
    {
        private Action? _dispose = dispose;
        public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }
}
