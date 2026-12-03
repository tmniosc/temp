using System;

namespace ServoPci1203.Motion;

public sealed class RunFinishedEventArgs : EventArgs
{
	public RunOutcome Outcome;

	public string Message;

	public string TriggerValue;
}
