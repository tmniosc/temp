using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace FilmVision.Motion;

public enum MoveMode { Absolute, Relative }

/// <summary>One axis' move inside a step, in the axis' user units (mm, mm/s, mm/s2 once calibrated).</summary>
public sealed class AxisMove
{
    [XmlAttribute("slaveId")] public int SlaveId { get; set; }
    [XmlAttribute("mode")] public MoveMode Mode { get; set; } = MoveMode.Absolute;
    [XmlAttribute("target")] public double Target { get; set; }
    [XmlAttribute("vel")] public double Vel { get; set; } = 1;
    [XmlAttribute("acc")] public double Acc { get; set; } = 10;
    [XmlAttribute("dec")] public double Dec { get; set; } = 10;

    public AxisMove Clone() => (AxisMove)MemberwiseClone();

    public override string ToString() =>
        string.Format(CultureInfo.InvariantCulture, "Slave {0}  {1}  {2}  @ {3}", SlaveId, Mode, Target, Vel);
}

/// <summary>A step: its moves start together, the next step waits for all of them, then <see cref="DwellMs"/>.</summary>
public sealed class ModelStep
{
    [XmlAttribute("name")] public string Name { get; set; } = "";
    [XmlAttribute("dwellMs")] public int DwellMs { get; set; }

    [XmlArray("Moves"), XmlArrayItem("Move")]
    public List<AxisMove> Moves { get; set; } = new();

    public ModelStep Clone() => new() { Name = Name, DwellMs = DwellMs, Moves = Moves.Select(m => m.Clone()).ToList() };
}

/// <summary>
/// A motion model: steps run top to bottom, <see cref="LoopCount"/> times. Saved as &lt;name&gt;.model.xml, the same
/// file ServoPci1203 reads and writes, so a model moves between the two programs as it is.
/// </summary>
[XmlRoot("Model")]
public sealed class MotionModel
{
    [XmlAttribute("name")] public string Name { get; set; } = "";
    [XmlAttribute("homeBeforeStart")] public bool HomeBeforeStart { get; set; }
    [XmlAttribute("loopCount")] public int LoopCount { get; set; } = 1;

    [XmlArray("Steps"), XmlArrayItem("Step")]
    public List<ModelStep> Steps { get; set; } = new();

    public MotionModel Clone() => new()
    {
        Name = Name,
        HomeBeforeStart = HomeBeforeStart,
        LoopCount = LoopCount,
        Steps = Steps.Select(s => s.Clone()).ToList()
    };

    public List<int> UsedSlaveIds() =>
        Steps.SelectMany(s => s.Moves).Select(m => m.SlaveId).Distinct().OrderBy(id => id).ToList();

    /// <summary>What is wrong with the model, one line each; empty when it can be saved and run.</summary>
    public List<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(Name)) errors.Add("The model has no name");
        if (LoopCount < 1) errors.Add("Loop count must be at least 1");
        if (Steps.Count == 0) errors.Add("The model has no steps");
        for (int i = 0; i < Steps.Count; i++)
        {
            ModelStep step = Steps[i];
            string at = "Step " + (i + 1);
            if (step.DwellMs < 0) errors.Add(at + ": dwell time cannot be negative");
            if (step.Moves.Count == 0)
            {
                errors.Add(at + ": has no moves");
                continue;
            }
            var seen = new HashSet<int>();
            foreach (AxisMove move in step.Moves)
            {
                if (!seen.Add(move.SlaveId)) errors.Add($"{at}: duplicate move for slave {move.SlaveId} - one move per axis per step");
                if (move.Vel <= 0) errors.Add($"{at} (slave {move.SlaveId}): velocity must be greater than 0");
                if (move.Acc <= 0 || move.Dec <= 0) errors.Add($"{at} (slave {move.SlaveId}): acc and dec must be greater than 0");
            }
        }
        return errors;
    }
}

/// <summary>The motion models, one &lt;name&gt;.model.xml each, in &lt;exe&gt;\ServoModels.</summary>
public sealed class MotionModelStore
{
    public const string FileExtension = ".model.xml";
    private static readonly XmlSerializer Serializer = new(typeof(MotionModel));

    public MotionModelStore(string directory)
    {
        Directory = directory;
    }

    public string Directory { get; }

    public List<string> ListNames()
    {
        if (!System.IO.Directory.Exists(Directory)) return new List<string>();
        return System.IO.Directory.GetFiles(Directory, "*" + FileExtension)
            .Select(f => Path.GetFileName(f)[..^FileExtension.Length])
            .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public string PathFor(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            if (name.Contains(c)) throw new ArgumentException("The model name contains a character that is not valid in a file name: " + c);
        }
        return Path.Combine(Directory, name + FileExtension);
    }

    public bool Exists(string name) => File.Exists(PathFor(name));

    public MotionModel Load(string name)
    {
        using var reader = new StreamReader(PathFor(name), Encoding.UTF8);
        var model = (MotionModel)Serializer.Deserialize(reader)!;
        model.Name = name;
        return model;
    }

    /// <summary>Written to a .tmp first, so a failed write never leaves half a model.</summary>
    public void Save(MotionModel model)
    {
        System.IO.Directory.CreateDirectory(Directory);
        string path = PathFor(model.Name);
        string tmp = path + ".tmp";
        var settings = new XmlWriterSettings { Indent = true, IndentChars = "  ", Encoding = new UTF8Encoding(true) };
        using (XmlWriter writer = XmlWriter.Create(tmp, settings))
        {
            Serializer.Serialize(writer, model);
        }
        File.Move(tmp, path, overwrite: true);
    }

    public void Delete(string name)
    {
        string path = PathFor(name);
        if (File.Exists(path)) File.Delete(path);
    }
}
