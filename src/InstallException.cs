using System;

namespace BextInstaller;

/// <summary>A problem the user can read and act on. Its message is shown as it is, without a stack trace.</summary>
public class InstallException : Exception
{
    public InstallException(string message, Exception cause = null) : base(message, cause)
    {
    }
}
