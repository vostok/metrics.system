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
/*
// * Summary *

BenchmarkDotNet=v0.12.1, OS=ubuntu 26.04
11th Gen Intel Core i7-11850H 2.50GHz, 1 CPU, 16 logical and 8 physical cores
.NET Core SDK=10.0.116
  [Host]     : .NET Core 10.0.16 (CoreCLR 10.0.1626.57010, CoreFX 10.0.1626.57010), X64 RyuJIT
  DefaultJob : .NET Core 10.0.16 (CoreCLR 10.0.1626.57010, CoreFX 10.0.1626.57010), X64 RyuJIT


|------- |-------- |------------:|------:|---------:|------:|------:|----------:|
|    Old |       0 | 2,701.79 us |  1.00 |   3.9063 |     - |     - |   61235 B |
|    New |       0 | 2,396.73 us |  0.88 |        - |     - |     - |     307 B |
|        |         |             |       |          |       |       |           |
|    Old |     100 |    15.14 us |  1.00 |   1.0376 |     - |     - |   13112 B |
|    New |     100 |    11.72 us |  0.77 |   0.0153 |     - |     - |     256 B |
|        |         |             |       |          |       |       |           |
|    Old |    1000 |   125.93 us |  1.00 |  10.7422 |     - |     - |  135512 B |
|    New |    1000 |    98.41 us |  0.78 |        - |     - |     - |     256 B |
|        |         |             |       |          |       |       |           |
|    Old |   10000 | 1,420.65 us |  1.00 | 107.4219 |     - |     - | 1359513 B |
|    New |   10000 | 1,084.40 us |  0.74 |        - |     - |     - |     257 B |
 */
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
