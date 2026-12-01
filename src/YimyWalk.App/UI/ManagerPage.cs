using YimyWalk.App.Host;
using YimyWalk.App.UI.Controls;

namespace YimyWalk.App.UI;

internal enum ManagerPageId
{
    Overview,
    Pets,
    Characters,
    Interactions,
    Settings
}

internal abstract class ManagerPage : UserControl
{
    private readonly ManagerPageId _pageId;

    protected ManagerPage(AppHost host, ManagerPageId pageId)
    {
        Host = host;
        _pageId = pageId;
        UiTheme.StylePage(this);
        BackColor = JournalStyle.For(pageId).Paper;
        Dock = DockStyle.Fill;
        AutoScroll = true;
        Padding = new Padding(25, 18, 25, 18);
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        TabStop = true;
    }

    protected AppHost Host { get; }

    public abstract string PageTitle { get; }

    /// <summary>Refreshes values owned by AppHost without rebuilding the page.</summary>
    public virtual void RefreshFromHost() { }

    protected TableLayoutPanel CreateRootLayout()
    {
        var layout = UiLayout.Stack();
        Controls.Add(layout);
        return layout;
    }

    protected Panel AddHeading(TableLayoutPanel layout, string title, string subtitle = "")
    {
        var heading = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 0, 0, 17),
            MinimumSize = Size.Empty
        };
        var titleLabel = new Label
        {
            Text = title,
            AutoSize = true,
            Font = UiTheme.TitleFont,
            BackColor = Color.Transparent,
            ForeColor = JournalStyle.For(_pageId).Ink,
            Location = new Point(0, 0)
        };
        var subtitleLabel = new Label
        {
            Text = subtitle,
            AutoSize = true,
            MaximumSize = new Size(760, 0),
            Font = UiTheme.BodyFont,
            BackColor = Color.Transparent,
            ForeColor = UiTheme.Muted,
            Location = new Point(2, 0)
        };
        var titleHeight = titleLabel.GetPreferredSize(Size.Empty).Height;
        subtitleLabel.Location = new Point(2, titleHeight + UiTheme.Space8);
        var subtitleHeight = subtitleLabel.GetPreferredSize(new Size(760, 0)).Height;
        var minimum = Math.Max(LogicalToDeviceUnits(52), titleHeight + UiTheme.Space8);
        heading.MinimumSize = new Size(0, string.IsNullOrWhiteSpace(subtitle) ? minimum : Math.Max(minimum, subtitleLabel.Top + subtitleHeight + UiTheme.Space8));
        if (!string.IsNullOrWhiteSpace(subtitle)) heading.Controls.Add(subtitleLabel);
        else subtitleLabel.Dispose();
        heading.Controls.Add(titleLabel);
        heading.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var size = 38 * heading.DeviceDpi / 96f;
            JournalDecor.Sticker(e.Graphics, _pageId, new RectangleF(titleLabel.Right + size / 3, 0, size, size));
            using var rule = new Pen(JournalStyle.For(_pageId).Bookmark, 1.5f)
            {
                DashStyle = System.Drawing.Drawing2D.DashStyle.Dot
            };
            e.Graphics.DrawLine(rule, 0, heading.Height - 2, heading.Width, heading.Height - 2);
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(heading, 0, layout.RowCount++);
        return heading;
    }

    protected void AddRow(TableLayoutPanel layout, Control control)
    {
        UiLayout.AddRow(layout, control);
    }
}
