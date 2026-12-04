using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Controls.Templates;
using Avalonia.LogicalTree;
using SukiUI.Motion;

namespace SukiUI.ControlsAnimation
{
    /// <summary>
    /// The Flyout / MenuFlyout flavor of the popup motion — the same feel and profile as
    /// <see cref="SukiPopupPreset.ComboBox"/> (<see cref="SukiPopupFeel"/>), adapted to
    /// <see cref="PopupFlyoutBase"/>'s lifecycle: Avalonia builds and owns the real popup
    /// (open, light-dismiss, Escape, <see cref="FlyoutBase.Hide"/>, menu item click), so the
    /// popup is the presenter's logical parent and every cancellable close is held through the
    /// collapse via <see cref="PopupFlyoutBase.Closing"/>. A deactivated window or non-cancellable
    /// teardown closes the flyout at once.
    /// </summary>
    public sealed class SukiFlyoutMotion : MotionBehavior<TemplatedControl, SukiPopupProfile>
    {
        private static readonly ConditionalWeakTable<Popup, PopupFlyoutBase> ByPopup = new();

        public static readonly AttachedProperty<bool> EnableProperty =
            RegisterEnable<SukiFlyoutMotion, TemplatedControl>();

        static SukiFlyoutMotion()
        {
            FlyoutBase.IsOpenProperty.Changed.AddClassHandler<PopupFlyoutBase>((flyout, e) =>
            {
                if (e.NewValue is not true)
                    return;

                var popup = flyout.Popup;
                ByPopup.AddOrUpdate(popup, flyout);

                // Host Flyout / MenuFlyout in the window's OverlayLayer so GlassCard's
                // BackdropEffect can blur the window content behind it. Stay native if the
                // target lives inside a PopupRoot (so a nested flyout isn't clipped to it).
                if (popup.Child is FlyoutPresenter or MenuFlyoutPresenter)
                {
                    bool useOverlay = flyout.Target is { } target
                        && TopLevel.GetTopLevel(target) is not PopupRoot;
                    popup.SetCurrentValue(Popup.ShouldUseOverlayLayerProperty, useOverlay);
                }
            });
        }

        /// <summary>Triggers the static constructor early (called by <see cref="SukiTheme"/>)
        /// so the very first flyout opened in an app already gets OverlayLayer hosting and
        /// closing tracking before its <see cref="Popup"/> opens.</summary>
        internal static void EnsureInitialized() { }

        public static bool GetEnable(TemplatedControl element) => element.GetValue(EnableProperty);
        public static void SetEnable(TemplatedControl element, bool value) => element.SetValue(EnableProperty, value);

        protected override SukiPopupProfile GetProfile(TemplatedControl control) =>
            SukiAnimationTheme.For(control).Popup[SukiPopupPreset.ComboBox];

        protected override void Configure(MotionBuilder<TemplatedControl, SukiPopupProfile> motion)
        {
            var popup = motion.Popup()
                .ResolvedBy(presenter => presenter.GetLogicalParent() as Popup)
                .RootPart("PART_LayoutTransform")
                .ItemsPresenterPart("PART_ItemsPresenter")
                .OpenWithPopup()
                .HoldOpenThroughCollapse(SubscribeFlyoutClosing);

            SukiPopupFeel.Apply(popup);

            popup.OnOpening().Do(ctx =>
            {
                if (ctx.Control.GetLogicalParent() is Popup p &&
                    ctx.Control.GetTemplateDescendants().OfType<Control>()
                        .FirstOrDefault(c => c.Name == "PART_LayoutTransform") is { } root)
                    root.RenderTransformOrigin = OriginFor(p);
            });
        }

