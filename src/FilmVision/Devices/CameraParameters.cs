using System.Globalization;
using System.Xml.Linq;

namespace FilmVision.Devices;

/// <summary>One parameter of the camera as the Camera Parameters window lists it.</summary>
public sealed record CameraParameter(string Category, string Name, string Kind, string Access, string Level,
                                     string Value, string Range, string Description);

/// <summary>
/// Every parameter the connected camera really has, read from its own GenICam description (the tree MVS shows):
/// grouped by category, each with its access (RW / RO / WO / NA), current value and range or options, the
/// name MVS gives it and its tooltip. For finding what can be set on this model without guessing from the family.
/// </summary>
public static class CameraParameters
{
    public static List<CameraParameter> Read(LineScanCamera cam)
    {
        if (!cam.IsConnected) throw new InvalidOperationException("Camera is not connected");
        if (!cam.TryGetGenICamXml(out string xml) || string.IsNullOrWhiteSpace(xml))
            throw new InvalidOperationException("The camera did not give its GenICam description");

        XDocument doc = XDocument.Parse(xml);
        // every node of the description by its Name: features and categories alike
        var nodes = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (XElement e in doc.Descendants())
        {
            string? name = (string?)e.Attribute("Name");
            if (name != null && e.Name.LocalName != "EnumEntry") nodes.TryAdd(name, e);
        }

        var list = new List<CameraParameter>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (nodes.ContainsKey("Root")) Walk(cam, nodes, "Root", "", list, seen);
        else foreach (XElement e in nodes.Values.Where(n => n.Name.LocalName == "Category").ToList())
            Walk(cam, nodes, (string)e.Attribute("Name")!, "", list, seen);
        return list;
    }

    /// <summary>A category's features in order; a category inside it is walked under "Parent / Child".</summary>
    private static void Walk(LineScanCamera cam, Dictionary<string, XElement> nodes, string name, string parent,
                             List<CameraParameter> list, HashSet<string> seen)
    {
        if (!seen.Add(name) || !nodes.TryGetValue(name, out XElement? category)) return;
        string title = name == "Root" ? "" : Child(category, "DisplayName") ?? name;
        string path = parent.Length == 0 ? title : title.Length == 0 ? parent : parent + " / " + title;
        foreach (XElement feature in category.Elements().Where(e => e.Name.LocalName == "pFeature"))
        {
            string child = feature.Value.Trim();
            if (!nodes.TryGetValue(child, out XElement? node)) continue;
            if (node.Name.LocalName == "Category") Walk(cam, nodes, child, path, list, seen);
            else if (seen.Add(child)) list.Add(Describe(cam, path.Length == 0 ? "Other" : path, child, node));
        }
    }

    private static CameraParameter Describe(LineScanCamera cam, string category, string name, XElement node)
    {
        string kind = Kind(node.Name.LocalName);
        string access = cam.TryGetNodeAccess(name, out string a) ? a : "?";
        string level = Child(node, "Visibility") ?? "Beginner";
        string value = "", range = "";
        bool readable = access is "RW" or "RO";
        CultureInfo inv = CultureInfo.InvariantCulture;
        switch (kind)
        {
            case "int" when readable && cam.TryGetInt(name, out long v, out long min, out long max, out long inc):
                value = v.ToString(inv);
                range = $"{min.ToString(inv)} .. {max.ToString(inv)}" + (inc > 1 ? $" step {inc.ToString(inv)}" : "");
                break;
            case "float" when readable && cam.TryGetFloat(name, out float f, out float fmin, out float fmax):
                value = f.ToString("0.####", inv);
                range = $"{fmin.ToString("0.####", inv)} .. {fmax.ToString("0.####", inv)}";
                break;
            case "bool" when readable && cam.TryGetBool(name, out bool b):
                value = b ? "true" : "false";
                break;
            case "enum" when readable && cam.TryGetEnum(name, out string current, out List<string> entries):
                value = current;
                range = string.Join(" | ", entries);
                break;
            case "string" when readable && cam.TryGetString(name, out string s):
                value = s;
                break;
            case "command":
                value = "(command)";
                break;
        }

        string shown = Child(node, "DisplayName") ?? "";
        string tip = Child(node, "ToolTip") ?? Child(node, "Description") ?? "";
        string description = shown.Length > 0 && tip.Length > 0 && !tip.StartsWith(shown, StringComparison.OrdinalIgnoreCase)
            ? $"{shown}: {tip}" : tip.Length > 0 ? tip : shown;
        return new CameraParameter(category, name, kind, access, level, value, range, description);
    }

    private static string Kind(string element) => element switch
    {
        "Integer" or "IntReg" or "MaskedIntReg" or "IntConverter" or "IntSwissKnife" or "StructEntry" => "int",
        "Float" or "FloatReg" or "Converter" or "SwissKnife" => "float",
        "Enumeration" => "enum",
        "Boolean" => "bool",
        "Command" => "command",
        "String" or "StringReg" => "string",
        "Register" => "register",
        _ => element
    };

    private static string? Child(XElement e, string name)
    {
        string? v = e.Elements().FirstOrDefault(c => c.Name.LocalName == name)?.Value;
        return string.IsNullOrWhiteSpace(v) ? null : string.Join(" ", v.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
