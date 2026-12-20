namespace BextInstaller;

public enum PackageKind
{
    /// <summary>The site has no direct link, so the user downloads the file in a browser.</summary>
    BrowserDownload,

    /// <summary>A file attached to a GitHub release.</summary>
    GitHubRelease,

    /// <summary>The contents of a GitHub repository at one commit.</summary>
    GitHubSource
}

/// <summary>The zip file a mod comes in, pinned to one version.</summary>
public class Package
{
    public PackageKind Kind;
    public string Version;

    /// <summary>File name of the zip. Not set for GitHubSource.</summary>
    public string File;

    /// <summary>Hash of the zip. GitHubSource uses ContentHash instead.</summary>
    public string Sha256;

    // BrowserDownload
    public string Page;
    public long Size;

    // GitHubRelease and GitHubSource
    public string Repository;

    // GitHubSource
    public string Commit;

    /// <summary>
    /// Hash of the files in the zip, see PackageStore.HashContents.
    /// Asset bundles do not have one: they are checked by file count and size.
    /// </summary>
    public string ContentHash;

    /// <summary>The name this package is cached under.</summary>
    public string CacheFileName
    {
        get
        {
            switch (Kind)
            {
                case PackageKind.BrowserDownload:
                    return File;
                case PackageKind.GitHubRelease:
                    return $"{Repository.Replace('/', '_')}_{Version}_{File}";
                default:
                    return $"{Repository.Replace('/', '_')}_{Commit}.zip";
            }
        }
    }

    public string DownloadUrl => Kind == PackageKind.GitHubRelease
        ? $"https://github.com/{Repository}/releases/download/{Version}/{File}"
        : $"https://github.com/{Repository}/archive/{Commit}.zip";
}