        private static IDisposable? SubscribeFlyoutClosing(
            TemplatedControl _, Popup popup, EventHandler<CancelEventArgs> handler)
        {
            if (FindFlyout(popup) is not { } flyout)
                return null;

            EventHandler<CancelEventArgs> onClosing = (sender, e) =>
            {
                // HideCore(canCancel: false) clears IsOpen before closing the Popup (target
                // detached, switching placement target): never cancel a non-cancellable teardown.
                if (flyout.IsOpen)
                    handler(sender, e);
            };
            flyout.Closing += onClosing;
            return new ClosingUnsubscriber(flyout, onClosing);
        }

        private static PopupFlyoutBase? FindFlyout(Popup popup)
        {
            if (ByPopup.TryGetValue(popup, out var flyout))
                return flyout;

            if (popup.PlacementTarget is { } target)
            {
                flyout = Match((target as Button)?.Flyout, popup)
                    ?? Match((target as SplitButton)?.Flyout, popup)
                    ?? Match(target.ContextFlyout, popup)
                    ?? Match(FlyoutBase.GetAttachedFlyout(target), popup);

                if (flyout is not null)
                {
                    ByPopup.AddOrUpdate(popup, flyout);
                    return flyout;
                }
            }

            return null;
        }

        private static PopupFlyoutBase? Match(FlyoutBase? candidate, Popup popup) =>
            candidate is PopupFlyoutBase flyout && ReferenceEquals(flyout.Popup, popup) ? flyout : null;

        internal static RelativePoint OriginFor(Popup popup) => popup.Placement switch
        {
            PlacementMode.Bottom => new RelativePoint(0.5, 0.0, RelativeUnit.Relative),
            PlacementMode.BottomEdgeAlignedLeft => new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
            PlacementMode.BottomEdgeAlignedRight => new RelativePoint(1.0, 0.0, RelativeUnit.Relative),
            PlacementMode.Top => new RelativePoint(0.5, 1.0, RelativeUnit.Relative),
            PlacementMode.TopEdgeAlignedLeft => new RelativePoint(0.0, 1.0, RelativeUnit.Relative),
            PlacementMode.TopEdgeAlignedRight => new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
            PlacementMode.Right => new RelativePoint(0.0, 0.5, RelativeUnit.Relative),
            PlacementMode.RightEdgeAlignedTop => new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
            PlacementMode.RightEdgeAlignedBottom => new RelativePoint(0.0, 1.0, RelativeUnit.Relative),
            PlacementMode.Left => new RelativePoint(1.0, 0.5, RelativeUnit.Relative),
            PlacementMode.LeftEdgeAlignedTop => new RelativePoint(1.0, 0.0, RelativeUnit.Relative),
            PlacementMode.LeftEdgeAlignedBottom => new RelativePoint(1.0, 1.0, RelativeUnit.Relative),
            PlacementMode.Pointer => new RelativePoint(0.0, 0.0, RelativeUnit.Relative),
            PlacementMode.Center => new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            PlacementMode.AnchorAndGravity => OriginForGravity(popup.PlacementGravity),
            _ => new RelativePoint(0.5, 0.0, RelativeUnit.Relative),
        };

        private static RelativePoint OriginForGravity(PopupGravity gravity)
        {
            double x = gravity.HasFlag(PopupGravity.Right) ? 0.0
                : gravity.HasFlag(PopupGravity.Left) ? 1.0
                : 0.5;
            double y = gravity.HasFlag(PopupGravity.Bottom) ? 0.0
                : gravity.HasFlag(PopupGravity.Top) ? 1.0
                : 0.5;
            return new RelativePoint(x, y, RelativeUnit.Relative);
        }

        private sealed class ClosingUnsubscriber(PopupFlyoutBase flyout, EventHandler<CancelEventArgs> handler) : IDisposable
        {
            private PopupFlyoutBase? _flyout = flyout;
            private EventHandler<CancelEventArgs>? _handler = handler;

            public void Dispose()
            {
                if (_flyout is { } f && _handler is { } h)
                    f.Closing -= h;
                _flyout = null;
                _handler = null;
            }
        }
    }
}
