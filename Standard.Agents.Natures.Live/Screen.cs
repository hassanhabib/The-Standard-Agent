// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Natures.Live;

// What the audience sees: the console, a page on this machine that follows the run, and at the end
// the same page with the whole run inside it, to replay anywhere.
internal sealed class Screen : IDisposable
{
    private static readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly List<object> events = [];
    private readonly HttpListener listener = new();
    private readonly DateTimeOffset startedAt = DateTimeOffset.UtcNow;
    private readonly string page = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "screen.html"));
    private readonly Dictionary<string, string> files = [];

    public Screen(bool rehearsal, string brain, string[] brains, int port)
    {
        foreach (string folder in new[] { "skills", "code", "data" })
        {
            string root = Path.Combine(AppContext.BaseDirectory, folder);

            foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                this.files[$"{folder}/{Path.GetRelativePath(root, file).Replace('\\', '/')}"] = File.ReadAllText(file);
            }
        }

        this.events.Add(new { t = 0, kind = "Start", rehearsal, brain, brains, files = this.files });
        this.listener.Prefixes.Add($"http://localhost:{port}/");
        this.listener.Start();
        _ = ServeAsync();

        Console.WriteLine($"Watch at http://localhost:{port}/");
        Console.WriteLine(rehearsal ? "REHEARSAL: the models are scripted." : $"Live models. It starts on {brain}.");
    }

    public void Show(ImprovementStep step)
    {
        lock (this.events)
        {
            this.events.Add(new
            {
                t = (int)(DateTimeOffset.UtcNow - this.startedAt).TotalMilliseconds,
                step.Kind,
                step.Version,
                step.Text,
                Nature = step.Nature.ToString(),
                step.Case,
                step.Passed,
                step.Exam,
                Files = step.Change?.WriteFiles,
                Deleted = step.Change?.DeleteFiles,
                Model = step.Change?.SetEntries?.GetValueOrDefault("model")
            });
        }

        Print(step);
    }

    public string Save(Improvement improvement)
    {
        string folder = Path.Combine("runs", this.startedAt.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(folder);
        string recorded;

        lock (this.events)
        {
            recorded = JsonSerializer.Serialize(this.events, json);
        }

        // A closing script tag inside the agent's own words must not end the page's.
        File.WriteAllText(Path.Combine(folder, "events.json"), recorded);
        File.WriteAllText(Path.Combine(folder, "screen.html"), this.page.Replace("/*RUN*/", recorded.Replace("<", "\\u003c")));
        File.WriteAllText(Path.Combine(folder, "summary.txt"), improvement.Summary);
        File.WriteAllText(Path.Combine(folder, "log.md"), improvement.Log);

        return $"Saved to {Path.GetFullPath(folder)}";
    }

    public void Dispose() =>
        this.listener.Close();

    private static void Print(ImprovementStep step)
    {
        (ConsoleColor color, string line) = step.Kind switch
        {
            ImprovementStepKind.CaseRan => (step.Passed ? ConsoleColor.Green : ConsoleColor.DarkGray,
                $"  {(step.Passed ? "pass" : "fail")}  {step.Version} {(step.Exam ? "exam " : "")}{step.Case}: {OneLine(step.Text)}"),
            ImprovementStepKind.Thinking => (ConsoleColor.White, $"{step.Version} is rewriting itself: {step.Text}"),
            ImprovementStepKind.Proposed => (ConsoleColor.Yellow, $"CHANGE [{step.Nature}] {step.Text}"),
            ImprovementStepKind.Promoted => (ConsoleColor.Green, $"PROMOTED {step.Version}: {step.Text}"),
            ImprovementStepKind.RolledBack => (ConsoleColor.Red, $"ROLLED BACK to {step.Version}: {step.Text}"),
            ImprovementStepKind.Adopted => (ConsoleColor.Green, $"ADOPTED {step.Version}. {step.Text}"),
            _ => (ConsoleColor.Red, $"REVERTED to {step.Version}. {step.Text}")
        };

        Console.ForegroundColor = color;
        Console.WriteLine(line);
        Console.ResetColor();
    }

    private static string OneLine(string text)
    {
        string flat = text.ReplaceLineEndings(" ").Trim();

        return flat.Length <= 90 ? flat : flat[..87] + "...";
    }

    private async Task ServeAsync()
    {
        while (this.listener.IsListening)
        {
            try
            {
                HttpListenerContext context = await this.listener.GetContextAsync();
                bool wantsEvents = context.Request.Url?.AbsolutePath == "/events";
                string body = this.page;

                if (wantsEvents)
                {
                    lock (this.events)
                    {
                        body = JsonSerializer.Serialize(this.events, json);
                    }
                }

                context.Response.ContentType = wantsEvents ? "application/json" : "text/html; charset=utf-8";
                await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body));
                context.Response.Close();
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
            {
                // The screen closed, or a browser went away.
            }
        }
    }
}
