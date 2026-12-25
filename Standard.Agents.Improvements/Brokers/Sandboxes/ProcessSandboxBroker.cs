// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Standard.Agents.Improvements.Models.Codes;

namespace Standard.Agents.Improvements.Brokers.Sandboxes;

// Runs one call into the agent's own code in a process of its own: an empty environment, so no key
// the host holds is in it; an empty folder; a memory ceiling; a time bound, past which the whole
// process tree is killed; and, where Linux allows it, no network. The data files are handed over on
// its input, so it opens none. It returns text or an error, and a crash in it is not the host's.
public sealed class ProcessSandboxBroker : ISandboxBroker
{
    private const int MaxOutput = 16_384;
    private static readonly Lazy<bool> canUnshare = new(CanUnshare);
    private readonly TimeSpan timeout;

    public ProcessSandboxBroker(TimeSpan? timeout = null) =>
        this.timeout = timeout ?? TimeSpan.FromSeconds(10);

    /// <summary>Whether the operating system is also cutting the sandbox off the network.</summary>
    public static bool NetworkIsolated => canUnshare.Value;

    public async ValueTask<SandboxResult> RunAsync(
        CompiledCode code,
        string tool,
        string input,
        IReadOnlyDictionary<string, string> data,
        CancellationToken cancellationToken)
    {
        string folder = Path.Combine(Path.GetTempPath(), "standard-agents-sandbox", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            string program = Path.Combine(folder, "AgentCode.dll");
            await File.WriteAllBytesAsync(program, code.Image, cancellationToken);

            await File.WriteAllTextAsync(
                Path.Combine(folder, "AgentCode.runtimeconfig.json"),
                JsonSerializer.Serialize(new
                {
                    runtimeOptions = new
                    {
                        tfm = $"net{Environment.Version.Major}.0",
                        framework = new { name = "Microsoft.NETCore.App", version = Environment.Version.ToString(3) }
                    }
                }),
                cancellationToken);

            using Process process = Start(folder, program);
            using var bound = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            bound.CancelAfter(this.timeout);

            try
            {
                Task<string> output = ReadAsync(process.StandardOutput, bound.Token);
                Task<string> error = ReadAsync(process.StandardError, bound.Token);

                try
                {
                    await process.StandardInput.WriteAsync(
                        JsonSerializer.Serialize(new { tool, input, data }).AsMemory(), bound.Token);

                    process.StandardInput.Close();
                }
                catch (IOException)
                {
                    // It ended before it read its input; its exit says why.
                }

                await process.WaitForExitAsync(bound.Token);

                return process.ExitCode == 0
                    ? new SandboxResult(true, await output)
                    : new SandboxResult(false, FirstLine(await error));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested is false)
            {
                return new SandboxResult(false, $"it ran past its {this.timeout.TotalSeconds:0} seconds and was stopped");
            }
            finally
            {
                Kill(process);
            }
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Windows holds the program for a moment after its process ends; the temp cleaner
                // has it then.
            }
        }
    }

    private static Process Start(string folder, string program)
    {
        var start = new ProcessStartInfo
        {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = Encoding.UTF8,
            UseShellExecute = false
        };

        string dotnet = DotNetHost();

        if (canUnshare.Value)
        {
            start.FileName = "unshare";
            start.ArgumentList.Add("--map-root-user");
            start.ArgumentList.Add("--net");
            start.ArgumentList.Add("--");
            start.ArgumentList.Add(dotnet);
        }
        else
        {
            start.FileName = dotnet;
        }

        start.ArgumentList.Add(program);

        string? path = Environment.GetEnvironmentVariable("PATH");
        string? systemRoot = Environment.GetEnvironmentVariable("SystemRoot");
        start.Environment.Clear();
        start.Environment["PATH"] = path;
        start.Environment["DOTNET_GCHeapHardLimit"] = "0x8000000";
        start.Environment["DOTNET_EnableDiagnostics"] = "0";
        start.Environment["DOTNET_SYSTEM_GLOBALIZATION_INVARIANT"] = "1";

        if (systemRoot is not null)
        {
            start.Environment["SystemRoot"] = systemRoot;
        }

        return Process.Start(start) ?? throw new IOException("The sandbox process did not start.");
    }

    // The dotnet that runs this process, found from the runtime it loaded rather than from PATH.
    private static string DotNetHost()
    {
        string name = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        string beside = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", name));

        return File.Exists(beside) ? beside : name;
    }

    private static bool CanUnshare()
    {
        if (OperatingSystem.IsLinux() is false)
        {
            return false;
        }

        try
        {
            using Process? probe = Process.Start(new ProcessStartInfo("unshare")
            {
                ArgumentList = { "--map-root-user", "--net", "--", "true" },
                RedirectStandardError = true,
                UseShellExecute = false
            });

            return probe is not null && probe.WaitForExit(5_000) && probe.ExitCode == 0;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    // Reads to the end so the process never blocks on a full pipe, and keeps only the start.
    private static async Task<string> ReadAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var text = new StringBuilder();
        char[] buffer = new char[4096];
        int read;

        while ((read = await reader.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
        {
            text.Append(buffer, 0, Math.Min(read, MaxOutput - text.Length));
        }

        return text.ToString();
    }

    private static string FirstLine(string error)
    {
        string line = error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? "it stopped without saying why";

        return line.Length <= 300 ? line : line[..300];
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(2_000);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
    }
}
