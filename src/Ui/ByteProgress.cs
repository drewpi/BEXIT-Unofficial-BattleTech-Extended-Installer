using System;

namespace BextInstaller;

/// <summary>Shows how far a download or copy is, and stops it when the user asks for that.</summary>
public class ByteProgress
{
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromMilliseconds(200);

    private readonly IInstallerUi ui;
    private readonly string activity;
    private readonly long totalBytes;
    private DateTime lastUpdate;

    public long DoneBytes { get; private set; }

    /// <param name="totalBytes">0 or less when the total is not known.</param>
    public ByteProgress(IInstallerUi ui, string activity, long totalBytes)
    {
        this.ui = ui;
        this.activity = activity;
        this.totalBytes = totalBytes;
    }

    public void Add(long bytes)
    {
        ui.Cancellation.ThrowIfCancellationRequested();
        DoneBytes += bytes;
        if (DateTime.Now - lastUpdate < UpdateInterval)
        {
            return;
        }
        lastUpdate = DateTime.Now;

        var done = FileTools.FormatSize(DoneBytes);
        if (totalBytes > 0)
        {
            ui.ShowProgress($"{activity}: {done} of {FileTools.FormatSize(totalBytes)}", DoneBytes / (double)totalBytes);
        }
        else
        {
            ui.ShowProgress($"{activity}: {done}");
        }
    }
}
