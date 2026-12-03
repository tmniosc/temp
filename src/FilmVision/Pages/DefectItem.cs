using System.Windows.Media;
using FilmVision.Inspection;
using FilmVision.Models;
using OpenCvSharp;

namespace FilmVision.Pages;

/// <summary>One row of the defect list: a thing found at one place, or a region that failed as a whole.</summary>
public sealed class DefectItem
{
    public DefectItem(Defect defect, RoiResult owner)
    {
        RoiId = owner.RoiId;
        Region = defect.RoiName;
        Type = defect.Text;
        Size = defect.SizeMm.ToString("0.00");
        Area = defect.AreaPx.ToString();
        AreaPx = defect.AreaPx;
        CentreX = defect.CentreX;
        CentreY = defect.CentreY;
        Zoom = 4;
        Detail = defect.ToString();
    }

    /// <summary>A region that failed without a blob to point at: no match, faded or heavy print, not found.</summary>
    public DefectItem(RoiResult roi)
    {
        RoiId = roi.RoiId;
        Region = roi.RoiName;
        Type = Defect.TextOf(roi.Code);
        Size = "-";
        Area = "-";
        AreaPx = int.MaxValue;
        CentreX = roi.X + roi.Width / 2;
        CentreY = roi.Y + roi.Height / 2;
        Zoom = 1;
        Detail = roi.Reason.Length > 0 ? $"{roi.RoiName}: {roi.Reason}" : $"{roi.RoiName}: {Type}";
    }

    public string RoiId { get; }
    public string Region { get; }
    public string Type { get; }
    public string Size { get; }
    public string Area { get; }
    public string Where => $"{CentreX}, {CentreY}";

    /// <summary>Where the view goes when the row is picked, in golden pixels, and how close.</summary>
    public int CentreX { get; }
    public int CentreY { get; }
    public double Zoom { get; }

    /// <summary>The one line for the status bar.</summary>
    public string Detail { get; }

    /// <summary>For the order of the list; a whole-region failure sorts ahead of every blob.</summary>
    public int AreaPx { get; }
}

/// <summary>One row of the Model page's regions table: a region window, its group, and its name to edit.</summary>
public sealed class RegionRow
{
    public RegionRow(PrintRoi roi, string? groupName)
    {
        Roi = roi;
        Name = roi.Name;
        GroupText = groupName ?? "";
        Size = $"{roi.Width} × {roi.Height}";
        Scalar c = DefectOverlay.GroupColour(roi.Group);                  // BGR, as on the picture
        var brush = new SolidColorBrush(Color.FromRgb((byte)c.Val2, (byte)c.Val1, (byte)c.Val0));
        brush.Freeze();
        GroupBrush = brush;
    }

    public PrintRoi Roi { get; }

    /// <summary>What the table shows and edits; the page puts it into the region once it is checked.</summary>
    public string Name { get; set; }

    /// <summary>The group's preset, blank for none: what the table shows and picks from.</summary>
    public string GroupText { get; set; }
    public Brush GroupBrush { get; }
    public string Size { get; init; }
    public string Ink => Roi.AreaPx > 0 ? Roi.AreaPx.ToString() : "-";
}

/// <summary>One row of the Model page's groups table (step 3): a group, its name to edit, its regions and preset.</summary>
public sealed class GroupRow
{
    public GroupRow(RoiGroup group, int windows)
    {
        Group = group;
        Id = group.Id;
        Name = group.Name;
        Preset = group.Preset;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Tolerance = group.Limits.TolerancePx.ToString("0.#", inv);
        MinDefect = group.Limits.MinDefectAreaPx.ToString();
        MinThickness = group.Limits.MinDefectThicknessPx.ToString();
        MatchMin = group.Limits.MatchScoreMin.ToString("0.00", inv);
        InkMin = group.Limits.InkRatioMin.ToString("0.00", inv);
        InkMax = group.Limits.InkRatioMax.ToString("0.00", inv);
        Windows = windows;
        Scalar c = DefectOverlay.GroupColour(group.Number);
        var brush = new SolidColorBrush(Color.FromRgb((byte)c.Val2, (byte)c.Val1, (byte)c.Val0));
        brush.Freeze();
        GroupBrush = brush;
    }

    public RoiGroup Group { get; }

    public string Id { get; }

    /// <summary>The preset, the group's alias: what the table shows and edits; the page puts it into the group once it is checked.</summary>
    public string Name { get; set; }

    public int Windows { get; }
    /// <summary>The preset picked in the table; the page gives it to the group (and its regions) once the edit ends.</summary>
    public RoiKind Preset { get; set; }

    /// <summary>How far the print may sit from the golden, px: what the table shows and edits.</summary>
    public string Tolerance { get; set; }

    /// <summary>The smallest defect, px of area; anything smaller is dust.</summary>
    public string MinDefect { get; set; }

    /// <summary>The thinnest defect, px; anything thinner is a one-pixel edge.</summary>
    public string MinThickness { get; set; }

    /// <summary>The smallest match score; below it the region does not look like the golden (NoMatch).</summary>
    public string MatchMin { get; set; }

    /// <summary>The ink ratio range (film ink / golden ink); outside it InkLow / InkHigh.</summary>
    public string InkMin { get; set; }
    public string InkMax { get; set; }
    public Brush GroupBrush { get; }
}

/// <summary>One entry of the legend over the Model page's picture: a colour (none for a line of text) and what it means.</summary>
public sealed record LegendEntry(Brush? Brush, string Text)
{
    public static LegendEntry Of(byte r, byte g, byte b, string text)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return new LegendEntry(brush, text);
    }
}
