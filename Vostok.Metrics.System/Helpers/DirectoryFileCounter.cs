using System.IO;
using System.Linq;
#if NET6_0_OR_GREATER
using System.IO.Enumeration;
#endif

namespace Vostok.Metrics.System.Helpers
{
    internal static class DirectoryFileCounter
    {
        public static int Count(string path)
        {
#if NET6_0_OR_GREATER
            // Match Directory.EnumerateFiles(path), including hidden/system files and access errors.
            // The "*" pattern accepts every name; IsDirectory also handles links to directories.
            var files = new FileSystemEnumerable<int>(
                path,
                (ref FileSystemEntry _) => 0,
                new EnumerationOptions
                {
                    AttributesToSkip = 0,
                    IgnoreInaccessible = false,
                    RecurseSubdirectories = false,
                    ReturnSpecialDirectories = false
                })
            {
                ShouldIncludePredicate = (ref FileSystemEntry entry) => !entry.IsDirectory
            };

            // Enumerable.Count disposes the enumerator even if enumeration throws.
            return files.Count();
#else
            // FileSystemEnumerable is unavailable in netstandard2.0.
            return Directory.EnumerateFiles(path).Count();
#endif
        }
    }
}
