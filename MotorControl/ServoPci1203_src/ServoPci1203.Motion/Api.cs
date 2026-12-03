namespace ServoPci1203.Motion;

public static class Api
{
	public const uint Success = 0u;

	public static void Check(uint result, string operation)
	{
		if (result != 0)
		{
			throw new MotionException(result, operation);
		}
	}

	public static bool Try(uint result)
	{
		return result == 0;
	}
}
