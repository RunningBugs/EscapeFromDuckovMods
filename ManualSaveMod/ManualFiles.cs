using System;
using System.IO;

namespace ManualSaveMod
{
    // Stage and validate before leaving a level. Commit only after the old
    // scene has stopped collecting save data and the new scene can read it.
    internal static class ManualFiles
    {
        internal sealed class StagedCopy : IDisposable
        {
            private string temporary;
            private readonly string destination;

            internal StagedCopy(string source, string target, Action<string> prepare)
            {
                if (!File.Exists(source) || new FileInfo(source).Length == 0)
                    throw new InvalidDataException("The source save is missing or empty.");

                destination = target;
                temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        input.CopyTo(output);
                        output.Flush(true);
                        if (output.Length != input.Length)
                            throw new IOException("The save copy is incomplete.");
                    }
                    prepare?.Invoke(temporary);
                    if (new FileInfo(temporary).Length == 0)
                        throw new InvalidDataException("The staged save is empty.");
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            internal void Commit(string backup = null)
            {
                if (temporary == null) throw new ObjectDisposedException(nameof(StagedCopy));
                if (File.Exists(destination))
                    File.Replace(temporary, destination, backup);
                else
                    File.Move(temporary, destination);
                temporary = null;
            }

            public void Dispose()
            {
                if (temporary != null && File.Exists(temporary)) File.Delete(temporary);
                temporary = null;
            }
        }

        internal static void ReplaceWithCopy(string source, string target,
            Action<string> prepare, string backup = null)
        {
            using (var staged = new StagedCopy(source, target, prepare))
                staged.Commit(backup);
        }

        internal static void ArchiveDeletedSlot(string manualPath)
        {
            if (File.Exists(manualPath))
                File.Move(manualPath, manualPath + ".deleted-" + Guid.NewGuid().ToString("N"));
        }
    }
}
