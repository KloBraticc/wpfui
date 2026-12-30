// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Navigation;
using Wpf.Ui.Common;
using Wpf.Ui.Controls.Interfaces;

namespace Wpf.Ui.Controls;

[TemplatePart(Name = "PART_Root", Type = typeof(System.Windows.Controls.Primitives.ButtonBase))]
[TemplatePart(Name = "PART_Expander", Type = typeof(System.Windows.Controls.Primitives.ButtonBase))]
[TemplatePart(Name = "PART_Trail", Type = typeof(ItemsControl))]
[TemplatePart(Name = "PART_RootExpander", Type = typeof(System.Windows.Controls.Primitives.ButtonBase))]
public class Breadcrumb : System.Windows.Controls.Control
{
    public static readonly DependencyProperty CurrentProperty = DependencyProperty.Register(nameof(Current),
        typeof(string), typeof(Breadcrumb), new PropertyMetadata(String.Empty));

    public static readonly DependencyProperty NavigationProperty = DependencyProperty.Register(nameof(Navigation),
        typeof(INavigation), typeof(Breadcrumb),
        new PropertyMetadata(null, OnNavigationChanged));

    public static readonly DependencyProperty SubPageProperty = DependencyProperty.Register(nameof(SubPage),
        typeof(string), typeof(Breadcrumb), new PropertyMetadata(String.Empty, OnSubPageChanged));

    private static readonly DependencyPropertyKey HasSubPagePropertyKey = DependencyProperty.RegisterReadOnly(nameof(HasSubPage),
        typeof(bool), typeof(Breadcrumb), new PropertyMetadata(false));

