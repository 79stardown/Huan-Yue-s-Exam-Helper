using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace ExamHelper.Controls;

public partial class ScrollingBanner : UserControl
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<ScrollingBanner, string?>(nameof(Text));

    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<ScrollingBanner, bool>(nameof(IsActive));

    public static readonly StyledProperty<int> RevisionProperty =
        AvaloniaProperty.Register<ScrollingBanner, int>(nameof(Revision));

    private const double PixelsPerSecond = 150;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = new();
    private double _x;
    private double _textWidth;

    public ScrollingBanner()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += OnTick;
        SizeChanged += (_, _) =>
        {
            if (!IsActive)
            {
                return;
            }

            _textWidth = MeasureText();
            CenterVertically();
            if (!_timer.IsEnabled)
            {
                Restart();
            }
        };
        AttachedToVisualTree += (_, _) =>
        {
            if (IsActive)
            {
                Restart();
            }
        };
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public int Revision
    {
        get => GetValue(RevisionProperty);
        set => SetValue(RevisionProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty)
        {
            BannerText.Text = Text ?? string.Empty;
            if (IsActive)
            {
                Restart();
            }
        }
        else if (change.Property == IsActiveProperty || change.Property == RevisionProperty)
        {
            if (IsActive)
            {
                Restart();
            }
            else
            {
                _timer.Stop();
                _clock.Reset();
            }
        }
    }

    private void Restart()
    {
        BannerText.Text = Text ?? string.Empty;
        BannerText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _textWidth = BannerText.DesiredSize.Width;
        CenterVertically();
        _x = Bounds.Width > 0 ? Bounds.Width : 1600;
        Canvas.SetLeft(BannerText, _x);
        _clock.Restart();
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!IsActive)
        {
            _timer.Stop();
            return;
        }

        var elapsed = _clock.Elapsed.TotalSeconds;
        _clock.Restart();
        _x -= PixelsPerSecond * elapsed;

        if (_textWidth <= 0)
        {
            _textWidth = MeasureText();
        }

        if (_x < -_textWidth)
        {
            _x = Bounds.Width > 0 ? Bounds.Width : 1600;
        }

        Canvas.SetLeft(BannerText, _x);
    }

    private double MeasureText()
    {
        BannerText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return BannerText.DesiredSize.Width;
    }

    private void CenterVertically()
    {
        var availableHeight = Bounds.Height > 0 ? Bounds.Height : 110;
        Canvas.SetTop(BannerText, Math.Max(0, (availableHeight - 44) / 2));
    }
}
