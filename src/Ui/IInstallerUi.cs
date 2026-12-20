using System.Threading;

namespace BextInstaller;

/// <summary>What the installer needs from the window or the command line.</summary>
public interface IInstallerUi
{
    CancellationToken Cancellation { get; }

    /// <summary>Adds a line to the log.</summary>
    void Log(string line);

    /// <summary>Shows what is being done now. The fraction runs from 0 to 1; null means the length is not known.</summary>
    void ShowProgress(string activity, double? fraction = null);
}
