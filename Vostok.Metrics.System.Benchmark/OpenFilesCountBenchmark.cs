using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net.Sockets;
using BenchmarkDotNet.Attributes;
using Vostok.Metrics.System.Helpers;

namespace Vostok.Metrics.System.Benchmark
{
    [MemoryDiagnoser]
    public class OpenFilesCountBenchmark
    {
        private string path;
        private readonly List<IDisposable> resources = new List<IDisposable>();

        // Zero selects real procfs with 1,000 additional descriptors (Linux only).
        [Params(100, 1000, 10000, 0)]
        public int Entries { get; set; }

        [GlobalSetup]
        public void SetUp()
        {
            if (Entries == 0)
            {
                path = "/proc/self/fd/";
                for (var i = 0; i < 250; i++)
                {
                    resources.Add(File.OpenRead("/dev/null"));
                    resources.Add(new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp));
                    resources.Add(new AnonymousPipeServerStream(PipeDirection.Out));
                }
            }
            else
            {
                path = Path.Combine(Path.GetTempPath(), "fd-benchmark-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(path);
                for (var i = 0; i < Entries; i++)
                    File.WriteAllText(Path.Combine(path, i.ToString()), "");
            }
        }

        [GlobalCleanup]
        public void CleanUp()
        {
            foreach (var resource in resources)
                resource.Dispose();
            resources.Clear();
            if (Entries != 0)
                Directory.Delete(path, true);
        }

        [Benchmark(Baseline = true)]
        public int Old() => Directory.EnumerateFiles(path).Count();

        [Benchmark]
        public int New() => DirectoryFileCounter.Count(path);
    }
}
