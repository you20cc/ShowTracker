using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;

namespace ShowTracker;

public sealed partial class MainPage : Page
{
    private readonly ShowStore _store = new();
    private string _keyword = "";
    private int _sortIndex;

    public MainPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _store.Load();

        var sortIndex = _store.LoadSortIndex();
        if (sortIndex < 0 || sortIndex >= SortBox.Items.Count)
        {
            sortIndex = 0;
        }

        // 恢复上次的排序；赋值会触发 SelectionChanged 完成刷新
        if (SortBox.SelectedIndex == sortIndex)
        {
            _sortIndex = sortIndex;
            RefreshList();
        }
        else
        {
            SortBox.SelectedIndex = sortIndex;
        }
    }

    private void RefreshList()
    {
        var rows = _store.Shows
            .Where(s => string.IsNullOrWhiteSpace(_keyword)
                        || s.Title.Contains(_keyword, StringComparison.OrdinalIgnoreCase)
                        || s.Note.Contains(_keyword, StringComparison.OrdinalIgnoreCase))
            .Select(s => new ShowRow(s))
            .ToList();

        rows = _sortIndex switch
        {
            // 远 → 近：没有更新时间的排最后
            1 => rows.OrderByDescending(r => r.DaysUntil ?? int.MinValue)
                     .ThenBy(r => r.Title, StringComparer.CurrentCulture)
                     .ToList(),
            2 => rows.OrderBy(r => r.WeekdayOrder)
                     .ThenBy(r => r.Title, StringComparer.CurrentCulture)
                     .ToList(),
            3 => rows.OrderByDescending(r => r.Item.Watched)
                     .ThenBy(r => r.Title, StringComparer.CurrentCulture)
                     .ToList(),
            4 => rows.OrderBy(r => r.Title, StringComparer.CurrentCulture).ToList(),
            // 近 → 远：没有更新时间的排最后
            _ => rows.OrderBy(r => r.DaysUntil ?? int.MaxValue)
                     .ThenBy(r => r.Title, StringComparer.CurrentCulture)
                     .ToList(),
        };

        ShowList.ItemsSource = rows;
        EmptyPanel.Visibility = _store.Shows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SummaryText.Text = $"共 {_store.Shows.Count} 部剧 · {DateTime.Today:M月d日}";
    }

    private void Sort_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // 初始化时控件还没创建完，先记住索引，加载完成后的刷新会用到
        if (ShowList is null)
        {
            return;
        }

        _sortIndex = SortBox.SelectedIndex;
        _store.SaveSortIndex(_sortIndex);
        RefreshList();
    }

    private void Search_TextChanged(object sender, TextChangedEventArgs e)
    {
        _keyword = SearchBox.Text.Trim();
        RefreshList();
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var item = await ShowEditDialogAsync(null);
        if (item == null)
        {
            return;
        }

        _store.Shows.Add(item);
        _store.Save();
        RefreshList();
    }

    private async Task EditRowAsync(ShowRow row)
    {
        var edited = await ShowEditDialogAsync(row.Item);
        if (edited == null)
        {
            return;
        }

        var index = _store.Shows.FindIndex(s => s.Id == row.Item.Id);
        if (index >= 0)
        {
            _store.Shows[index] = edited;
            _store.Save();
            RefreshList();
        }
    }

    private void Plus_Click(object sender, RoutedEventArgs e)
    {
        if (GetRow(sender) is not { } row)
        {
            return;
        }

        if (row.Item.Total > 0 && row.Item.Watched >= row.Item.Total)
        {
            return;
        }

        row.Item.Watched++;
        _store.Save();
        RefreshList();
    }

    private async Task DeleteRowAsync(ShowRow row)
    {
        var dialog = new ContentDialog
        {
            Title = "删除剧集",
            Content = $"确定删除「{row.Item.Title}」吗？",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            _store.Shows.RemoveAll(s => s.Id == row.Item.Id);
            _store.Save();
            RefreshList();
        }
    }

    /// <summary>右键剧集卡片弹出编辑/删除菜单。</summary>
    private void Row_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ShowRow row)
        {
            return;
        }

        var flyout = new MenuFlyout();

        var editItem = new MenuFlyoutItem
        {
            Text = "编辑",
            Icon = new FontIcon { Glyph = "\uE70F" },
        };
        editItem.Click += async (_, _) => await EditRowAsync(row);

        var deleteItem = new MenuFlyoutItem
        {
            Text = "删除",
            Icon = new FontIcon { Glyph = "\uE74D" },
        };
        deleteItem.Click += async (_, _) => await DeleteRowAsync(row);

        flyout.Items.Add(editItem);
        flyout.Items.Add(deleteItem);

        flyout.ShowAt((FrameworkElement)sender, e.GetPosition((UIElement)sender));
    }

    private void Link_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ShowRow row)
        {
            OpenLink(row);
        }
    }

    private async void OpenLink(ShowRow row)
    {
        if (string.IsNullOrWhiteSpace(row.Item.Link))
        {
            await ShowMessageAsync("还没有资源链接", "右键这部剧选「编辑」，填一个链接吧。");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(row.Item.Link) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("打不开链接", ex.Message);
        }
    }

    private static void AddAnimation(Storyboard storyboard, DependencyObject target,
        string property, double to, Duration duration, EasingFunctionBase ease)
    {
        var animation = new DoubleAnimation { To = to, Duration = duration, EasingFunction = ease };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        storyboard.Children.Add(animation);
    }

    private Task ShowMessageAsync(string title, string content) =>
        new ContentDialog
        {
            Title = title,
            Content = content,
            CloseButtonText = "知道了",
            XamlRoot = XamlRoot,
        }.ShowAsync().AsTask();

    private static ShowRow? GetRow(object sender) =>
        (sender as FrameworkElement)?.DataContext as ShowRow;

    /// <summary>弹出新增/编辑对话框，取消时返回 null。</summary>
    private async Task<ShowItem?> ShowEditDialogAsync(ShowItem? existing)
    {
        var titleBox = new TextBox
        {
            Header = "剧名",
            Text = existing?.Title ?? "",
            PlaceholderText = "例如：漫长的季节",
        };

        var watchedBox = new NumberBox
        {
            Header = "已看集数",
            Minimum = 0,
            SmallChange = 1,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            Value = existing?.Watched ?? 0,
        };

        var totalBox = new NumberBox
        {
            Header = "总集数（不知道填 0）",
            Minimum = 0,
            SmallChange = 1,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            Value = existing?.Total ?? 0,
        };

        var ruleBox = new ComboBox
        {
            Header = "更新方式",
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        ruleBox.Items.Add("每周固定一天");
        ruleBox.Items.Add("每隔 N 天");
        ruleBox.Items.Add("指定日期");
        ruleBox.Items.Add("不记录更新");
        ruleBox.SelectedIndex = existing == null ? 0 : (int)existing.Rule;

        var weekdayBox = new ComboBox
        {
            Header = "星期几更新",
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        foreach (var day in new[] { "周一", "周二", "周三", "周四", "周五", "周六", "周日" })
        {
            weekdayBox.Items.Add(day);
        }
        weekdayBox.SelectedIndex = Math.Clamp((existing?.Weekday ?? 1) - 1, 0, 6);

        var intervalBox = new NumberBox
        {
            Header = "间隔天数",
            Minimum = 1,
            SmallChange = 1,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            Value = existing?.IntervalDays ?? 7,
        };

        var dateBox = new CalendarDatePicker
        {
            Header = "下次更新日期",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Date = existing?.NextDate ?? DateTimeOffset.Now,
        };

        var timeBox = new TextBox
        {
            Header = "更新时间（可选）",
            Text = existing?.UpdateTime ?? "",
            PlaceholderText = "20:00",
        };

        var linkBox = new TextBox
        {
            Header = "资源链接",
            Text = existing?.Link ?? "",
            PlaceholderText = "https://…",
        };

        var noteBox = new TextBox
        {
            Header = "备注（可选）",
            Text = existing?.Note ?? "",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 70,
        };

        var errorText = new TextBlock
        {
            Text = "请先填写剧名",
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.IndianRed),
            Visibility = Visibility.Collapsed,
        };

        void SyncVisibility()
        {
            var index = ruleBox.SelectedIndex;
            weekdayBox.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
            intervalBox.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
            dateBox.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        }

        ruleBox.SelectionChanged += (_, _) => SyncVisibility();
        SyncVisibility();

        var panel = new StackPanel { Spacing = 10, Width = 400 };
        panel.Children.Add(titleBox);
        panel.Children.Add(watchedBox);
        panel.Children.Add(totalBox);
        panel.Children.Add(ruleBox);
        panel.Children.Add(weekdayBox);
        panel.Children.Add(intervalBox);
        panel.Children.Add(dateBox);
        panel.Children.Add(timeBox);
        panel.Children.Add(linkBox);
        panel.Children.Add(noteBox);
        panel.Children.Add(errorText);

        var contentRoot = new ScrollViewer
        {
            Content = panel,
            MaxHeight = 540,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };

        // 自定义遮罩 + 卡片弹窗，遮罩与卡片一起做动画，避免遮罩瞬间变暗
        var dim = new Microsoft.UI.Xaml.Shapes.Rectangle
        {
            Fill = new SolidColorBrush(Microsoft.UI.Colors.Black),
            Opacity = 0,
        };

        var titleText = new TextBlock
        {
            Text = existing == null ? "添加剧集" : "编辑剧集",
            FontSize = 20,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        };

        var saveButton = new Button
        {
            Content = "保存",
            Style = (Style)Application.Current.Resources["AccentButtonStyle"],
        };

        var cancelButton = new Button { Content = "取消" };

        var buttonRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        buttonRow.Children.Add(cancelButton);
        buttonRow.Children.Add(saveButton);

        var card = new Border
        {
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x32, 0x32, 0x32)),
            BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x4A, 0x4A, 0x4A)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(24, 20, 24, 20),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                Spacing = 14,
                Children =
                {
                    titleText,
                    contentRoot,
                    buttonRow,
                },
            },
        };

        var overlay = new Grid();
        overlay.Children.Add(dim);
        overlay.Children.Add(card);

        var root = (Grid)Content;
        Grid.SetRowSpan(overlay, 3);
        overlay.Margin = new Thickness(-24, -20, -24, -12);
        root.Children.Add(overlay);

        // 在显示前就把初始状态设为透明+缩小，避免弹出瞬间先闪一帧完整界面
        var cardTransform = new CompositeTransform
        {
            ScaleX = 0.92,
            ScaleY = 0.92,
            TranslateY = 28,
        };
        card.RenderTransform = cardTransform;
        card.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
        card.Opacity = 0;

        // 遮罩与卡片同时播放动画，避免遮罩瞬间变暗
        var duration = new Duration(TimeSpan.FromMilliseconds(260));
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var showStoryboard = new Storyboard();
        AddAnimation(showStoryboard, dim, "Opacity", 0.45, duration, ease);
        AddAnimation(showStoryboard, card, "Opacity", 1, duration, ease);
        AddAnimation(showStoryboard, cardTransform, "ScaleX", 1, duration, ease);
        AddAnimation(showStoryboard, cardTransform, "ScaleY", 1, duration, ease);
        AddAnimation(showStoryboard, cardTransform, "TranslateY", 0, duration, ease);
        showStoryboard.Begin();

        titleBox.Focus(FocusState.Programmatic);

        var result = new TaskCompletionSource<bool>();
        var isClosing = false;

        async void CloseAsync(bool saved)
        {
            if (isClosing)
            {
                return;
            }

            isClosing = true;
            var hideDuration = new Duration(TimeSpan.FromMilliseconds(150));
            var hideStoryboard = new Storyboard();
            AddAnimation(hideStoryboard, overlay, "Opacity", 0,
                hideDuration, new CubicEase { EasingMode = EasingMode.EaseIn });
            hideStoryboard.Begin();

            await Task.Delay(150);
            root.Children.Remove(overlay);
            result.TrySetResult(saved);
        }

        cancelButton.Click += (_, _) => CloseAsync(false);

        saveButton.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(titleBox.Text))
            {
                errorText.Visibility = Visibility.Visible;
                return;
            }

            CloseAsync(true);
        };

        overlay.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Escape)
            {
                CloseAsync(false);
            }
        };

        if (!await result.Task)
        {
            return null;
        }

        return new ShowItem
        {
            Id = existing?.Id ?? Guid.NewGuid().ToString("N"),
            Title = titleBox.Text.Trim(),
            Watched = double.IsNaN(watchedBox.Value) ? 0 : Math.Max(0, (int)watchedBox.Value),
            Total = double.IsNaN(totalBox.Value) ? 0 : Math.Max(0, (int)totalBox.Value),
            Rule = (UpdateRule)ruleBox.SelectedIndex,
            Weekday = weekdayBox.SelectedIndex + 1,
            IntervalDays = double.IsNaN(intervalBox.Value) ? 7 : Math.Max(1, (int)intervalBox.Value),
            AnchorDate = existing?.AnchorDate ?? DateTimeOffset.Now,
            NextDate = dateBox.Date,
            UpdateTime = timeBox.Text.Trim(),
            Link = linkBox.Text.Trim(),
            Note = noteBox.Text.Trim(),
        };
    }
}
