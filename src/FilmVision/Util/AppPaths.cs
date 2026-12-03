// The settings and log folders stay with FilmVision.Core.
#nullable disable
using System;
using System.IO;

namespace FilmVision.Util
{
    /// <summary>
    /// Folders of the inspection part. Every path is built from the folder the executable sits in,
    /// so the release folder can be copied to another PC without editing anything.
    /// </summary>
    public static class AppPaths
    {
        public static string BaseDirectory
        {
            get { return Path.GetFullPath(AppContext.BaseDirectory); }
        }

        public static string ModelDirectory { get { return Ensure(Path.Combine(BaseDirectory, "Models")); } }
        public static string ResultDirectory { get { return Ensure(Path.Combine(BaseDirectory, "Results")); } }
        public static string ImageDirectory { get { return Ensure(Path.Combine(BaseDirectory, "Images")); } }

        /// <summary>
        /// The model's JSON, in the model's own folder with its pictures (Models\&lt;name&gt;\model.json), so one model is
        /// one folder to copy, move, rename or delete. Not created.
        /// </summary>
        public static string ModelFile(string modelName)
        {
            return Path.Combine(ModelDirectory, MakeSafe(modelName), "model.json");
        }

        /// <summary>Where a model saved before 1.3.0 kept its JSON: beside its folder. Read while ModelFile is not there; Save moves it.</summary>
        public static string OldModelFile(string modelName)
        {
            return Path.Combine(ModelDirectory, MakeSafe(modelName) + ".filmmodel.json");
        }

        /// <summary>A folder of its own for everything that belongs to one model: its JSON, golden, regions, films.</summary>
        public static string ModelFolder(string modelName)
        {
            return Ensure(Path.Combine(ModelDirectory, MakeSafe(modelName)));
        }

        public static string SettingsDirectory { get { return Ensure(Path.Combine(BaseDirectory, "Settings")); } }

        /// <summary>The motion models of the servo system (&lt;name&gt;.model.xml, the files ServoPci1203 reads too).</summary>
        public static string ServoModelDirectory { get { return Ensure(Path.Combine(BaseDirectory, "ServoModels")); } }

        /// <summary>
        /// A DINOv2 model for telling which regions look alike (dinov2_small.onnx, dinov2_base.onnx), in &lt;exe&gt;\Onnx.
        /// Not created: a missing file only means that model is not offered.
        /// </summary>
        public static string OnnxModel(string fileName)
        {
            return Path.Combine(BaseDirectory, "Onnx", fileName);
        }

        /// <summary>
        /// The golden picture of a model: the taught film at full resolution, which every inspected film is
        /// aligned to and compared against. It is the model's real data, not a thumbnail, so it is written
        /// as a lossless PNG beside the model JSON.
        /// </summary>
        public static string GoldenImage(string modelName)
        {
            return Path.Combine(ModelFolder(modelName), "golden.png");
        }

        /// <summary>
        /// How often each pixel was ink over the taught films, 0..255 (0 = never, 255 = always). The band
        /// between the two is the print's own spread and is what the inspection tolerates.
        /// </summary>
        public static string GoldenInkImage(string modelName)
        {
            return Path.Combine(ModelFolder(modelName), "golden_ink.png");
        }

        /// <summary>
        /// The regions as shapes: a 16-bit picture the size of the golden, each pixel the number of the region
        /// that owns it, 0 where none does.
        /// </summary>
        public static string RegionMapImage(string modelName)
        {
            return Path.Combine(ModelFolder(modelName), "regions.png");
        }

        /// <summary>The folder of a model's further taught films, each aligned to the golden.</summary>
        public static string FilmFolder(string modelName)
        {
            return Ensure(Path.Combine(ModelFolder(modelName), "films"));
        }

        /// <summary>Film <paramref name="number"/> (2, 3...) taught into a model, aligned to its golden: films\film_02.png.</summary>
        public static string FilmImage(string modelName, int number)
        {
            return Path.Combine(FilmFolder(modelName), "film_" + number.ToString("00") + ".png");
        }

        public static string ResultCsvForToday()
        {
            string folder = Ensure(Path.Combine(ResultDirectory, DateTime.Now.ToString("yyyyMMdd")));
            return Path.Combine(folder, "inspection_log.csv");
        }

        public static string ImageFolderForToday()
        {
            return Ensure(Path.Combine(ImageDirectory, DateTime.Now.ToString("yyyyMMdd")));
        }

        public static string MakeSafe(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Unnamed";
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Trim();
        }

        private static string Ensure(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
            return path;
        }
    }
}
