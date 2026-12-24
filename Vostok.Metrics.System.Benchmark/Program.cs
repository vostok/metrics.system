using BenchmarkDotNet.Running;

namespace Vostok.Metrics.System.Benchmark
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            if (args.Length == 0)
                BenchmarkRunner.Run<MetricsCollectorBenchmark>();
            else
                BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
        }
    }
}