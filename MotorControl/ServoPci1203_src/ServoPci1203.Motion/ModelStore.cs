using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace ServoPci1203.Motion;

public sealed class ModelStore
{
	public const string FileExtension = ".model.xml";

	private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(MotionModel));

	public string Directory { get; private set; }

	public ModelStore(string directory)
	{
		if (string.IsNullOrEmpty(directory))
		{
			throw new ArgumentException("Model directory must not be empty", "directory");
		}
		Directory = directory;
	}

	public static string ResolveDefaultDirectory()
	{
		string text = ConfigurationManager.AppSettings["ModelDirectory"];
		if (!string.IsNullOrEmpty(text) && text.Trim().Length > 0)
		{
			return text.Trim();
		}
		string text2 = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Path.Combine("ProgramData", "Model"));
		if (System.IO.Directory.Exists(text2))
		{
			return text2;
		}
		return "D:\\Program Files\\PCI1203 SV630N\\ProgramData\\Model";
	}

	public void EnsureDirectory()
	{
		if (System.IO.Directory.Exists(Directory))
		{
			return;
		}
		try
		{
			System.IO.Directory.CreateDirectory(Directory);
		}
		catch (UnauthorizedAccessException innerException)
		{
			throw new IOException("Cannot create the model folder (access denied): " + Directory + "\nTry running the program as administrator, or move the folder elsewhere", innerException);
		}
	}

	public List<string> ListNames()
	{
		List<string> list = new List<string>();
		if (!System.IO.Directory.Exists(Directory))
		{
			return list;
		}
		string[] files = System.IO.Directory.GetFiles(Directory, "*.model.xml");
		for (int i = 0; i < files.Length; i++)
		{
			string fileName = Path.GetFileName(files[i]);
			list.Add(fileName.Substring(0, fileName.Length - ".model.xml".Length));
		}
		list.Sort(StringComparer.CurrentCultureIgnoreCase);
		return list;
	}

	public string PathFor(string modelName)
	{
		char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
		for (int i = 0; i < invalidFileNameChars.Length; i++)
		{
			char value = invalidFileNameChars[i];
			if (modelName.IndexOf(value) >= 0)
			{
				throw new ArgumentException("The model name contains a character that is not valid in a file name: " + value);
			}
		}
		return Path.Combine(Directory, modelName + ".model.xml");
	}

	public bool Exists(string modelName)
	{
		return File.Exists(PathFor(modelName));
	}

	public MotionModel Load(string modelName)
	{
		using StreamReader textReader = new StreamReader(PathFor(modelName), Encoding.UTF8);
		MotionModel motionModel = (MotionModel)Serializer.Deserialize(textReader);
		motionModel.Name = modelName;
		return motionModel;
	}

	public void Save(MotionModel model)
	{
		if (model == null)
		{
			throw new ArgumentNullException("model");
		}
		EnsureDirectory();
		string text = PathFor(model.Name);
		string text2 = text + ".tmp";
		XmlWriterSettings settings = new XmlWriterSettings
		{
			Indent = true,
			IndentChars = "  ",
			Encoding = Encoding.UTF8
		};
		using (XmlWriter xmlWriter = XmlWriter.Create(text2, settings))
		{
			Serializer.Serialize(xmlWriter, model);
		}
		if (File.Exists(text))
		{
			File.Delete(text);
		}
		File.Move(text2, text);
	}

	public void Delete(string modelName)
	{
		string path = PathFor(modelName);
		if (File.Exists(path))
		{
			File.Delete(path);
		}
	}
}
