using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Meridian.Helpers
{
    public static class ItemEntranceAnimation
    {
        public static readonly DependencyProperty StoryboardProperty =
            DependencyProperty.RegisterAttached(
                "Storyboard",
                typeof(Storyboard),
                typeof(ItemEntranceAnimation),
                new PropertyMetadata(null, OnStoryboardChanged));

        private static readonly DependencyProperty LastAnimatedItemProperty =
            DependencyProperty.RegisterAttached(
                "LastAnimatedItem",
                typeof(WeakReference),
                typeof(ItemEntranceAnimation),
                new PropertyMetadata(null));

        public static Storyboard GetStoryboard(DependencyObject obj)
        {
            return (Storyboard)obj.GetValue(StoryboardProperty);
        }

        public static void SetStoryboard(DependencyObject obj, Storyboard value)
        {
            obj.SetValue(StoryboardProperty, value);
        }

        private static void OnStoryboardChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is FrameworkElement element))
                return;

            if (e.OldValue != null)
            {
                element.Loaded -= OnElementLoaded;
                element.Unloaded -= OnElementUnloaded;
                element.DataContextChanged -= OnDataContextChanged;
            }

            if (e.NewValue != null)
            {
                element.Loaded += OnElementLoaded;
                element.Unloaded += OnElementUnloaded;
                element.DataContextChanged += OnDataContextChanged;
            }
        }

        private static void OnElementLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element)
            {
                PlayIfNewItem(element, element.DataContext);
            }
        }

        private static void OnElementUnloaded(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element)
            {
                element.ClearValue(LastAnimatedItemProperty);
            }
        }

        private static void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!(sender is FrameworkElement element) || !element.IsLoaded)
                return;

            if (ReferenceEquals(e.NewValue, e.OldValue))
                return;

            PlayIfNewItem(element, e.NewValue);
        }

        private static void PlayIfNewItem(FrameworkElement element, object item)
        {
            if (item == null || item == DependencyProperty.UnsetValue || IsDisconnectedItem(item))
                return;

            var lastRef = (WeakReference)element.GetValue(LastAnimatedItemProperty);
            if (lastRef != null && ReferenceEquals(lastRef.Target, item))
                return;

            var storyboard = GetStoryboard(element);
            if (storyboard == null)
                return;

            if (!storyboard.IsFrozen && storyboard.CanFreeze)
            {
                storyboard.Freeze();
            }

            element.SetValue(LastAnimatedItemProperty, new WeakReference(item));

            if (!(element.RenderTransform is TranslateTransform) || element.RenderTransform.IsFrozen)
            {
                element.RenderTransform = new TranslateTransform();
            }

            storyboard.Begin(element, HandoffBehavior.SnapshotAndReplace, false);
        }

        private static bool IsDisconnectedItem(object item)
        {
            // WPF sets DataContext to internal MS.Internal.NamedObject ({DisconnectedItem}) during virtualization recycling
            return item.GetType().FullName == "MS.Internal.NamedObject";
        }
    }
}
