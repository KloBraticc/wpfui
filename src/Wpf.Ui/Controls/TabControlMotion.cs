using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Wpf.Ui.Animations;
using Wpf.Ui.Hardware;

namespace Wpf.Ui.Controls;

public static class TabControlMotion
{
    public const int DefaultTransitionDuration = 380;

    private sealed class TabMotionState
    {
        public int LastSelectedIndex = -1;

        public bool IsReady;
    }

    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(TabControlMotion),
        new PropertyMetadata(false, OnIsEnabledChanged)
    );

    public static readonly DependencyProperty TransitionDurationProperty = DependencyProperty.RegisterAttached(
        "TransitionDuration",
        typeof(int),
        typeof(TabControlMotion),
        new PropertyMetadata(DefaultTransitionDuration)
    );

    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State",
        typeof(TabMotionState),
        typeof(TabControlMotion),
        new PropertyMetadata(null)
    );

    static TabControlMotion()
    {
        EventManager.RegisterClassHandler(typeof(TabControl), Selector.SelectionChangedEvent, new SelectionChangedEventHandler(OnSelectionChanged));
    }

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    public static int GetTransitionDuration(DependencyObject element) => (int)element.GetValue(TransitionDurationProperty);

    public static void SetTransitionDuration(DependencyObject element, int value) => element.SetValue(TransitionDurationProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TabControl tabControl)
            return;

        tabControl.Loaded -= OnLoaded;
        tabControl.Unloaded -= OnUnloaded;

        if (e.NewValue is true)
        {
            tabControl.Loaded += OnLoaded;
            tabControl.Unloaded += OnUnloaded;
            if (tabControl.IsLoaded)
                SyncLoadedState(tabControl);
        }
        else
        {
            tabControl.ClearValue(StateProperty);
            Transitions.ResetTransition(FindContentHost(tabControl));
        }
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TabControl tabControl || !ReferenceEquals(e.OriginalSource, tabControl))
            return;

        if (!GetIsEnabled(tabControl))
            return;

        SyncLoadedState(tabControl);
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TabControl tabControl || !ReferenceEquals(e.OriginalSource, tabControl))
            return;

        tabControl.ClearValue(StateProperty);
        Transitions.ResetTransition(FindContentHost(tabControl));
    }

    private static void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not TabControl tabControl || !ReferenceEquals(e.OriginalSource, tabControl))
            return;

        if (!GetIsEnabled(tabControl))
            return;

        TabMotionState state = GetOrCreateState(tabControl);
        int newIndex = tabControl.SelectedIndex;
        int oldIndex = ResolvePreviousIndex(tabControl, e, state.LastSelectedIndex);
        state.LastSelectedIndex = newIndex;

        if (!state.IsReady ||
            !tabControl.IsLoaded ||
            !tabControl.IsVisible ||
            oldIndex < 0 ||
            newIndex < 0 ||
            oldIndex == newIndex)
        {
            return;
        }

        if (RenderReady.ReducedMotion ||
            AnimationState.IsLoading ||
            HardwareAcceleration.AnimationsDisabled)
        {
            return;
        }

        int duration = GetTransitionDuration(tabControl);
        if (duration <= 0)
            return;

        TabItem? selectedTab = ResolveSelectedTab(tabControl, out object? incomingContent);
        if (incomingContent is null)
            return;

        ContentPresenter? contentHost = FindContentHost(tabControl);
        if (contentHost is null || !contentHost.IsVisible)
            return;

        TransitionType transitionType = ResolveTransitionType(tabControl, oldIndex, newIndex, selectedTab, e);
        FrameworkElement? waitTarget = ResolveWaitTarget(tabControl, selectedTab, contentHost, incomingContent);
        Transitions.ApplyTransition(contentHost, transitionType, duration, waitTarget, true);
    }

    private static void SyncLoadedState(TabControl tabControl)
    {
        TabMotionState state = GetOrCreateState(tabControl);
        state.LastSelectedIndex = tabControl.SelectedIndex;
        state.IsReady = true;
    }

    private static TabMotionState GetOrCreateState(TabControl tabControl)
    {
        if (tabControl.GetValue(StateProperty) is TabMotionState existing)
            return existing;

        TabMotionState state = new();
        tabControl.SetValue(StateProperty, state);
        return state;
    }

    private static int ResolvePreviousIndex(TabControl tabControl, SelectionChangedEventArgs e, int lastSelectedIndex)
    {
        if (e.RemovedItems.Count > 0)
        {
            int removedIndex = tabControl.Items.IndexOf(e.RemovedItems[0]);
            if (removedIndex >= 0)
                return removedIndex;
        }

        return lastSelectedIndex;
    }

    private static TabItem? ResolveSelectedTab(TabControl tabControl, out object? incomingContent)
    {
        object? selectedItem = tabControl.SelectedItem;
        if (selectedItem is TabItem directTab)
        {
            incomingContent = directTab.Content;
            return directTab;
        }

        if (selectedItem is not null)
        {
            if (tabControl.ItemContainerGenerator.ContainerFromItem(selectedItem) is TabItem generatedTab)
            {
                incomingContent = generatedTab.Content;
                return generatedTab;
            }

            incomingContent = selectedItem;
            return null;
        }

        incomingContent = null;
        return null;
    }

    private static ContentPresenter? FindContentHost(TabControl tabControl)
    {
        return tabControl.Template?.FindName("PART_SelectedContentHost", tabControl) as ContentPresenter;
    }

    private static FrameworkElement? ResolveWaitTarget(
        TabControl tabControl,
        TabItem? selectedTab,
        ContentPresenter contentHost,
        object incomingContent)
    {
        if (incomingContent is not FrameworkElement contentElement || contentElement.IsLoaded)
            return null;

        if (tabControl.ContentTemplate is not null ||
            tabControl.ContentTemplateSelector is not null ||
            contentHost.ContentTemplate is not null ||
            contentHost.ContentTemplateSelector is not null)
        {
            return null;
        }

        if (selectedTab is not null &&
            (selectedTab.ContentTemplate is not null || selectedTab.ContentTemplateSelector is not null))
        {
            return null;
        }

        return contentElement;
    }

    private static TransitionType ResolveTransitionType(
        TabControl tabControl,
        int oldIndex,
        int newIndex,
        TabItem? selectedTab,
        SelectionChangedEventArgs e)
    {
        FrameworkElement? oldContainer = ResolveTabContainer(
            tabControl,
            e.RemovedItems.Count > 0 ? e.RemovedItems[0] : null,
            oldIndex);
        FrameworkElement? newContainer = selectedTab ?? ResolveTabContainer(
            tabControl,
            e.AddedItems.Count > 0 ? e.AddedItems[0] : null,
            newIndex);

        if (TryGetTabCenter(tabControl, oldContainer, out Point oldCenter) &&
            TryGetTabCenter(tabControl, newContainer, out Point newCenter))
        {
            double rowTolerance = Math.Max(oldContainer!.ActualHeight, newContainer!.ActualHeight) * 0.5;
            if (Math.Abs(newCenter.Y - oldCenter.Y) < rowTolerance && Math.Abs(newCenter.X - oldCenter.X) > 0.5)
            {
                return newCenter.X > oldCenter.X
                    ? TransitionType.FadeInWithSlideRight
                    : TransitionType.FadeInWithSlideLeft;
            }
        }

        return newIndex > oldIndex
            ? TransitionType.FadeInWithSlideRight
            : TransitionType.FadeInWithSlideLeft;
    }

    private static FrameworkElement? ResolveTabContainer(TabControl tabControl, object? item, int index)
    {
        if (item is TabItem directTab)
            return directTab;

        if (item is not null && tabControl.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement fromItem)
            return fromItem;

        if (index >= 0 &&
            index < tabControl.Items.Count &&
            tabControl.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement fromIndex)
        {
            return fromIndex;
        }

        return null;
    }

    private static bool TryGetTabCenter(TabControl tabControl, FrameworkElement? container, out Point center)
    {
        center = default;
        if (container is null ||
            !container.IsLoaded ||
            !container.IsVisible ||
            container.ActualWidth <= 0 ||
            container.ActualHeight <= 0)
        {
            return false;
        }

        if (!tabControl.IsAncestorOf(container))
            return false;

        try
        {
            center = container.TransformToAncestor(tabControl)
                .Transform(new Point(container.ActualWidth * 0.5, container.ActualHeight * 0.5));
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
