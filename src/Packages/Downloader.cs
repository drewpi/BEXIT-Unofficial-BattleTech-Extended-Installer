using System;
using System.IO;
using System.Net;

namespace BextInstaller;

public class Downloader
{
    private const int MaxAttempts = 4;

    private readonly IInstallerUi ui;
    private readonly bool downloadsAllowed;

    public Downloader(IInstallerUi ui, bool downloadsAllowed)
    {
        this.ui = ui;
        this.downloadsAllowed = downloadsAllowed;
    }

    /// <summary>Downloads to a temporary name first, so that a file with the final name is always complete.</summary>
    public void Download(string url, string destination, string label)
    {
        if (!downloadsAllowed)
        {
            throw new InstallException($"{label} is not on this PC, and downloads are off.\n{url}");
        }

        FileTools.CreateParentFolder(destination);
        var partialFile = destination + ".part";
        DownloadWithRetries(url, partialFile, label);
        File.Delete(destination);
        File.Move(partialFile, destination);
    }

    private void DownloadWithRetries(string url, string partialFile, string label)
    {
        // GitHub cannot resume an archive, so every attempt starts from zero.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                DownloadOnce(url, partialFile, label);
                return;
            }
            catch (Exception e) when (e is WebException or IOException)
            {
                // Cancelling aborts the request, which arrives here as a WebException.
                ui.Cancellation.ThrowIfCancellationRequested();
                if (attempt == MaxAttempts || IsNotFound(e) || IsDiskFull(e))
                {
                    throw new InstallException($"{label}: download failed ({e.Message}).\n{url}", e);
                }
                ui.Log($"{label}: {e.Message} Trying again ({attempt} of {MaxAttempts - 1}).");
                ui.Cancellation.WaitHandle.WaitOne(TimeSpan.FromSeconds(3 * attempt));
                ui.Cancellation.ThrowIfCancellationRequested();
            }
        }
    }

    private void DownloadOnce(string url, string partialFile, string label)
    {
        var request = (HttpWebRequest)WebRequest.Create(url);
        request.UserAgent = "BEXT-Installer";
        request.Timeout = 60_000;
        request.ReadWriteTimeout = 90_000;

        using var abortOnCancel = ui.Cancellation.Register(request.Abort);
        using var response = (HttpWebResponse)request.GetResponse();
        using var input = response.GetResponseStream();
        using var output = File.Create(partialFile);

        var expectedBytes = response.ContentLength; // -1 when the server does not say
        var progress = new ByteProgress(ui, $"Downloading {label}", expectedBytes);
        var buffer = new byte[128 * 1024];
        int bytesRead;
        while ((bytesRead = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            output.Write(buffer, 0, bytesRead);
            progress.Add(bytesRead);
        }

        if (expectedBytes > 0 && progress.DoneBytes != expectedBytes)
        {
            throw new IOException("The connection closed early.");
        }
    }

    private static bool IsNotFound(Exception e)
    {
        return (e as WebException)?.Response is HttpWebResponse { StatusCode: HttpStatusCode.NotFound };
    }

    private static bool IsDiskFull(Exception e)
    {
        const int errorDiskFull = unchecked((int)0x80070070);
        return e.HResult == errorDiskFull;
    }
}
