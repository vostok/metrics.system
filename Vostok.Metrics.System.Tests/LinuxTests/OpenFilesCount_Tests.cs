using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net.Sockets;
using FluentAssertions;
using NUnit.Framework;
using Vostok.Metrics.System.Helpers;
using Vostok.Metrics.System.Process;

namespace Vostok.Metrics.System.Tests.LinuxTests
{
    [TestFixture]
    internal class OpenFilesCount_Tests
    {
        private string directory;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(directory, true);

        [Test]
        public void Should_match_enumerate_files()
        {
            DirectoryFileCounter.Count(directory).Should().Be(0);
            File.WriteAllText(Path.Combine(directory, "file"), "");
            File.WriteAllText(Path.Combine(directory, ".hidden"), "");
            var nested = Directory.CreateDirectory(Path.Combine(directory, "nested")).FullName;
            File.WriteAllText(Path.Combine(nested, "child"), "");

            DirectoryFileCounter.Count(directory).Should().Be(2);
            DirectoryFileCounter.Count(directory).Should().Be(Directory.EnumerateFiles(directory).Count());
        }

#if NET6_0_OR_GREATER
        [Test]
        [Platform("Linux")]
        public void Should_propagate_access_errors()
        {
            void Chmod(string mode)
            {
                var start = new global::System.Diagnostics.ProcessStartInfo("chmod") {UseShellExecute = false};
                start.ArgumentList.Add(mode);
                start.ArgumentList.Add(directory);
                using var process = global::System.Diagnostics.Process.Start(start);
                process.WaitForExit();
                process.ExitCode.Should().Be(0);
            }

            using var collector = new NativeProcessMetricsCollector_Linux(null);
            try
            {
                Chmod("000");
                // Root can enumerate regardless of permissions.
                if (Environment.UserName == "root")
                    Assert.Ignore("Access restrictions do not apply to root.");
                Action oldCount = () => Directory.EnumerateFiles(directory).Count();
                Action newCount = () => collector.ReadOpenFilesCount(out _, directory);
                oldCount.Should().Throw<UnauthorizedAccessException>();
                newCount.Should().Throw<UnauthorizedAccessException>();
            }
            finally
            {
                Chmod("700");
            }
        }

        [Test]
        [Platform("Linux")]
        public void Should_match_enumerate_files_for_links_and_special_files()
        {
            File.WriteAllText(Path.Combine(directory, "file"), "");
            Directory.CreateDirectory(Path.Combine(directory, "nested"));
            File.CreateSymbolicLink(Path.Combine(directory, "file-link"), Path.Combine(directory, "file"));
            Directory.CreateSymbolicLink(Path.Combine(directory, "directory-link"), Path.Combine(directory, "nested"));
            File.CreateSymbolicLink(Path.Combine(directory, "broken-link"), Path.Combine(directory, "missing"));
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            socket.Bind(new UnixDomainSocketEndPoint(Path.Combine(directory, "socket")));
            using var pipe = new AnonymousPipeServerStream(PipeDirection.Out);
            File.CreateSymbolicLink(Path.Combine(directory, "pipe-link"), "/proc/self/fd/" + pipe.SafePipeHandle.DangerousGetHandle().ToInt64());
            File.CreateSymbolicLink(Path.Combine(directory, "socket-link"), "/proc/self/fd/" + socket.Handle.ToInt64());

            DirectoryFileCounter.Count(directory).Should().Be(Directory.EnumerateFiles(directory).Count());
            DirectoryFileCounter.Count(directory).Should().Be(6);
        }
#endif

        [Test]
        public void Should_preserve_missing_directory_and_disabled_behavior()
        {
            var missing = Path.Combine(directory, "missing");
            Action count = () => DirectoryFileCounter.Count(missing);
            count.Should().Throw<DirectoryNotFoundException>();

            var settings = new LinuxProcessMetricsSettings {DisableOpenFilesCount = true};
            using var collector = new NativeProcessMetricsCollector_Linux(settings);
            collector.ReadOpenFilesCount(out var countValue, missing).Should().BeFalse();
            countValue.Should().Be(0);
            settings.DisableOpenFilesCount = false;
            collector.ReadOpenFilesCount(out countValue, missing).Should().BeFalse();
            countValue.Should().Be(0);
        }

        [Test]
        [Platform("Linux")]
        public void Should_propagate_path_too_long_errors()
        {
            var path = Path.Combine(directory, new string('x', 300));
            using var collector = new NativeProcessMetricsCollector_Linux(null);
            Action oldCount = () => Directory.EnumerateFiles(path).Count();
            Action newCount = () => collector.ReadOpenFilesCount(out _, path);
            oldCount.Should().Throw<PathTooLongException>();
            newCount.Should().Throw<PathTooLongException>();
        }

        [Test]
        [Platform("Linux")]
        public void Should_collect_handles_count_from_procfs()
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            using var pipe = new AnonymousPipeServerStream(PipeDirection.Out);
            using var collector = new NativeProcessMetricsCollector_Linux(null);
            var metrics = new CurrentProcessMetrics();

            // Only require a working count while our descriptors are open. Other process
            // descriptors may change at any time, so do not compare successive totals.
            collector.Collect(metrics);
            metrics.HandlesCount.Should().BeGreaterThan(0);

            using var disabled = new NativeProcessMetricsCollector_Linux(new LinuxProcessMetricsSettings {DisableOpenFilesCount = true});
            metrics.HandlesCount = -1;
            disabled.Collect(metrics);
            metrics.HandlesCount.Should().Be(-1);
        }
    }
}
