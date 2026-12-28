using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PLAShinyWarper.Core;

namespace PLAShinyWarper.UI;

public enum MapMarkerKind
{
    Regular,
    StaticAlpha,
    Legend,
    Outbreak,
    MMO,
    Distortion,
    Tree,
    Crystal,
    Shiny,
    ShinyAlpha,
}

public sealed class MapMarker
{
    public Vector3 Position { get; init; }
    public string Label { get; init; } = "";
    public string Detail { get; init; } = "";
    public MapMarkerKind Kind { get; init; }
    public ushort Species { get; init; }
    public object? Tag { get; init; }
}

public sealed class HisuiMapControl : Control
{
    private const float WorldSize = 1024f;
    private List<MapMarker> _markers = [];
    private Vector3? _playerPos;
    private HisuiArea _area = HisuiArea.ObsidianFieldlands;
    private Bitmap? _bgImage;
    private MapMarker? _hovered;
    private MapMarker? _selected;

    private float _zoom = 1.0f;
    private PointF _pan = PointF.Empty;
    private bool _dragging;
    private Point _dragStart;
    private PointF _panStart;

    private readonly ToolTip _toolTip = new() { AutoPopDelay = 8000, InitialDelay = 120, ReshowDelay = 60 };
    private readonly ContextMenuStrip _menu = new();
    private readonly ToolStripMenuItem _tpHereItem;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool CanTeleport { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowRegular { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowAlphas { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowOutbreaks { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowDistortions { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowTrees { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowShinies { get; set; } = true;

    public event Action<MapMarker>? MarkerSelected;
    public event Action<Vector3>? TeleportRequested;

    public HisuiMapControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.FromArgb(20, 24, 33);
        ForeColor = Color.Gainsboro;
        Cursor = Cursors.Cross;

        _tpHereItem = new ToolStripMenuItem("Teleport Here");
        _tpHereItem.Click += (_, _) =>
        {
            if (!CanTeleport)
                return;
            if (_selected is not null)
                TeleportRequested?.Invoke(_selected.Position);
            else if (_lastRightClickWorld.HasValue)
                TeleportRequested?.Invoke(_lastRightClickWorld.Value);
        };
        var resetView = new ToolStripMenuItem("Reset Zoom / Pan");
        resetView.Click += (_, _) => ResetView();
        _menu.Items.Add(_tpHereItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(resetView);
        _menu.Opening += (_, _) =>
        {
            _tpHereItem.Enabled = CanTeleport;
            _tpHereItem.Text = CanTeleport ? "Teleport Here" : "Teleport Here (Not Connected)";
        };
        ContextMenuStrip = _menu;
    }

    private Vector3? _lastRightClickWorld;

    public void SetArea(HisuiArea area)
    {
        _area = area;
        _bgImage?.Dispose();
        _bgImage = null;
        string pngPath = Path.Combine(SpriteHelper.MapsRoot, $"{PLAOffsets.GetAreaMapKey(area)}.png");
        if (File.Exists(pngPath))
        {
            try
            {
                using var fs = new FileStream(pngPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var img = Image.FromStream(fs);
                _bgImage = new Bitmap(img);
            }
            catch { }
        }
        Invalidate();
    }

    public void SetMarkers(IEnumerable<MapMarker> markers)
    {
        _markers = markers.ToList();
        Invalidate();
    }

    public void SetPlayerPosition(Vector3? pos)
    {
        _playerPos = pos;
        Invalidate();
    }

    public void SelectMarkerByTag(object? tag)
    {
        _selected = tag is null ? null : _markers.FirstOrDefault(m => ReferenceEquals(m.Tag, tag));
        Invalidate();
    }

    public void ResetView()
    {
        _zoom = 1.0f;
        _pan = PointF.Empty;
        Invalidate();
    }

    private float GetBaseSide() => Math.Max(64f, Math.Min(Width, Height) - 8f);

    private void ClampPan()
    {
        float side = GetBaseSide() * _zoom;
        float maxPanX = Math.Max(0f, (side - (Width - 8f)) / 2f);
        float maxPanY = Math.Max(0f, (side - (Height - 8f)) / 2f);
        _pan = new PointF(
            Math.Clamp(_pan.X, -maxPanX, maxPanX),
            Math.Clamp(_pan.Y, -maxPanY, maxPanY));
    }

    private RectangleF GetMapRect()
    {
        float side = GetBaseSide() * _zoom;
        float x = (Width - side) / 2f + _pan.X;
        float y = (Height - side) / 2f + _pan.Y;
        return new RectangleF(x, y, side, side);
    }

    private PointF WorldToScreen(Vector3 world, RectangleF rect)
    {
        float nx = Math.Clamp(world.x / WorldSize, -0.05f, 1.05f);
        float nz = Math.Clamp(world.z / WorldSize, -0.05f, 1.05f);
        return new PointF(rect.X + nx * rect.Width, rect.Y + nz * rect.Height);
    }

    private Vector3 ScreenToWorld(Point p, RectangleF rect)
    {
        float wx = (p.X - rect.X) / rect.Width * WorldSize;
        float wz = (p.Y - rect.Y) / rect.Height * WorldSize;
        float wy = _playerPos?.y ?? PLAOffsets.GetDefaultCampCoords(_area).y;
        return new Vector3(Math.Clamp(wx, 0f, WorldSize), wy, Math.Clamp(wz, 0f, WorldSize));
    }

    private bool IsVisible(MapMarker m) => m.Kind switch
    {
        MapMarkerKind.Shiny or MapMarkerKind.ShinyAlpha => ShowShinies,
        MapMarkerKind.StaticAlpha or MapMarkerKind.Legend => ShowAlphas,
        MapMarkerKind.Outbreak or MapMarkerKind.MMO => ShowOutbreaks,
        MapMarkerKind.Distortion => ShowDistortions,
        MapMarkerKind.Tree or MapMarkerKind.Crystal => ShowTrees,
        _ => ShowRegular,
    };

    private static int GetDrawPriority(MapMarkerKind kind) => kind switch
    {
        MapMarkerKind.Regular => 0,
        MapMarkerKind.Tree => 1,
        MapMarkerKind.Crystal => 1,
        MapMarkerKind.Outbreak => 2,
        MapMarkerKind.MMO => 3,
        MapMarkerKind.Distortion => 4,
        MapMarkerKind.StaticAlpha => 5,
        MapMarkerKind.Legend => 6,
        MapMarkerKind.Shiny => 7,
        MapMarkerKind.ShinyAlpha => 8,
        _ => 0,
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        var rect = GetMapRect();

        // Map background
        using (var bgBrush = new LinearGradientBrush(rect, GetAreaTopColor(_area), GetAreaBottomColor(_area), 45f))
            g.FillRectangle(bgBrush, rect);

        if (_bgImage is not null)
            g.DrawImage(_bgImage, rect);

        // Cartographic grid
        using (var minorPen = new Pen(Color.FromArgb(26, 200, 220, 255), 1f))
        using (var majorPen = new Pen(Color.FromArgb(55, 200, 220, 255), 1f))
        {
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                var pen = (i % 4 == 0) ? majorPen : minorPen;
                float gx = rect.X + t * rect.Width;
                float gy = rect.Y + t * rect.Height;
                g.DrawLine(pen, gx, rect.Y, gx, rect.Bottom);
                g.DrawLine(pen, rect.X, gy, rect.Right, gy);
            }
        }

        using (var borderPen = new Pen(Color.FromArgb(120, 140, 175, 220), 1.5f))
            g.DrawRectangle(borderPen, rect.X, rect.Y, rect.Width, rect.Height);

        // Area header watermark
        using (var areaFont = new Font("Segoe UI", 10f, FontStyle.Bold))
        using (var areaBrush = new SolidBrush(Color.FromArgb(180, 225, 235, 250)))
        {
            g.DrawString(PLAOffsets.GetAreaDisplayName(_area), areaFont, areaBrush, 10, 8);
        }

        // Markers sorted by priority so shinies always render on top
        foreach (var m in _markers.Where(IsVisible).OrderBy(m => GetDrawPriority(m.Kind)))
        {
            var pt = WorldToScreen(m.Position, rect);
            bool selected = ReferenceEquals(m, _selected);
            bool hovered = ReferenceEquals(m, _hovered);
            DrawMarker(g, m, pt, selected, hovered);
        }

        // Player arrow / marker
        if (_playerPos.HasValue)
        {
            var pt = WorldToScreen(_playerPos.Value, rect);
            var playerIcon = SpriteHelper.LoadMapIcon("player");
            if (playerIcon is not null)
            {
                g.DrawImage(playerIcon, pt.X - 10, pt.Y - 10, 20, 20);
            }
            else
            {
                using var fill = new SolidBrush(Color.FromArgb(240, 56, 189, 248));
                using var ring = new Pen(Color.White, 2f);
                g.FillEllipse(fill, pt.X - 6, pt.Y - 6, 12, 12);
                g.DrawEllipse(ring, pt.X - 6, pt.Y - 6, 12, 12);
            }
        }

        // Legend bar bottom-left
        DrawLegend(g);
    }

    private void DrawMarker(Graphics g, MapMarker m, PointF pt, bool selected, bool hovered)
    {
        float r = m.Kind switch
        {
            MapMarkerKind.ShinyAlpha => 9.5f,
            MapMarkerKind.Shiny => 8.5f,
            MapMarkerKind.Legend => 7.5f,
            MapMarkerKind.StaticAlpha => 6.5f,
            MapMarkerKind.MMO => 7.0f,
            MapMarkerKind.Outbreak => 6.5f,
            MapMarkerKind.Distortion => 8.0f,
            MapMarkerKind.Tree => 5.5f,
            MapMarkerKind.Crystal => 5.5f,
            _ => 3.8f,
        };
        if (hovered) r += 2f;

        if (m.Kind is MapMarkerKind.Shiny or MapMarkerKind.ShinyAlpha)
        {
            using var glow = new SolidBrush(Color.FromArgb(85, 255, 215, 0));
            g.FillEllipse(glow, pt.X - r * 1.8f, pt.Y - r * 1.8f, r * 3.6f, r * 3.6f);
        }

        if (selected)
        {
            using var selPen = new Pen(Color.Cyan, 2.2f);
            g.DrawEllipse(selPen, pt.X - r - 3.5f, pt.Y - r - 3.5f, (r + 3.5f) * 2f, (r + 3.5f) * 2f);
        }

        Color fillColor = m.Kind switch
        {
            MapMarkerKind.ShinyAlpha => Color.FromArgb(255, 255, 110, 64),
            MapMarkerKind.Shiny => Color.FromArgb(255, 255, 215, 0),
            MapMarkerKind.Legend => Color.FromArgb(240, 192, 132, 252),
            MapMarkerKind.StaticAlpha => Color.FromArgb(235, 239, 68, 68),
            MapMarkerKind.MMO => Color.FromArgb(235, 59, 130, 246),
            MapMarkerKind.Outbreak => Color.FromArgb(235, 34, 197, 94),
            MapMarkerKind.Distortion => Color.FromArgb(215, 168, 85, 247),
            MapMarkerKind.Tree => Color.FromArgb(230, 16, 185, 129),
            MapMarkerKind.Crystal => Color.FromArgb(230, 34, 211, 238),
            _ => Color.FromArgb(145, 148, 163, 184),
        };

        using var fill = new SolidBrush(fillColor);
        using var stroke = new Pen(m.Kind is MapMarkerKind.Shiny or MapMarkerKind.ShinyAlpha ? Color.Black : Color.FromArgb(190, 15, 23, 42), 1.3f);
        g.FillEllipse(fill, pt.X - r, pt.Y - r, r * 2f, r * 2f);
        g.DrawEllipse(stroke, pt.X - r, pt.Y - r, r * 2f, r * 2f);

        if (m.Kind is MapMarkerKind.Shiny or MapMarkerKind.ShinyAlpha)
        {
            using var font = new Font("Segoe UI Symbol", 8f, FontStyle.Bold);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("★", font, Brushes.Black, new RectangleF(pt.X - r, pt.Y - r + 0.5f, r * 2f, r * 2f), sf);
        }
        else if (m.Kind is MapMarkerKind.StaticAlpha)
        {
            using var font = new Font("Segoe UI", 6.5f, FontStyle.Bold);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("α", font, Brushes.White, new RectangleF(pt.X - r, pt.Y - r, r * 2f, r * 2f), sf);
        }
    }

    private void DrawLegend(Graphics g)
    {
        var items = new (string Label, Color Color)[]
        {
            ("Player", Color.FromArgb(56, 189, 248)),
            ("Shiny", Color.FromArgb(255, 215, 0)),
            ("Shalpha", Color.FromArgb(255, 110, 64)),
            ("Alpha", Color.FromArgb(239, 68, 68)),
            ("Legend", Color.FromArgb(192, 132, 252)),
            ("MO/MMO", Color.FromArgb(59, 130, 246)),
            ("Distortion", Color.FromArgb(168, 85, 247)),
            ("Tree", Color.FromArgb(16, 185, 129)),
            ("Ore", Color.FromArgb(34, 211, 238)),
        };

        using var font = new Font("Segoe UI", 7.5f, FontStyle.Regular);
        float maxRight = Math.Max(80f, Width - 10f);
        int rows = 1;
        float testX = 10f;
        var itemWidths = new float[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            float w = g.MeasureString(items[i].Label, font).Width + 24f;
            itemWidths[i] = w;
            if (testX > 10f && testX + w > maxRight)
            {
                rows++;
                testX = 10f;
            }
            testX += w;
        }

        int barHeight = rows > 1 ? 42 : 24;
        float barTop = Height - barHeight - 4f;
        using var bg = new SolidBrush(Color.FromArgb(170, 15, 20, 28));
        g.FillRectangle(bg, 4, barTop, Width - 8, barHeight);

        float x = 10f;
        float y = barTop + 4f;
        for (int i = 0; i < items.Length; i++)
        {
            if (x > 10f && x + itemWidths[i] > maxRight)
            {
                x = 10f;
                y += 18f;
            }
            var (label, color) = items[i];
            using var b = new SolidBrush(color);
            g.FillEllipse(b, x, y + 3, 9, 9);
            g.DrawString(label, font, Brushes.Gainsboro, x + 12, y);
            x += itemWidths[i];
        }
    }

    private static Color GetAreaTopColor(HisuiArea area) => area switch
    {
        HisuiArea.ObsidianFieldlands => Color.FromArgb(30, 52, 46),
        HisuiArea.CrimsonMirelands => Color.FromArgb(56, 36, 40),
        HisuiArea.CobaltCoastlands => Color.FromArgb(24, 52, 68),
        HisuiArea.CoronetHighlands => Color.FromArgb(46, 42, 58),
        HisuiArea.AlabasterIcelands => Color.FromArgb(38, 52, 68),
        _ => Color.FromArgb(30, 36, 48),
    };

    private static Color GetAreaBottomColor(HisuiArea area) => area switch
    {
        HisuiArea.ObsidianFieldlands => Color.FromArgb(20, 34, 34),
        HisuiArea.CrimsonMirelands => Color.FromArgb(34, 24, 30),
        HisuiArea.CobaltCoastlands => Color.FromArgb(18, 34, 50),
        HisuiArea.CoronetHighlands => Color.FromArgb(28, 26, 38),
        HisuiArea.AlabasterIcelands => Color.FromArgb(28, 38, 52),
        _ => Color.FromArgb(18, 22, 32),
    };

    private MapMarker? HitTest(Point p)
    {
        var rect = GetMapRect();
        MapMarker? best = null;
        float bestDist = 14f;
        foreach (var m in _markers.Where(IsVisible).OrderByDescending(m => GetDrawPriority(m.Kind)))
        {
            var pt = WorldToScreen(m.Position, rect);
            float dx = p.X - pt.X, dy = p.Y - pt.Y;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = m;
                if (GetDrawPriority(m.Kind) >= 6)
                    break;
            }
        }
        return best;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ClampPan();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var oldRect = GetMapRect();
        float u = oldRect.Width > 0 ? (e.X - oldRect.X) / oldRect.Width : 0.5f;
        float v = oldRect.Height > 0 ? (e.Y - oldRect.Y) / oldRect.Height : 0.5f;

        float factor = e.Delta > 0 ? 1.15f : 1f / 1.15f;
        float newZoom = Math.Clamp(_zoom * factor, 1.0f, 8.0f);
        if (MathF.Abs(newZoom - _zoom) < 1e-5f)
            return;

        _zoom = newZoom;
        float newSide = GetBaseSide() * _zoom;
        float newX = e.X - u * newSide;
        float newY = e.Y - v * newSide;
        _pan = new PointF(newX - (Width - newSide) / 2f, newY - (Height - newSide) / 2f);
        ClampPan();

        if (e is HandledMouseEventArgs hme)
            hme.Handled = true;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!Focused && CanFocus)
            Focus();
        var rect = GetMapRect();
        if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && ModifierKeys.HasFlag(Keys.Space)))
        {
            _dragging = true;
            _dragStart = e.Location;
            _panStart = _pan;
            Cursor = Cursors.SizeAll;
            return;
        }

        var hit = HitTest(e.Location);
        if (e.Button == MouseButtons.Right)
        {
            _selected = hit;
            _lastRightClickWorld = ScreenToWorld(e.Location, rect);
            if (hit is not null) MarkerSelected?.Invoke(hit);
            Invalidate();
            return;
        }

        if (e.Button == MouseButtons.Left)
        {
            if (hit is not null)
            {
                _selected = hit;
                MarkerSelected?.Invoke(hit);
                Invalidate();
            }
            else
            {
                _dragging = true;
                _dragStart = e.Location;
                _panStart = _pan;
                Cursor = Cursors.SizeAll;
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging)
        {
            _pan = new PointF(_panStart.X + (e.X - _dragStart.X), _panStart.Y + (e.Y - _dragStart.Y));
            ClampPan();
            Invalidate();
            return;
        }

        var hit = HitTest(e.Location);
        if (!ReferenceEquals(hit, _hovered))
        {
            _hovered = hit;
            if (hit is not null)
                _toolTip.Show($"{hit.Label}\n{hit.Detail}\n{hit.Position.ToDisplayString()}", this, e.X + 14, e.Y + 14);
            else
                _toolTip.Hide(this);
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragging)
        {
            _dragging = false;
            Cursor = Cursors.Cross;
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left)
            return;
        var hit = HitTest(e.Location);
        if (hit is not null)
        {
            _selected = hit;
            MarkerSelected?.Invoke(hit);
            if (CanTeleport)
                TeleportRequested?.Invoke(hit.Position);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _bgImage?.Dispose();
            _toolTip.Dispose();
            _menu.Dispose();
        }
        base.Dispose(disposing);
    }
}
