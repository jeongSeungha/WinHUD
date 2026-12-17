using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WinHud.App.Drawing;
using WinHud.App.Overlay;
using WinHud.Core.Display;

namespace WinHud.App.Fullscreen;

/// <summary>
/// 가로 막대. 빈 막대 위에 값만큼을 채운다. 값이 바뀌면 0.2초 동안 새 값으로 움직인다(06 문서 6절).
/// 움직이는 값은 프레임마다 Frame이 계산해 넣는다. WPF의 애니메이션은 쓰지 않는다(프레임 상한을 지키려는 것이다).
/// </summary>
internal sealed class HudBar : FrameworkElement
{
    private readonly Tween _tween = new();
    private Brush _brush = Theme.Line;
    private double _value;
    private bool _moving;

    /// <summary>fraction(0~1)으로 옮긴다. at을 주면 그 시각부터 움직이고, 안 주면 바로 바뀐다.</summary>
    public void Set(double fraction, Brush brush, TimeSpan? at)
    {
        var target = double.IsNaN(fraction) ? 0 : Math.Clamp(fraction, 0, 1);
        if (!ReferenceEquals(brush, _brush))
        {
            _brush = brush;
            InvalidateVisual();
        }

        if (at is { } now)
        {
            if (target != _tween.Target)
            {
                _tween.MoveTo(target, now);
                _moving = true;
            }

            return;
        }

        _tween.Set(target);
        _moving = false;
        if (_value != target)
        {
            _value = target;
            InvalidateVisual();
        }
    }

    /// <summary>움직이는 중이면 now의 값으로 다시 그린다.</summary>
    public void Frame(TimeSpan now)
    {
        if (!_moving)
        {
            return;
        }

        _value = _tween.At(now);
        _moving = _tween.IsMoving(now);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var radius = Math.Min(height / 2, 3);
        drawing.DrawRoundedRectangle(Theme.Track, null, new Rect(0, 0, width, height), radius, radius);
        if (_value > 0)
        {
            drawing.DrawRoundedRectangle(_brush, null, new Rect(0, 0, Math.Max(height, width * _value), height), radius, radius);
        }
    }
}

/// <summary>이름, 값, 막대가 있는 한 줄(BarRow). 이름은 왼쪽, 값은 오른쪽, 막대는 그 아래다.</summary>
internal sealed class HudBarRow : Grid
{
    private readonly TextBlock _label;
    private readonly TextBlock _value;
    private readonly HudBar _bar;

    /// <summary>textSize는 글자 크기, barHeight는 막대의 두께, gap은 다음 줄까지의 간격이다.</summary>
    public HudBarRow(double textSize, double barHeight, double gap)
    {
        Margin = new Thickness(0, 0, 0, gap);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _label = OverlayPanel.Text(Theme.Mono, textSize, Theme.Header);
        _label.TextTrimming = TextTrimming.CharacterEllipsis;
        _value = OverlayPanel.Text(Theme.Mono, textSize, Theme.Value);
        _value.Margin = new Thickness(12, 0, 0, 0);
        _bar = new HudBar { Height = barHeight, Margin = new Thickness(0, 3, 0, 0) };
        SetColumn(_value, 1);
        SetRow(_bar, 1);
        SetColumnSpan(_bar, 2);
        Children.Add(_label);
        Children.Add(_value);
        Children.Add(_bar);
    }

    public void Draw(BarRow row, TimeSpan? at)
    {
        _label.Text = row.Label;
        _value.Text = row.Value;
        _value.Foreground = Theme.Number(row.Level);
        _bar.Set(row.Fraction, Theme.Gauge(row.Level), at);
        Opacity = OverlayPanel.Dim(row.IsStale);
    }

    public void Frame(TimeSpan now) => _bar.Frame(now);
}
