using System;
using System.Text;
using Advantech.Motion;

namespace ServoPci1203.Motion;

public class MotionException : Exception
{
	public uint Code { get; private set; }

	public string Operation { get; private set; }

	public MotionException(uint code, string operation)
		: base(Describe(code, operation))
	{
		Code = code;
		Operation = operation;
	}

	public static string CodeText(uint code)
	{
		StringBuilder stringBuilder = new StringBuilder(256);
		string text = (Advantech.Motion.Motion.mAcm_GetErrorMessage(code, stringBuilder, (uint)stringBuilder.Capacity) ? stringBuilder.ToString().Trim() : string.Empty);
		if (text.Length == 0)
		{
			if (Enum.IsDefined(typeof(ErrorCode), code))
			{
				ErrorCode errorCode = (ErrorCode)code;
				text = errorCode.ToString();
			}
			else
			{
				text = "(no description from driver)";
			}
		}
		return text;
	}

	private static string Describe(uint code, string operation)
	{
		return string.Format("{0} failed — error 0x{1:X8} ({1}) : {2}", operation, code, CodeText(code));
	}
}
