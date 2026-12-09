using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

// Modes:
//   echo <args...>     writes the arguments after "echo" as a JSON array
//   env                writes the environment as a JSON object
//   spawn-and-sleep    starts a sleeping child of itself, writes "<own pid> <child pid>" to pids.txt, then sleeps
//   spawn-and-exit <n> starts a sleeping child of itself, writes "<child pid>" to pids.txt, writes n characters "x"
//                      to stdout and exits, leaving the child holding stdout and stderr open. Its own PID is not
//                      written: it exits by design, so the PID may already belong to another process when it is read
//   sleep              sleeps until killed
//   flood              writes 10 MB to stdout
//   exit <n>           exits with code n
return args switch
{
    ["echo", .. var rest] => await WriteJsonAsync(rest),
    ["env"] => await WriteJsonAsync(Environment.GetEnvironmentVariables()
        .Cast<DictionaryEntry>()
        .ToDictionary(e => (string)e.Key, e => (string?)e.Value, StringComparer.Ordinal)),
    ["spawn-and-sleep"] => await SpawnAndSleepAsync(),
    ["spawn-and-exit", var chars] => await SpawnAndExitAsync(int.Parse(chars, CultureInfo.InvariantCulture)),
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

static async Task<int> SpawnAndSleepAsync()
{
    using var child = StartSleepingChild();
    await WritePidsAsync($"{Environment.ProcessId} {child.Id}");
    return await SleepAsync();
}

static async Task<int> SpawnAndExitAsync(int chars)
{
    using var child = StartSleepingChild();
    await WritePidsAsync($"{child.Id}");

    // More than any pipe buffer, so the write ends only after the reader has taken all but one buffer of it.
    var chunk = new byte[64 * 1024];
    Array.Fill(chunk, (byte)'x');
    await using var stdout = Console.OpenStandardOutput();
    for (var left = chars; left > 0; left -= chunk.Length)
    {
        await stdout.WriteAsync(chunk.AsMemory(0, Math.Min(left, chunk.Length)));
    }

    await stdout.FlushAsync();
    return 0;
}

static Process StartSleepingChild()
{
    // Not redirected, so the child inherits this process's stdout and stderr.
    var startInfo = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
    startInfo.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
    startInfo.ArgumentList.Add("sleep");
    return Process.Start(startInfo)!;
}

static async Task WritePidsAsync(string pids)
{
    // Written to a temp file and moved, so a reader never sees a partial file.
    await File.WriteAllTextAsync("pids.tmp", pids);
    File.Move("pids.tmp", "pids.txt");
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
