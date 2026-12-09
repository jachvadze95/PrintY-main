using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

// Modes:
//   echo <args...>     writes the arguments after "echo" as a JSON array
//   env                writes the environment as a JSON object
//   spawn-and-sleep    starts a sleeping child of itself, writes "<own pid> <child pid>" to pids.txt, then sleeps
//   spawn-and-exit     same, but writes "parent done" and exits, leaving the child holding stdout and stderr open
//   sleep              sleeps until killed
//   flood              writes 10 MB to stdout
//   exit <n>           exits with code n
return args switch
{
    ["echo", .. var rest] => await WriteJsonAsync(rest),
    ["env"] => await WriteJsonAsync(Environment.GetEnvironmentVariables()
        .Cast<DictionaryEntry>()
        .ToDictionary(e => (string)e.Key, e => (string?)e.Value, StringComparer.Ordinal)),
    ["spawn-and-sleep"] => await SpawnAsync(exitAfterwards: false),
    ["spawn-and-exit"] => await SpawnAsync(exitAfterwards: true),
    ["sleep"] => await SleepAsync(),
    ["flood"] => await FloodAsync(),
    ["exit", var code] => int.Parse(code, CultureInfo.InvariantCulture),
    _ => 64,
};

static async Task<int> WriteJsonAsync<T>(T value)
{
    // The default encoder escapes non-ASCII characters, so the output is ASCII whatever the console encoding is.
    await using var stdout = Console.OpenStandardOutput();
    await JsonSerializer.SerializeAsync(stdout, value);
    return 0;
}

static async Task<int> SpawnAsync(bool exitAfterwards)
{
    // Not redirected, so the child inherits this process's stdout and stderr.
    var startInfo = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
    startInfo.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
    startInfo.ArgumentList.Add("sleep");
    using var child = Process.Start(startInfo)!;

    // Written to a temp file and moved, so a reader never sees a partial file.
    await File.WriteAllTextAsync("pids.tmp", $"{Environment.ProcessId} {child.Id}");
    File.Move("pids.tmp", "pids.txt");
    if (exitAfterwards)
    {
        await Console.Out.WriteAsync("parent done");
        await Console.Out.FlushAsync();
        return 0;
    }

    return await SleepAsync();
}

static async Task<int> SleepAsync()
{
    await Task.Delay(Timeout.Infinite);
    return 0;
}

static async Task<int> FloodAsync()
{
    var line = new string('x', 1023) + "\n";
    await using var stdout = new StreamWriter(Console.OpenStandardOutput());
    for (var i = 0; i < 10 * 1024; i++)
    {
        await stdout.WriteAsync(line);
    }

    return 0;
}
