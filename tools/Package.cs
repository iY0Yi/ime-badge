using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;

internal static class Package
{
    static void Main()
    {
        const string exe = @"build\release\IMEBadge.exe";
        string version = AssemblyName.GetAssemblyName(exe).Version.ToString(3);
        string zip = @"build\release\IMEBadge-v" + version + "-win-x64.zip";
        string temp = zip + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var archive = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                foreach (string file in new[] { exe, "README.md", "LICENSE" })
                    archive.CreateEntryFromFile(file, Path.GetFileName(file));
            }
            if (File.Exists(zip)) File.Replace(temp, zip, null);
            else File.Move(temp, zip);
            Console.WriteLine(zip);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