    public static readonly DependencyProperty HasSubPageProperty = HasSubPagePropertyKey.DependencyProperty;

    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon),
        typeof(SymbolRegular), typeof(Breadcrumb), new PropertyMetadata(SymbolRegular.Empty));

    public static readonly DependencyProperty HeaderProperty = DependencyProperty.RegisterAttached("Header",
        typeof(string), typeof(Breadcrumb), new PropertyMetadata(null));

    public static readonly DependencyProperty RootTitleProperty = DependencyProperty.RegisterAttached("RootTitle",
        typeof(string), typeof(Breadcrumb), new PropertyMetadata(null));

    public static readonly DependencyProperty ShowsOriginProperty = DependencyProperty.RegisterAttached("ShowsOrigin",
        typeof(bool), typeof(Breadcrumb), new PropertyMetadata(false));

    public static readonly DependencyProperty TrailProperty = DependencyProperty.RegisterAttached("Trail",
        typeof(IReadOnlyList<BreadcrumbStep>), typeof(Breadcrumb), new PropertyMetadata(null));

    private static readonly DependencyProperty PageTrailProperty = DependencyProperty.Register("PageTrail",
        typeof(IReadOnlyList<BreadcrumbStep>), typeof(Breadcrumb), new PropertyMetadata(null, OnPageTrailChanged));

    private static readonly DependencyProperty PageHeaderProperty = DependencyProperty.Register("PageHeader",
        typeof(string), typeof(Breadcrumb), new PropertyMetadata(String.Empty, OnPageHeaderChanged));

    public static readonly RoutedEvent BackRequestedEvent = EventManager.RegisterRoutedEvent("BackRequested",
        RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(Breadcrumb));

    private System.Windows.Controls.Primitives.ButtonBase? _root;

    private System.Windows.Controls.Primitives.ButtonBase? _sub;

    private System.Windows.Controls.Primitives.ButtonBase? _rootExpander;

    private ItemsControl? _trail;

    private BreadcrumbStep[] _steps = Array.Empty<BreadcrumbStep>();

    private int _hiddenSteps;

    public static readonly DependencyProperty ShowsExpanderProperty = DependencyProperty.Register(nameof(ShowsExpander),
        typeof(bool), typeof(Breadcrumb), new PropertyMetadata(false));

    public static readonly DependencyProperty IsExpandedProperty = DependencyProperty.Register(nameof(IsExpanded),
        typeof(bool), typeof(Breadcrumb), new PropertyMetadata(false));

    public static readonly DependencyProperty RootTrailingProperty = DependencyProperty.Register(nameof(RootTrailing),
        typeof(object), typeof(Breadcrumb), new PropertyMetadata(null));

    public object? RootTrailing
    {
        get => GetValue(RootTrailingProperty);
        set => SetValue(RootTrailingProperty, value);
    }

    public bool ShowsExpander
    {
        get => (bool)GetValue(ShowsExpanderProperty);
        set => SetValue(ShowsExpanderProperty, value);
    }

    public bool IsExpanded
    {
        get => (bool)GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    public bool IsExpanderMouseOver => _sub?.IsMouseOver == true || _rootExpander?.IsMouseOver == true;

    public event EventHandler? ExpanderEntered;

    public event EventHandler? ExpanderLeft;

    public event EventHandler? ExpanderClicked;

    private Frame? _frame;

    private object? _parentContent;

    private Frame? _parentFrame;

    private object? _content;

    private string _pageName = String.Empty;

    private INavigationItem? _lastItem;

    private INavigationItem? _origin;

    private bool _showingOrigin;

    public event EventHandler? RootItemChanged;

    public INavigationItem? RootItem { get; private set; }

    public string Current
    {
        get => (string)GetValue(CurrentProperty);
        set => SetValue(CurrentProperty, value);
    }

    public INavigation Navigation
    {
        get => GetValue(NavigationProperty) as INavigation;
        set => SetValue(NavigationProperty, value);
    }

    public string SubPage
    {
        get => (string)GetValue(SubPageProperty);
        set => SetValue(SubPageProperty, value);
    }

    public SymbolRegular Icon
    {
        get => (SymbolRegular)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public bool HasSubPage => (bool)GetValue(HasSubPageProperty);

    public static string? GetHeader(DependencyObject element) => (string?)element.GetValue(HeaderProperty);

    public static void SetHeader(DependencyObject element, string? value) => element.SetValue(HeaderProperty, value);

    public static string? GetRootTitle(DependencyObject element) => (string?)element.GetValue(RootTitleProperty);

    public static void SetRootTitle(DependencyObject element, string? value) => element.SetValue(RootTitleProperty, value);

    public static IReadOnlyList<BreadcrumbStep>? GetTrail(DependencyObject element) => (IReadOnlyList<BreadcrumbStep>?)element.GetValue(TrailProperty);

    public static void SetTrail(DependencyObject element, IReadOnlyList<BreadcrumbStep>? value) => element.SetValue(TrailProperty, value);

    public static bool GetShowsOrigin(DependencyObject element) => (bool)element.GetValue(ShowsOriginProperty);

    public static void SetShowsOrigin(DependencyObject element, bool value) => element.SetValue(ShowsOriginProperty, value);

    public static void AddBackRequestedHandler(DependencyObject element, RoutedEventHandler handler)
    {
        if (element is UIElement target)
            target.AddHandler(BackRequestedEvent, handler);
    }

    public static void RemoveBackRequestedHandler(DependencyObject element, RoutedEventHandler handler)
    {
        if (element is UIElement target)
            target.RemoveHandler(BackRequestedEvent, handler);
    }

    public Breadcrumb()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public override void OnApplyTemplate()
    {
        if (_root != null)
            _root.Click -= OnRootClick;

        Unhook(_sub);
        Unhook(_rootExpander);
        _trail?.RemoveHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, (RoutedEventHandler)OnStepClick);

        base.OnApplyTemplate();

        _root = GetTemplateChild("PART_Root") as System.Windows.Controls.Primitives.ButtonBase;
        _sub = GetTemplateChild("PART_Expander") as System.Windows.Controls.Primitives.ButtonBase;

        if (_root != null)
            _root.Click += OnRootClick;

        _rootExpander = GetTemplateChild("PART_RootExpander") as System.Windows.Controls.Primitives.ButtonBase;
        Hook(_sub);
        Hook(_rootExpander);
        _trail = GetTemplateChild("PART_Trail") as ItemsControl;
        _trail?.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, (RoutedEventHandler)OnStepClick);
        ShowSteps();
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (_steps.Length == 0)
            return base.MeasureOverride(constraint);

        Size unlimited = new(Double.PositiveInfinity, constraint.Height);
        base.MeasureOverride(unlimited);
        HideSteps(0);
        for (int hidden = 1; hidden <= _steps.Length && base.MeasureOverride(unlimited).Width > constraint.Width; hidden++)
            HideSteps(hidden);

        return base.MeasureOverride(constraint);
    }

    private void HideSteps(int count)
    {
        if (_trail == null)
            return;

        _hiddenSteps = count;
        DependencyObject? changed = null;
        for (int i = 0; i < _trail.Items.Count; i++)
        {
            if (_trail.ItemContainerGenerator.ContainerFromIndex(i) is not UIElement container)
                continue;

            bool isShown = i switch
            {
                0 => count < _steps.Length,
                1 => count > 0 && count < _steps.Length,
                _ => i - 1 > count,
            };
            Visibility visibility = isShown ? Visibility.Visible : Visibility.Collapsed;
            if (container.Visibility == visibility)
                continue;

            container.Visibility = visibility;
            changed = VisualTreeHelper.GetParent(container);
        }

        for (; changed is UIElement part && !ReferenceEquals(part, this); changed = VisualTreeHelper.GetParent(changed))
            part.InvalidateMeasure();
    }

    private void ShowSteps()
    {
        if (_trail == null)
            return;

        _hiddenSteps = 0;
        _trail.ItemsSource = _steps.Length == 0 ? null : _steps.Take(1).Append(new BreadcrumbStep("\u2026", OpenHiddenStep)).Concat(_steps.Skip(1)).ToArray();
        InvalidateMeasure();
    }

    private void OpenHiddenStep()
    {
        if (_hiddenSteps > 0 && _hiddenSteps < _steps.Length)
            _steps[_hiddenSteps].Open();
    }

    private void OnStepClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (e.OriginalSource is FrameworkElement { DataContext: BreadcrumbStep step })
            step.Open();
    }

    private void Hook(System.Windows.Controls.Primitives.ButtonBase? part)
    {
        if (part == null)
            return;
        part.Click += OnSubClick;
        part.MouseEnter += OnSubMouseEnter;
        part.MouseLeave += OnSubMouseLeave;
    }

    private void Unhook(System.Windows.Controls.Primitives.ButtonBase? part)
    {
        if (part == null)
            return;
        part.Click -= OnSubClick;
        part.MouseEnter -= OnSubMouseEnter;
        part.MouseLeave -= OnSubMouseLeave;
    }

    private void OnSubClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (ShowsExpander)
            ExpanderClicked?.Invoke(this, EventArgs.Empty);
    }

    private void OnSubMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (ShowsExpander)
            ExpanderEntered?.Invoke(this, EventArgs.Empty);
    }

    private void OnSubMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (ShowsExpander)
            ExpanderLeft?.Invoke(this, EventArgs.Empty);
    }

    protected virtual void OnNavigated(INavigation sender, RoutedNavigationEventArgs e)
    {
        AttachFrame();
        UpdateCurrent(Navigation?.Frame?.Content);
    }

    private void UpdateCurrent(object? content)
    {
        INavigationItem? item = FindItemForContent(content) ?? Navigation?.Current as INavigationItem;

        if (item?.Content is not string pageName || String.IsNullOrEmpty(pageName))
            return;

        if (!ReferenceEquals(item, _lastItem))
        {
            _origin = _lastItem;
            _lastItem = item;
        }

        _content = content;
        _pageName = pageName;
        Refresh();
    }

    private void Refresh()
    {
        if (String.IsNullOrEmpty(_pageName))
            return;

        string header = GetValue(PageHeaderProperty) as string ?? String.Empty;
        string? origin = _origin?.Content as string;
        _showingOrigin = header.Length == 0 && !String.IsNullOrEmpty(origin) && !ReferenceEquals(_origin, _lastItem) && _content is DependencyObject element && GetShowsOrigin(element);
        string? rootTitle = !_showingOrigin && header.Length > 0 && _content is DependencyObject titled ? GetRootTitle(titled) : null;
        Current = _showingOrigin ? origin! : String.IsNullOrEmpty(rootTitle) ? _pageName : rootTitle;
        string subPage = _showingOrigin ? _pageName : header;
        if (_steps.Length == 0 && String.Equals(subPage.Trim(), Current.Trim(), StringComparison.CurrentCultureIgnoreCase))
        {
            bool hasOrigin = !String.IsNullOrEmpty(origin) && !ReferenceEquals(_origin, _lastItem) && _origin?.PageType != null
                && !String.Equals(origin!.Trim(), subPage.Trim(), StringComparison.CurrentCultureIgnoreCase);
            _showingOrigin = hasOrigin;
            Current = hasOrigin ? origin! : Current;
            subPage = hasOrigin ? subPage : String.Empty;
        }
        SubPage = subPage;
        INavigationItem? root = _showingOrigin ? _origin : _lastItem;
        if (ReferenceEquals(root, RootItem))
            return;

        RootItem = root;
        RootItemChanged?.Invoke(this, EventArgs.Empty);
    }

    private INavigationItem? FindItemForContent(object? content)
    {
        if (content == null || Navigation == null)
            return null;

        Type type = content.GetType();

        foreach (INavigationControl control in Navigation.Items)
            if (control is INavigationItem item && item.PageType == type && (control is not UIElement element || element.Visibility == Visibility.Visible))
                return item;

        foreach (INavigationControl control in Navigation.Footer)
            if (control is INavigationItem item && item.PageType == type && (control is not UIElement element || element.Visibility == Visibility.Visible))
                return item;

        return null;
    }

    protected virtual void OnNavigationChanged()
    {
        if (Navigation == null)
            return;

        Navigation.Navigated -= OnNavigated;
        Navigation.Navigated += OnNavigated;
        AttachFrame();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (Navigation != null)
        {
            Navigation.Navigated -= OnNavigated;
            Navigation.Navigated += OnNavigated;
        }

        AttachFrame();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (Navigation != null)
            Navigation.Navigated -= OnNavigated;

        DetachFrame();
    }

    private void AttachFrame()
    {
        Frame? frame = Navigation?.Frame;

        if (ReferenceEquals(frame, _frame))
            return;

        DetachFrame();
        _frame = frame;

        if (_frame == null)
            return;

        if (!ReferenceEquals(_parentFrame, _frame))
        {
            _parentContent = null;
            _parentFrame = _frame;
        }

        _frame.Navigated += OnFrameNavigated;
        TrackContent(_frame.Content);
    }

    private void DetachFrame()
    {
        if (_frame != null)
            _frame.Navigated -= OnFrameNavigated;

        _frame = null;
    }

    private void OnFrameNavigated(object sender, NavigationEventArgs e)
    {
        TrackContent(e.Content);
        UpdateCurrent(e.Content);
    }

    private void TrackContent(object? content)
    {
        BindingOperations.ClearBinding(this, PageHeaderProperty);
        BindingOperations.ClearBinding(this, PageTrailProperty);
        _content = content;

        if (content is DependencyObject element && (String.IsNullOrEmpty(GetHeader(element)) || IsNavigationPage(content)))
            _parentContent = content;

        if (content is DependencyObject page)
        {
            SetBinding(PageTrailProperty, new Binding { Source = page, Path = new PropertyPath(TrailProperty), Mode = BindingMode.OneWay });
            SetBinding(PageHeaderProperty, new Binding { Source = page, Path = new PropertyPath(HeaderProperty), Mode = BindingMode.OneWay, FallbackValue = String.Empty, TargetNullValue = String.Empty });
            return;
        }

        ClearValue(PageTrailProperty);
        ClearValue(PageHeaderProperty);
    }

    private bool IsNavigationPage(object content) => Navigation?.Current is INavigationItem item && item.PageType != null && item.PageType == content.GetType();

    private void OnRootClick(object sender, RoutedEventArgs e)
    {
        if (!HasSubPage)
            return;

        if (_frame?.Content is UIElement titled && !String.IsNullOrEmpty(GetRootTitle(titled)))
        {
            titled.RaiseEvent(new RoutedEventArgs(BackRequestedEvent, titled));
            return;
        }

        if (_showingOrigin && _origin?.PageType != null && Navigation != null)
        {
            Navigation.Navigate(_origin.PageType);
            return;
        }

        if (_frame?.Content is UIElement current && ReferenceEquals(current, _parentContent))
        {
            current.RaiseEvent(new RoutedEventArgs(BackRequestedEvent, current));
            return;
        }

        if (_frame != null && _parentContent != null && !ReferenceEquals(_frame.Content, _parentContent))
        {
            _frame.Navigate(_parentContent);
            return;
        }

        if (_frame?.CanGoBack == true)
            _frame.GoBack();
    }

    private static void OnPageTrailChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Breadcrumb breadcrumb)
            return;

        breadcrumb._steps = (e.NewValue as IReadOnlyList<BreadcrumbStep>)?.ToArray() ?? Array.Empty<BreadcrumbStep>();
        breadcrumb.ShowSteps();
        breadcrumb.Refresh();
    }

    private static void OnPageHeaderChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Breadcrumb breadcrumb)
            breadcrumb.Refresh();
    }

    private static void OnSubPageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Breadcrumb breadcrumb)
            breadcrumb.SetValue(HasSubPagePropertyKey, !String.IsNullOrEmpty(e.NewValue as string));
    }

    private static void OnNavigationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Breadcrumb breadcrumb)
            return;

        if (e.OldValue is INavigation oldNavigation)
            oldNavigation.Navigated -= breadcrumb.OnNavigated;

        breadcrumb.OnNavigationChanged();
    }
}
