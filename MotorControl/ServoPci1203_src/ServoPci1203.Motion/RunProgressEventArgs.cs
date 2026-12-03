using System;

namespace ServoPci1203.Motion;

public sealed class RunProgressEventArgs : EventArgs
{
	public int Loop;

	public int TotalLoops;

	public int StepIndex;

	public int TotalSteps;

	public string Message;
}
