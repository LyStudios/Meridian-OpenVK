using Microsoft.Xaml.Behaviors;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Meridian.Behaviours
{
    public class TransitionBehaviour : Behavior<FrameworkElement>
    {
        private const int MaxBatchStaggerMs = 300;

        private readonly Dictionary<FrameworkElement, WeakReference> _animatedContainerItems = new Dictionary<FrameworkElement, WeakReference>();
        private DependencyPropertyDescriptor _itemsSourceDescriptor;
        private bool _panelAnimated;

        public static readonly DependencyProperty TransitionProperty =
            DependencyProperty.Register("Transition", typeof(Storyboard), typeof(TransitionBehaviour), new PropertyMetadata(default(Storyboard)));

        public Storyboard Transition
        {
            get { return (Storyboard)GetValue(TransitionProperty); }
            set { SetValue(TransitionProperty, value); }
        }

        public static readonly DependencyProperty TransitionDelayProperty =
            DependencyProperty.Register("TransitionDelay", typeof(int), typeof(TransitionBehaviour), new PropertyMetadata(300));

        public int TransitionDelay
        {
            get { return (int)GetValue(TransitionDelayProperty); }
            set { SetValue(TransitionDelayProperty, value); }
        }

        public static readonly DependencyProperty TransitionIndexProperty =
            DependencyProperty.RegisterAttached("TransitionIndex", typeof(int), typeof(TransitionBehaviour), new PropertyMetadata(default(int)));

        public static void SetTransitionIndex(UIElement element, int value)
        {
            element.SetValue(TransitionIndexProperty, value);
        }

        public static int GetTransitionIndex(UIElement element)
        {
            return (int)element.GetValue(TransitionIndexProperty);
        }

        public static readonly DependencyProperty IgnoreTransitionProperty =
            DependencyProperty.RegisterAttached("IgnoreTransition", typeof(bool), typeof(TransitionBehaviour), new PropertyMetadata(default(bool)));

        public static void SetIgnoreTransition(UIElement element, bool value)
        {
            element.SetValue(IgnoreTransitionProperty, value);
        }

        public static bool GetIgnoreTransition(UIElement element)
        {
            return (bool)element.GetValue(IgnoreTransitionProperty);
        }

        protected override void OnAttached()
        {
            _animatedContainerItems.Clear();
            _panelAnimated = false;
            AssociatedObject.Loaded += AssociatedObject_Loaded;
            AssociatedObject.Unloaded += AssociatedObject_Unloaded;

            if (AssociatedObject is ItemsControl itemsControl)
            {
                itemsControl.ItemContainerGenerator.StatusChanged += ItemContainerGenerator_StatusChanged;
                _itemsSourceDescriptor = DependencyPropertyDescriptor.FromProperty(ItemsControl.ItemsSourceProperty, typeof(ItemsControl));
                _itemsSourceDescriptor?.AddValueChanged(itemsControl, ItemsControl_ItemsSourceChanged);
            }

            base.OnAttached();
        }

        protected override void OnDetaching()
        {
            AssociatedObject.Loaded -= AssociatedObject_Loaded;
            AssociatedObject.Unloaded -= AssociatedObject_Unloaded;

            if (AssociatedObject is ItemsControl itemsControl)
            {
                itemsControl.ItemContainerGenerator.StatusChanged -= ItemContainerGenerator_StatusChanged;
                _itemsSourceDescriptor?.RemoveValueChanged(itemsControl, ItemsControl_ItemsSourceChanged);
                _itemsSourceDescriptor = null;
            }

            _animatedContainerItems.Clear();
            base.OnDetaching();
        }

        private void AssociatedObject_Unloaded(object sender, RoutedEventArgs e)
        {
            _animatedContainerItems.Clear();
            _panelAnimated = false;
        }

        private void ItemsControl_ItemsSourceChanged(object sender, EventArgs e)
        {
            _animatedContainerItems.Clear();
        }

        private void ItemContainerGenerator_StatusChanged(object sender, EventArgs e)
        {
            if (Transition == null)
                return;

            if (((ItemContainerGenerator)sender).Status != GeneratorStatus.ContainersGenerated)
                return;

            AnimateNewItemsControlContainers();
        }

        private void AssociatedObject_Loaded(object sender, RoutedEventArgs e)
        {
            if (Transition == null)
                return;

            if (AssociatedObject is ItemsControl)
            {
                AnimateNewItemsControlContainers();
            }
            else if (AssociatedObject is Panel panel && !_panelAnimated)
            {
                _panelAnimated = true;
                var targets = new List<FrameworkElement>(panel.Children.Count);
                for (int i = 0; i < panel.Children.Count; i++)
                {
                    if (panel.Children[i] is FrameworkElement element)
                        targets.Add(element);
                }

                AnimateTargets(targets);
            }
        }

        private void AnimateNewItemsControlContainers()
        {
            if (!(AssociatedObject is ItemsControl itemsControl))
                return;

            int count = itemsControl.Items.Count;
            var currentContainers = new HashSet<FrameworkElement>();
            var newTargets = new List<FrameworkElement>();

            for (int i = 0; i < count; i++)
            {
                var container = itemsControl.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement;
                if (container == null)
                    continue;

                object item = itemsControl.Items[i];
                if (item == null || IsDisconnectedItem(item))
                    continue;

                currentContainers.Add(container);

                if (!_animatedContainerItems.TryGetValue(container, out var lastRef) ||
                    !ReferenceEquals(lastRef.Target, item))
                {
                    _animatedContainerItems[container] = new WeakReference(item);
                    newTargets.Add(container);
                }
            }

            // Prune containers that scrolled out / were de-virtualized so they can animate again when re-entering
            if (_animatedContainerItems.Count > currentContainers.Count)
            {
                var stale = new List<FrameworkElement>();
                foreach (var key in _animatedContainerItems.Keys)
                {
                    if (!currentContainers.Contains(key))
                        stale.Add(key);
                }

                for (int i = 0; i < stale.Count; i++)
                {
                    _animatedContainerItems.Remove(stale[i]);
                }
            }

            if (newTargets.Count > 0)
            {
                AnimateTargets(newTargets);
            }
        }

        private void AnimateTargets(List<FrameworkElement> targets)
        {
            for (var index = 0; index < targets.Count; index++)
            {
                var target = targets[index];
                if ((bool)target.GetValue(IgnoreTransitionProperty))
                    continue;

                var transitionIndex = Convert.ToInt32(target.GetValue(TransitionIndexProperty));
                var effectiveIndex = transitionIndex != 0 ? transitionIndex : index;
                var delayMs = Math.Min(TransitionDelay * effectiveIndex, MaxBatchStaggerMs);

                if (!(target.RenderTransform is TranslateTransform) || target.RenderTransform.IsFrozen)
                {
                    target.RenderTransform = new TranslateTransform();
                }

                if (delayMs <= 0)
                {
                    // Reuse frozen Storyboard directly when no stagger delay is needed
                    Transition.Begin(target, HandoffBehavior.SnapshotAndReplace, false);
                }
                else
                {
                    var storyboard = Transition.Clone();
                    for (var i = 1; i < storyboard.Children.Count; i++)
                    {
                        storyboard.Children[i].BeginTime = TimeSpan.FromMilliseconds(delayMs);
                    }

                    storyboard.Begin(target, HandoffBehavior.SnapshotAndReplace, false);
                }
            }
        }

        private static bool IsDisconnectedItem(object item)
        {
            return item.GetType().FullName == "MS.Internal.NamedObject";
        }
    }
}
