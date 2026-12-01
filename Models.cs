using Microsoft.UI.Xaml;

namespace ShowTracker;

/// <summary>更新方式</summary>
public enum UpdateRule
{
    /// <summary>每周固定一天</summary>
    Weekly = 0,
    /// <summary>每隔 N 天</summary>
    Interval = 1,
    /// <summary>指定日期</summary>
    FixedDate = 2,
    /// <summary>不记录更新</summary>
    None = 3,
}

/// <summary>一条剧集记录，直接序列化到本地 JSON。</summary>
public class ShowItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public int Watched { get; set; }
    public int Total { get; set; }
    public UpdateRule Rule { get; set; } = UpdateRule.Weekly;
    /// <summary>1=周一 ... 7=周日</summary>
    public int Weekday { get; set; } = 1;
    public int IntervalDays { get; set; } = 7;
    public DateTimeOffset AnchorDate { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset? NextDate { get; set; }
    public string UpdateTime { get; set; } = "";
    public string Link { get; set; } = "";
    public string Note { get; set; } = "";
}

/// <summary>列表一行的展示数据。</summary>
public class ShowRow
{
    public ShowItem Item { get; }
    public string Title { get; }
    public string Subtitle { get; }
    public double Percent { get; }
    public string ProgressText { get; }
    public string UpdateText { get; }
    public int? DaysUntil { get; }
    /// <summary>下次更新是周几：0=周一 … 6=周日；没有更新时间的为 7。</summary>
    public int WeekdayOrder { get; }
    /// <summary>只有在填了总集数时才显示进度条。</summary>
    public Visibility ProgressBarVisibility { get; }

    public ShowRow(ShowItem item)
    {
        Item = item;
        Title = item.Title;

        var today = DateTime.Today;
        var next = ShowSchedule.GetNextUpdate(item, today);
        DaysUntil = next.HasValue ? (next.Value - today).Days : null;
        WeekdayOrder = next.HasValue ? ((int)next.Value.DayOfWeek + 6) % 7 : 7;

        Percent = item.Total > 0 ? Math.Clamp(item.Watched * 100.0 / item.Total, 0, 100) : 0;
        ProgressText = item.Total > 0 ? $"{item.Watched} / {item.Total} 集" : $"已看 {item.Watched} 集";
        ProgressBarVisibility = item.Total > 0 ? Visibility.Visible : Visibility.Collapsed;

        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(item.Note))
        {
            parts.Add(item.Note.Trim());
        }

        if (string.IsNullOrWhiteSpace(item.Link))
        {
            parts.Add("未填资源链接");
        }
        else if (parts.Count == 0)
        {
            // 有链接但没备注时显示域名，避免出现一条像白线的占位符
            parts.Add(Uri.TryCreate(item.Link, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)
                ? uri.Host
                : "已填资源链接");
        }

        Subtitle = parts.Count > 0 ? string.Join(" · ", parts) : "未填资源链接";

        UpdateText = BuildUpdateText(item, next);
    }

    private static string BuildUpdateText(ShowItem item, DateTime? next)
    {
        if (!next.HasValue)
        {
            return "不提醒更新";
        }

        var today = DateTime.Today;
        var days = (next.Value - today).Days;
        var time = item.UpdateTime.Trim();

        if (days < 0)
        {
            return "已过更新时间";
        }

        if (string.IsNullOrEmpty(time))
        {
            return days switch
            {
                0 => "今天更新",
                1 => "明天更新",
                _ => $"{next.Value:M月d日} 更新",
            };
        }

        return days switch
        {
            0 => $"今天 {time} 更新",
            1 => $"明天 {time} 更新",
            _ => $"{next.Value:M月d日} {time} 更新",
        };
    }
}

/// <summary>根据更新规则推算下一次更新日期。</summary>
public static class ShowSchedule
{
    public static DateTime? GetNextUpdate(ShowItem item, DateTime today)
    {
        today = today.Date;

        switch (item.Rule)
        {
            case UpdateRule.Weekly:
            {
                var current = today.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)today.DayOfWeek;
                var target = Math.Clamp(item.Weekday, 1, 7);
                var diff = (target - current + 7) % 7;
                return today.AddDays(diff);
            }
            case UpdateRule.Interval:
            {
                var anchor = item.AnchorDate.Date;
                var interval = Math.Max(1, item.IntervalDays);
                if (anchor > today)
                {
                    return anchor;
                }
                var passed = (int)(today - anchor).TotalDays;
                return anchor.AddDays((passed / interval + 1) * interval);
            }
            case UpdateRule.FixedDate:
                return item.NextDate?.Date;
            default:
                return null;
        }
    }
}
