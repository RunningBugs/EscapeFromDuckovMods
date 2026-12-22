using System;
using System.IO;

namespace ManualSaveMod
{
    // All writes are staged next to the target. A failed copy/upgrade must not
    // remove the last good manual checkpoint or the live slot.
    internal static class ManualFiles
    {
        internal static void ReplaceWithCopy(string source, string target,
            Action<string> prepare, string backup = null)
        {
            if (!File.Exists(source) || new FileInfo(source).Length == 0)
                throw new InvalidDataException("The source save is missing or empty.");

            string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    input.CopyTo(output);
                    output.Flush(true);
                    if (output.Length != input.Length)
                        throw new IOException("The save copy is incomplete.");
                }

                prepare?.Invoke(temp);
                if (new FileInfo(temp).Length == 0)
                    throw new InvalidDataException("The staged save is empty.");

                if (File.Exists(target))
                    File.Replace(temp, target, backup);
                else
                    File.Move(temp, target);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        internal static void ArchiveDeletedSlot(string manualPath)
        {
            if (File.Exists(manualPath))
                File.Move(manualPath, manualPath + ".deleted-" + Guid.NewGuid().ToString("N"));
        }
    }
}
