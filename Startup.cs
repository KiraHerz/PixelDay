using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace PixelDay
{
    static class Startup
    {
        const string Name = "PixelDay — Мои дела.lnk";
        const string Description = "PixelDay — виджет «Мои дела»";

        static string Folder
        {
            get
            {
                var dir = Environment.GetFolderPath(Environment.SpecialFolder.Startup,
                    Environment.SpecialFolderOption.DoNotVerify);
                if (string.IsNullOrEmpty(dir)) throw new IOException("Не найдена папка автозагрузки.");
                return dir;
            }
        }

        static string Exe { get { return Assembly.GetEntryAssembly().Location; } }

        public static bool Enabled
        {
            get
            {
                try { return Configure(Folder, Exe, null); }
                catch (COMException) { return false; }
                catch (IOException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
            }
        }

        public static void Set(bool enabled)
        {
            Configure(Folder, Exe, enabled);
        }

        // A null request reads the current state without creating anything.
        static bool Configure(string folder, string exe, bool? enabled)
        {
            string path = Path.Combine(folder, Name);
            bool exists = File.Exists(path);
            if (!exists && enabled != true) return false;
            if (!exists) Directory.CreateDirectory(folder);

            string temp = exists ? null : Path.Combine(folder, Guid.NewGuid().ToString("N") + ".lnk");
            object shell = null, link = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                link = ((dynamic)shell).CreateShortcut(temp ?? path);
                dynamic shortcut = link;
                if (exists)
                {
                    bool ours = string.Equals((string)shortcut.TargetPath, exe, StringComparison.OrdinalIgnoreCase)
                        && string.IsNullOrEmpty((string)shortcut.Arguments)
                        && (string)shortcut.Description == Description;
                    if (!ours && enabled == true)
                        throw new IOException("В автозагрузке уже есть другой ярлык с именем «" + Name + "».");
                    if (ours && enabled == false) File.Delete(path);
                    return ours && enabled != false;
                }

                shortcut.TargetPath = exe;
                shortcut.WorkingDirectory = Path.GetDirectoryName(exe);
                shortcut.Description = Description;
                shortcut.Save();
                File.Move(temp, path); // Never overwrite an existing shortcut.
                return true;
            }
            finally
            {
                if (link != null) Marshal.FinalReleaseComObject(link);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
                if (temp != null && File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
