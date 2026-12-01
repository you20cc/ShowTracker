using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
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
        RefreshList();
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

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (GetRow(sender) is not { } row)
        {
            return;
        }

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

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (GetRow(sender) is not { } row)
        {
            return;
        }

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

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (GetRow(sender) is not { } row)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(row.Item.Link))
        {
            await ShowMessageAsync("还没有资源链接", "点「编辑」给这部剧填一个链接吧。");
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

        var dialog = new ContentDialog
        {
            Title = existing == null ? "添加剧集" : "编辑剧集",
            PrimaryButtonText = "保存",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
            Content = new ScrollViewer
            {
                Content = panel,
                MaxHeight = 540,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            },
        };

        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (string.IsNullOrWhiteSpace(titleBox.Text))
            {
                errorText.Visibility = Visibility.Visible;
                args.Cancel = true;
            }
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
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
