using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Windows.Forms;

namespace BextInstaller;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += LoadEmbeddedLibrary;
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // GitHub refuses older versions

        if (args.Length > 0)
        {
            return new CommandLine(args).Run();
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
        return 0;
    }

    /// <summary>Newtonsoft.Json is inside the exe, so that the installer is a single file.</summary>
    private static Assembly LoadEmbeddedLibrary(object sender, ResolveEventArgs args)
    {
        var fileName = new AssemblyName(args.Name).Name + ".dll";
        using var library = Assembly.GetExecutingAssembly().GetManifestResourceStream(fileName);
        if (library == null)
        {
            return null;
        }
        using var memory = new MemoryStream();
        library.CopyTo(memory);
        return Assembly.Load(memory.ToArray());
    }
}
